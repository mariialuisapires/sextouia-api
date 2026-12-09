using System.Text;
using SextouIA.Application.Categorization;
using SextouIA.Application.Common;
using SextouIA.Application.Imports;
using SextouIA.Application.Transactions;
using SextouIA.Domain.Entities;
using SextouIA.Domain.Enums;
using SextouIA.Infrastructure.Categorization;
using SextouIA.Infrastructure.Imports;

namespace SextouIA.Tests;

public class StatementTextTests
{
    [Theory]
    [InlineData("1.234,56", true, 1234.56)]
    [InlineData("-12.50", false, -12.50)]
    [InlineData("R$ 32,90", true, 32.90)]
    [InlineData("(45,00)", true, -45.00)]
    [InlineData("45,00-", true, -45.00)]
    [InlineData("-1,234.56", false, -1234.56)]
    [InlineData("1.234", true, 1234)]      // ";" (formato BR): ponto de milhar
    [InlineData("1.234", false, 1.234)]    // "," (formato EN): ponto decimal
    [InlineData("+150", false, 150)]
    public void TryParseAmount_EntendeFormatosDeBancos(string raw, bool commaIsDecimal, double esperado)
    {
        Assert.True(StatementText.TryParseAmount(raw, commaIsDecimal, out var value));
        Assert.Equal((decimal)esperado, value);
    }

    [Theory]
    [InlineData("11/11/2026")]
    [InlineData("2026-11-11")]
    [InlineData("11/11/26")]
    [InlineData("11/11/2026 14:32")]
    public void TryParseDate_EntendeFormatosComuns(string raw)
    {
        Assert.True(StatementText.TryParseDate(raw, out var date));
        Assert.Equal(new DateOnly(2026, 11, 11), date);
    }
}

public class OfxParserTests
{
    private readonly OfxParser _parser = new();

    // OFX 1.x (SGML): sem tags de fechamento nos campos, acentos em Windows-1252, data com fuso.
    private const string ContaSgml = """
        OFXHEADER:100
        DATA:OFXSGML
        VERSION:102
        CHARSET:1252

        <OFX>
        <BANKMSGSRSV1><STMTTRNRS><STMTRS>
        <BANKTRANLIST>
        <DTSTART>20261101
        <STMTTRN>
        <TRNTYPE>DEBIT
        <DTPOSTED>20261103100000[-3:BRT]
        <TRNAMT>-45.90
        <FITID>1
        <MEMO>IFOOD *PIZZA HUT
        </STMTTRN>
        <STMTTRN>
        <TRNTYPE>CREDIT
        <DTPOSTED>20261105
        <TRNAMT>1500,00
        <FITID>2
        <NAME>EMPRESA X
        <MEMO>SALÁRIO OUTUBRO
        </STMTTRN>
        <STMTTRN>
        <TRNTYPE>DEBIT
        <DTPOSTED>20261106
        <TRNAMT>-22.00
        <MEMO>Drogaria São João
        </STMTTRN>
        </BANKTRANLIST>
        </STMTRS></STMTTRNRS></BANKMSGSRSV1>
        </OFX>
        """;

    [Fact]
    public void Parse_OfxSgmlEmWindows1252()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        var bytes = Encoding.GetEncoding(1252).GetBytes(ContaSgml);

        var result = _parser.Parse(bytes).Transactions;

