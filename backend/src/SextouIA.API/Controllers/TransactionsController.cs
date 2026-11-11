using Microsoft.AspNetCore.Mvc;
using SextouIA.API.Auth;
using SextouIA.Application.Transactions;

namespace SextouIA.API.Controllers;

[ApiController]
[Route("api/transactions")]
public class TransactionsController(TransactionService transactionService) : ControllerBase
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
}
