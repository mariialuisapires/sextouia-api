using Microsoft.AspNetCore.Mvc;
using SextouIA.API.Auth;
using SextouIA.Application.Budgets;

namespace SextouIA.API.Controllers;

[ApiController]
[Route("api/budgets")]
public class BudgetsController(BudgetService budgetService) : ControllerBase
{
    /// <summary>Orçamento da semana atual (segunda a domingo). Cria se ainda não existir.</summary>
    [HttpGet("current")]
    public async Task<ActionResult<BudgetDto>> GetCurrent(CancellationToken cancellationToken)
    {
        return Ok(await budgetService.GetCurrentAsync(User.GetUserId(), cancellationToken));
    }

    /// <summary>Histórico de semanas, da mais recente para a mais antiga.</summary>
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<BudgetDto>>> List(CancellationToken cancellationToken)
    {
        return Ok(await budgetService.ListAsync(User.GetUserId(), cancellationToken));
    }
}