        Assert.Equal(3, result.Count);
        Assert.Equal(new DateOnly(2026, 11, 3), result[0].Date);
        Assert.Equal(-45.90m, result[0].Amount);
        Assert.Equal("IFOOD *PIZZA HUT", result[0].Description);
        Assert.Equal(1500m, result[1].Amount);                     // vírgula decimal também funciona
        Assert.Equal("EMPRESA X - SALÁRIO OUTUBRO", result[1].Description);
        Assert.Equal("Drogaria São João", result[2].Description);  // acento preservado
    }

    [Fact]
    public void Parse_OfxXmlDeCartaoEmUmaLinha()
    {
        const string xml = """<?xml version="1.0" encoding="UTF-8"?><OFX><CREDITCARDMSGSRSV1><CCSTMTTRNRS><CCSTMTRS><BANKTRANLIST><STMTTRN><TRNTYPE>DEBIT</TRNTYPE><DTPOSTED>20261108000000</DTPOSTED><TRNAMT>-39.90</TRNAMT><FITID>a</FITID><MEMO>Netflix.com &amp; Co</MEMO></STMTTRN></BANKTRANLIST></CCSTMTRS></CCSTMTTRNRS></CREDITCARDMSGSRSV1></OFX>""";

        var result = _parser.Parse(Encoding.UTF8.GetBytes(xml)).Transactions;

        var t = Assert.Single(result);
        Assert.Equal(-39.90m, t.Amount);
        Assert.Equal("Netflix.com & Co", t.Description);
    }

    [Fact]
    public void CanParse_PelaExtensaoOuPeloConteudo()
    {
        Assert.True(_parser.CanParse("extrato.OFX", []));
        Assert.True(_parser.CanParse("download.txt", Encoding.ASCII.GetBytes("OFXHEADER:100\n<OFX>")));
        Assert.False(_parser.CanParse("extrato.csv", Encoding.ASCII.GetBytes("Data,Valor")));
    }

    [Fact]
    public void Parse_SemTransacoes_LancaBusinessRule()
    {
        Assert.Throws<BusinessRuleException>(() => _parser.Parse(Encoding.ASCII.GetBytes("<OFX></OFX>")));
    }

    [Fact]
    public void Parse_LancamentoComValorInvalido_EhInformado()
    {
        const string ofx = """
            <OFX><BANKTRANLIST>
            <STMTTRN><DTPOSTED>20261103<TRNAMT>-10.00<MEMO>PADARIA
            <STMTTRN><DTPOSTED>20261104<TRNAMT>abc<MEMO>MERCADO
            <STMTTRN><DTPOSTED>20261105<TRNAMT>0.00<MEMO>TARIFA ESTORNADA
            </BANKTRANLIST></OFX>
            """;

        var result = _parser.Parse(Encoding.UTF8.GetBytes(ofx));

        Assert.Equal("PADARIA", Assert.Single(result.Transactions).Description);
        Assert.Equal(2, result.Skipped.Count);
        Assert.Equal(new SkippedLine(2, "valor inválido ('abc')", "MERCADO"), result.Skipped[0]);
        Assert.Equal(new SkippedLine(3, "valor zerado", "TARIFA ESTORNADA"), result.Skipped[1]);
    }
}

public class CsvStatementParserTests
{
    private readonly CsvStatementParser _parser = new();
    private static byte[] Utf8(string s) => Encoding.UTF8.GetBytes(s);

    [Fact]
    public void Parse_NubankConta()
    {
        const string csv = """
            Data,Valor,Identificador,Descrição
            03/11/2026,-45.90,abc-1,Compra no débito - IFOOD
            05/11/2026,1500.00,abc-2,"Transferência recebida - EMPRESA X, LTDA"
            """;

        var result = _parser.Parse(Utf8(csv)).Transactions;

        Assert.Equal(2, result.Count);
        Assert.Equal(-45.90m, result[0].Amount);
        Assert.Equal("Compra no débito - IFOOD", result[0].Description);
        Assert.Equal("Transferência recebida - EMPRESA X, LTDA", result[1].Description); // vírgula entre aspas
    }

    [Fact]
    public void Parse_InterComLinhasAntesDoCabecalhoEValoresBrasileiros()
    {
        const string csv = """
            Extrato Conta Corrente
            Conta ;12345-6
            Período ;01/11/2026 a 10/11/2026

            Data Lançamento;Histórico;Descrição;Valor;Saldo
            04/11/2026;Compra no débito;ZAFFARI TORRES;-1.234,56;100,00
            06/11/2026;Pix recebido;Fulano;250,00;350,00
            """;

        var result = _parser.Parse(Utf8(csv)).Transactions;

        Assert.Equal(2, result.Count);
        Assert.Equal(new DateOnly(2026, 11, 4), result[0].Date);
        Assert.Equal(-1234.56m, result[0].Amount);
        Assert.Equal("Compra no débito - ZAFFARI TORRES", result[0].Description); // histórico + descrição
        Assert.Equal(250m, result[1].Amount);
    }

