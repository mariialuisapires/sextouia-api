using Microsoft.AspNetCore.Mvc;
using SextouIA.API.Auth;
using SextouIA.Application.Goals;
using SextouIA.Domain.Enums;

namespace SextouIA.API.Controllers;

[ApiController]
[Route("api/goals")]
public class GoalsController(GoalService goalService) : ControllerBase
{
    /// <summary>Metas do usuário: ativas primeiro, depois concluídas. Filtro opcional: status.</summary>
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<GoalDto>>> List([FromQuery] GoalStatus? status, CancellationToken cancellationToken)
    {
        return Ok(await goalService.ListAsync(User.GetUserId(), status, cancellationToken));
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<GoalDto>> Get(Guid id, CancellationToken cancellationToken)
    {
        return Ok(await goalService.GetAsync(User.GetUserId(), id, cancellationToken));
    }

    [HttpPost]
    [ProducesResponseType<GoalDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<GoalDto>> Create(GoalRequest request, CancellationToken cancellationToken)
    {
        var created = await goalService.CreateAsync(User.GetUserId(), request, cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<GoalDto>> Update(Guid id, GoalRequest request, CancellationToken cancellationToken)
    {
        return Ok(await goalService.UpdateAsync(User.GetUserId(), id, request, cancellationToken));
    }

    /// <summary>Aporte na meta. Ao atingir o valor alvo, a meta é concluída (status completed).</summary>
    [HttpPost("{id:guid}/deposit")]
    public async Task<ActionResult<GoalDto>> Deposit(Guid id, DepositRequest request, CancellationToken cancellationToken)
    {
        return Ok(await goalService.DepositAsync(User.GetUserId(), id, request, cancellationToken));
    }
}
