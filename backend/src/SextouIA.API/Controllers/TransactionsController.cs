using Microsoft.AspNetCore.Mvc;
using SextouIA.API.Auth;
using SextouIA.Application.Categorization;
using SextouIA.Application.Common;
using SextouIA.Application.Imports;
using SextouIA.Application.Transactions;

namespace SextouIA.API.Controllers;

[ApiController]
[Route("api/transactions")]
public class TransactionsController(
    TransactionService transactionService,
    ImportService importService,
    CategorizationService categorizationService) : ControllerBase
{
    /// <summary>Lista as transações do usuário, da mais recente para a mais antiga.</summary>
    /// <remarks>Filtros opcionais: type (income/expense), uncategorized, from e to (AAAA-MM-DD), limit.</remarks>
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<TransactionDto>>> List([FromQuery] TransactionFilter filter, CancellationToken cancellationToken)
    {
        return Ok(await transactionService.ListAsync(User.GetUserId(), filter, cancellationToken));
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<TransactionDto>> Get(Guid id, CancellationToken cancellationToken)
    {
        return Ok(await transactionService.GetAsync(User.GetUserId(), id, cancellationToken));
    }

    /// <summary>Cria a transação e a liga ao orçamento da semana da data (criando o orçamento, se preciso).</summary>
    [HttpPost]
    [ProducesResponseType<TransactionDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<TransactionDto>> Create(TransactionRequest request, CancellationToken cancellationToken)
    {
        var created = await transactionService.CreateAsync(User.GetUserId(), request, cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<TransactionDto>> Update(Guid id, TransactionRequest request, CancellationToken cancellationToken)
    {
        return Ok(await transactionService.UpdateAsync(User.GetUserId(), id, request, cancellationToken));
    }

    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await transactionService.DeleteAsync(User.GetUserId(), id, cancellationToken);
        return NoContent();
    }

    /// <summary>Importa extrato OFX (blocos &lt;STMTTRN&gt;) ou CSV. As transações entram sem categoria.</summary>
    /// <remarks>
    /// multipart/form-data com o campo "file". creditCard=true para CSV de fatura de cartão
    /// (nele as compras vêm com valor positivo). Reimportar o mesmo arquivo não duplica.
    /// </remarks>
    [HttpPost("import")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(ImportService.MaxFileBytes + 64 * 1024)]
    public async Task<ActionResult<ImportResult>> Import(IFormFile? file, [FromForm] bool creditCard, CancellationToken cancellationToken)
    {
        if (file is null || file.Length == 0) throw new BusinessRuleException("Envie o arquivo do extrato (OFX ou CSV).");
        if (file.Length > ImportService.MaxFileBytes) throw new BusinessRuleException("O arquivo passa de 2 MB. Exporte um período menor.");

        using var memory = new MemoryStream();
        await file.CopyToAsync(memory, cancellationToken);

        var result = await importService.ImportAsync(User.GetUserId(), file.FileName, memory.ToArray(), creditCard, cancellationToken);
        return Ok(result);
    }

    /// <summary>Categoriza as transações pendentes (Sprint 5: regras de palavras-chave; Sprint 6: IA com as regras de reserva).</summary>
    [HttpPost("categorize")]
    public async Task<ActionResult<CategorizeResult>> Categorize(CancellationToken cancellationToken)
    {
        return Ok(await categorizationService.CategorizeAsync(User.GetUserId(), cancellationToken));
    }
}