    [Fact]
    public void Parse_NubankCartaoEmIngles()
    {
        const string csv = """
            date,category,title,amount
            2026-11-02,transporte,Uber *Trip,23.45
            """;

        var t = Assert.Single(_parser.Parse(Utf8(csv)).Transactions);

        Assert.Equal(new DateOnly(2026, 11, 2), t.Date);
        Assert.Equal(23.45m, t.Amount); // positivo: o ImportService inverte quando é fatura de cartão
        Assert.Equal("Uber *Trip", t.Description);
    }

    [Fact]
    public void Parse_ColunasDeDebitoECredito()
    {
        const string csv = """
            Data;Lançamento;Débito;Crédito
            01/11/2026;PANVEL FARMACIAS;32,90;
            02/11/2026;SALARIO;;2.000,00
            """;

        var result = _parser.Parse(Utf8(csv)).Transactions;

        Assert.Equal(-32.90m, result[0].Amount);
        Assert.Equal(2000m, result[1].Amount);
    }

    [Fact]
    public void Parse_SemColunasReconhecidas_LancaBusinessRule()
    {
        Assert.Throws<BusinessRuleException>(() => _parser.Parse(Utf8("nome,idade\nMaria,25")));
    }

    [Fact]
    public void Parse_LinhaComValorInvalido_EhInformadaComLinhaEMotivo()
    {
        // Caso do revisor: uma linha válida e outra com valor inválido.
        const string csv = """
            Data,Valor,Descrição
            03/11/2026,-45.90,IFOOD
            04/11/2026,12.3x,PADARIA PAO QUENTE
            """;

        var result = _parser.Parse(Utf8(csv));

        Assert.Single(result.Transactions);
        var skipped = Assert.Single(result.Skipped);
        Assert.Equal(3, skipped.Position); // linha 3 do arquivo (1 = cabeçalho)
        Assert.Equal("valor inválido ('12.3x')", skipped.Reason);
        Assert.Contains("PADARIA PAO QUENTE", skipped.Preview);
    }

    [Fact]
    public void Parse_NumeroDaLinhaContaCabecalhoDoBancoELinhasEmBranco()
    {
        const string csv = """
            Extrato Conta Corrente
            Conta ;12345-6

            Data Lançamento;Histórico;Descrição;Valor;Saldo
            04/11/2026;Compra no débito;ZAFFARI;-10,00;90,00

            32/11/2026;Compra no débito;RENNER;-64,20;25,80
            ;Saldo do dia;;;25,80
            """;

        var result = _parser.Parse(Utf8(csv));

        Assert.Single(result.Transactions);
        Assert.Collection(result.Skipped,
            l => { Assert.Equal(7, l.Position); Assert.Equal("data inválida ('32/11/2026')", l.Reason); },
            l => { Assert.Equal(8, l.Position); Assert.Equal("sem data", l.Reason); });
    }

    [Fact]
    public void Parse_DebitoECreditoVaziosOuZerados_SaoInformados()
    {
        const string csv = """
            Data;Lançamento;Débito;Crédito
            01/11/2026;PANVEL FARMACIAS;32,90;
            02/11/2026;LANCAMENTO SEM VALOR;;
            03/11/2026;ESTORNO;0,00;
            """;

        var result = _parser.Parse(Utf8(csv));

        Assert.Single(result.Transactions);
        Assert.Collection(result.Skipped,
            l => { Assert.Equal(3, l.Position); Assert.Equal("sem valor", l.Reason); },
            l => { Assert.Equal(4, l.Position); Assert.Equal("valor zerado", l.Reason); });
    }

    [Fact]
    public void Parse_NenhumaLinhaLegivel_ExplicaOPrimeiroMotivo()
    {
        var ex = Assert.Throws<BusinessRuleException>(() =>
            _parser.Parse(Utf8("Data,Valor,Descrição\n03/11/2026,abc,IFOOD")));

        Assert.Contains("linha 2: valor inválido ('abc')", ex.Message);
    }

    [Fact]
    public void Parse_CsvDeExemploDoInter_NaoTemLinhaIgnorada()
    {
        // Sem falso alarme: as linhas de dados da conta antes do cabeçalho não contam como ignoradas.
        var path = Path.Combine(AppContext.BaseDirectory, "../../../../../../docs/exemplos/extrato_exemplo_inter.csv");

        var result = _parser.Parse(File.ReadAllBytes(path));

        Assert.Equal(4, result.Transactions.Count);
        Assert.Empty(result.Skipped);
    }
}

