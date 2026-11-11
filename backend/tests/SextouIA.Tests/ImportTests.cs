using System.Text;
using SextouIA.Application.Common;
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

        var result = _parser.Parse(bytes);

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

        var result = _parser.Parse(Encoding.UTF8.GetBytes(xml));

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

        var result = _parser.Parse(Utf8(csv));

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

        var result = _parser.Parse(Utf8(csv));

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

        var t = Assert.Single(_parser.Parse(Utf8(csv)));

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

        var result = _parser.Parse(Utf8(csv));

        Assert.Equal(-32.90m, result[0].Amount);
        Assert.Equal(2000m, result[1].Amount);
    }

    [Fact]
    public void Parse_SemColunasReconhecidas_LancaBusinessRule()
    {
        Assert.Throws<BusinessRuleException>(() => _parser.Parse(Utf8("nome,idade\nMaria,25")));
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

    [Fact]
    public void Receita_DeIfood_NaoViraAlimentacao()
    {
        Assert.Null(RuleBasedCategorizer.Match("Estorno IFOOD", TransactionType.Income));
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
}