public class RuleBasedCategorizerTests
{
    [Theory]
    [InlineData("IFOOD *PIZZA HUT", "Alimentação")]
    [InlineData("Uber Eats", "Alimentação")]       // vem antes de "uber" → Transporte
    [InlineData("UBER *TRIP HELP.UBER.COM", "Transporte")]
    [InlineData("ZAFFARI TORRES", "Alimentação")]
    [InlineData("Posto Ipiranga", "Transporte")]
    [InlineData("NETFLIX.COM", "Assinaturas")]
    [InlineData("Xbox Game Pass", "Assinaturas")]  // vem antes de "xbox" → Lazer
    [InlineData("Drogaria São João", "Saúde")]      // acento não atrapalha
    [InlineData("PANVEL FARMACIAS", "Saúde")]
    [InlineData("Renner", "Vestuário")]
    [InlineData("CINEMARK", "Lazer")]
    [InlineData("Petz", "Pets")]
    [InlineData("Mensalidade ULBRA", "Educação")]
    [InlineData("Aluguel novembro", "Moradia")]
    public void Despesas_ConhecidasRecebemCategoria(string descricao, string categoria)
    {
        Assert.Equal(categoria, RuleBasedCategorizer.Match(descricao, TransactionType.Expense));
    }

    [Theory]
    [InlineData("PIX ENVIADO JOAO S")]
    [InlineData("Barbearia do Zé")] // "bar" só como palavra inteira
    [InlineData("TED 123456")]
    public void Despesas_DesconhecidasFicamSemCategoria(string descricao)
    {
        Assert.Null(RuleBasedCategorizer.Match(descricao, TransactionType.Expense));
    }

    [Theory]
    [InlineData("EMPRESA X - SALÁRIO OUTUBRO", "Salário")]
    [InlineData("Pagamento freela logo", "Freelance")]
    [InlineData("Rendimento poupança", "Investimentos")]
    public void Receitas_UsamSoAsRegrasDeReceita(string descricao, string categoria)
    {
        Assert.Equal(categoria, RuleBasedCategorizer.Match(descricao, TransactionType.Income));
    }

    [Theory]
    [InlineData("Estorno IFOOD")]               // não vira Alimentação
    [InlineData("PIX RECEBIDO - JOAO PEDRO S")]
    [InlineData("TED 123456")]
    public void Receita_SemRegra_ViraOutraEntrada(string descricao)
    {
        // Toda receita tem uma das 4 origens; sem pista, é "Outros" ("Outra entrada" no app).
        Assert.Equal("Outros", RuleBasedCategorizer.Match(descricao, TransactionType.Income));
    }

    [Fact]
    public void Explain_DizOTrechoQueCasou()
    {
        var match = RuleBasedCategorizer.Explain("Compra no débito - IFOOD *PIZZA", TransactionType.Expense);

        Assert.Equal(("Alimentação", "Contém “ifood”"), match);
    }

    [Fact]
    public void Explain_ReceitaSemPista_DizQueNaoHaOrigem()
    {
        Assert.Equal(("Outros", "Entrada sem pista de origem"), RuleBasedCategorizer.Explain("TED 123456", TransactionType.Income));
        Assert.Null(RuleBasedCategorizer.Explain("TED 123456", TransactionType.Expense));
    }
}

public class ImportServiceTests
{
    private static readonly DateOnly Hoje = new(2026, 11, 11);
    private readonly TestApp _app = new(Hoje);
    private Guid Maria => _app.UserId;

    private static byte[] Csv(string body) => Encoding.UTF8.GetBytes("Data,Valor,Descrição\n" + body);

    [Fact]
    public async Task Import_LigaCadaTransacaoAoOrcamentoDaSuaSemana()
    {
        var result = await _app.ImportService.ImportAsync(Maria, "extrato.csv", Csv("""
            03/11/2026,-45.90,IFOOD
            05/11/2026,1500.00,SALARIO
            10/11/2026,-20.00,UBER
            """), creditCard: false);

        Assert.Equal(TransactionSource.Csv, result.Format);
        Assert.Equal(3, result.Imported);
        Assert.Equal(new DateOnly(2026, 11, 3), result.From);
        Assert.Equal(new DateOnly(2026, 11, 10), result.To);

        Assert.Equal(2, _app.Budgets.Items.Count); // semanas de 02/11 e 09/11
        var semanaPassada = _app.Budgets.Items.Single(b => b.WeekStart == new DateOnly(2026, 11, 2));
        Assert.Equal(BudgetStatus.Closed, semanaPassada.Status);

        var ifood = _app.Transactions.Items.Single(t => t.Description == "IFOOD");
        Assert.Equal(TransactionType.Expense, ifood.Type);
        Assert.Equal(45.90m, ifood.Amount);
        Assert.Equal(semanaPassada.Id, ifood.WeeklyBudgetId);
        Assert.False(ifood.IsCategorized);
        Assert.Equal(TransactionSource.Csv, ifood.Source);
        Assert.Equal(TransactionType.Income, _app.Transactions.Items.Single(t => t.Description == "SALARIO").Type);
    }

    [Fact]
    public async Task Import_MesmoArquivoDuasVezes_NaoDuplica()
    {
        var arquivo = Csv("""
            03/11/2026,-5.00,CAFE
            03/11/2026,-5.00,CAFE
            04/11/2026,-30.00,MERCADO
            """);

        var primeira = await _app.ImportService.ImportAsync(Maria, "a.csv", arquivo, false);
        var segunda = await _app.ImportService.ImportAsync(Maria, "a.csv", arquivo, false);

        Assert.Equal(3, primeira.Imported);   // os dois cafés iguais do mesmo dia valem como dois
        Assert.Equal(0, segunda.Imported);
        Assert.Equal(3, segunda.Duplicates);
        Assert.Equal(3, _app.Transactions.Items.Count);
    }

    [Fact]
    public async Task Import_DatasFuturasSaoIgnoradas()
    {
        var result = await _app.ImportService.ImportAsync(Maria, "a.csv", Csv("""
            10/11/2026,-10.00,HOJE NAO
            20/11/2026,-99.00,AGENDADO
            """), false);

        Assert.Equal(1, result.Imported);
        Assert.Equal(1, result.SkippedFuture);
    }

    [Fact]
    public async Task Import_FaturaDeCartaoEmCsv_InverteOsSinais()
    {
        var csv = Encoding.UTF8.GetBytes("date,title,amount\n2026-11-02,Uber *Trip,23.45\n2026-11-03,Pagamento recebido,-100.00");

        await _app.ImportService.ImportAsync(Maria, "fatura.csv", csv, creditCard: true);

        Assert.Equal(TransactionType.Expense, _app.Transactions.Items.Single(t => t.Description == "Uber *Trip").Type);
        Assert.Equal(TransactionType.Income, _app.Transactions.Items.Single(t => t.Description == "Pagamento recebido").Type);
    }

    [Fact]
    public async Task Import_LinhaInvalida_VoltaNoResultadoComMotivo()
    {
        var result = await _app.ImportService.ImportAsync(Maria, "a.csv", Csv("""
            03/11/2026,-45.90,IFOOD
            04/11/2026,12.3x,PADARIA
            """), false);

        Assert.Equal(1, result.Imported);
        Assert.Equal(1, result.Skipped);
        var linha = Assert.Single(result.SkippedLines);
        Assert.Equal(3, linha.Position);
        Assert.StartsWith("valor inválido", linha.Reason);
        Assert.Single(_app.Transactions.Items);
    }

    [Fact]
    public async Task Import_MuitasLinhasInvalidas_TotalCompletoEAte20Exemplos()
    {
        var body = "03/11/2026,-45.90,IFOOD\n" + string.Concat(Enumerable.Range(1, 25).Select(i => $"04/11/2026,x{i},LINHA {i}\n"));

        var result = await _app.ImportService.ImportAsync(Maria, "a.csv", Csv(body), false);

        Assert.Equal(1, result.Imported);
        Assert.Equal(25, result.Skipped);
        Assert.Equal(ImportService.MaxSkippedLines, result.SkippedLines.Count);
    }

    [Fact]
    public async Task Import_FormatoDesconhecido_LancaBusinessRule()
    {
        await Assert.ThrowsAsync<BusinessRuleException>(() =>
            _app.ImportService.ImportAsync(Maria, "extrato.pdf", [1, 2, 3], false));
    }
}

public class CategorizationServiceTests
{
    private static readonly DateOnly Hoje = new(2026, 11, 11);

    private static readonly Category Transporte = new() { Id = Guid.NewGuid(), Name = "Transporte", IsActive = true, IsDefault = true };
    private static readonly Category Salario = new() { Id = Guid.NewGuid(), Name = "Salário", IsActive = true, IsDefault = true };

    private readonly TestApp _app = new(Hoje, Transporte, Salario);

    [Fact]
    public async Task Categorize_AplicaAsRegrasEDeixaODesconhecidoPendente()
    {
        var csv = Encoding.UTF8.GetBytes("""
            Data,Valor,Descrição
            03/11/2026,-45.90,IFOOD *BK
            04/11/2026,-20.00,UBER *TRIP
            05/11/2026,1500.00,SALARIO EMPRESA X
            06/11/2026,-50.00,PIX ENVIADO JOAO
            """);
        await _app.ImportService.ImportAsync(_app.UserId, "a.csv", csv, false);

        var result = await _app.CategorizationService.CategorizeAsync(_app.UserId);

        Assert.Equal(3, result.Categorized);
        Assert.Equal(1, result.Remaining);
        Assert.Equal("Alimentação", result.Transactions.Single(c => c.Transaction.Description == "IFOOD *BK").Transaction.Category!.Name);
        Assert.Equal("Transporte", result.Transactions.Single(c => c.Transaction.Description == "UBER *TRIP").Transaction.Category!.Name);
        Assert.Equal("Salário", result.Transactions.Single(c => c.Transaction.Description == "SALARIO EMPRESA X").Transaction.Category!.Name);

        var pix = _app.Transactions.Items.Single(t => t.Description == "PIX ENVIADO JOAO");
        Assert.False(pix.IsCategorized);
        Assert.True(_app.Transactions.Items.Single(t => t.Description == "UBER *TRIP").IsCategorized);
    }

    [Fact]
    public async Task Categorize_GravaQuemEscolheuEOMotivo()
    {
        var csv = Encoding.UTF8.GetBytes("""
            Data,Valor,Descrição
            03/11/2026,-20.00,UBER *TRIP
            06/11/2026,-50.00,PIX ENVIADO JOAO
            """);
        await _app.ImportService.ImportAsync(_app.UserId, "a.csv", csv, false);

        var result = await _app.CategorizationService.CategorizeAsync(_app.UserId);

        var uber = _app.Transactions.Items.Single(t => t.Description == "UBER *TRIP");
        Assert.Equal(CategorySuggestion.Rules, uber.CategorySource);
        Assert.Equal("Contém “uber”", uber.CategoryReason);
        var dto = result.Transactions.Single(c => c.Transaction.Id == uber.Id).Transaction;
        Assert.Equal((CategorySuggestion.Rules, "Contém “uber”"), (dto.CategorySource, dto.CategoryReason));

        var pix = _app.Transactions.Items.Single(t => t.Description == "PIX ENVIADO JOAO");
        Assert.Null(pix.CategorySource);
        Assert.Null(pix.CategoryReason);
    }

    [Fact]
    public async Task TrocarACategoria_ApagaOMotivo_EditarOutroCampoMantem()
    {
        var csv = Encoding.UTF8.GetBytes("""
            Data,Valor,Descrição
            03/11/2026,-20.00,UBER *TRIP
            """);
        await _app.ImportService.ImportAsync(_app.UserId, "a.csv", csv, false);
        await _app.CategorizationService.CategorizeAsync(_app.UserId);
        var uber = _app.Transactions.Items.Single();

        TransactionRequest Edit(Guid? categoryId, string? notes) => new()
        {
            Description = uber.Description,
            Amount = uber.Amount,
            Date = uber.Date,
            Type = uber.Type,
            CategoryId = categoryId,
            Notes = notes,
        };

        await _app.TransactionService.UpdateAsync(_app.UserId, uber.Id, Edit(Transporte.Id, "corrida da festa"));
        Assert.Equal("Contém “uber”", uber.CategoryReason);
        Assert.Equal(CategorySuggestion.Rules, uber.CategorySource);

        await _app.TransactionService.UpdateAsync(_app.UserId, uber.Id, Edit(TestApp.Alimentacao.Id, "corrida da festa"));
        Assert.Null(uber.CategoryReason);
        Assert.Null(uber.CategorySource);
    }
}
