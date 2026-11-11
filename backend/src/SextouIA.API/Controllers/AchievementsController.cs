using Microsoft.AspNetCore.Mvc;
using SextouIA.API.Auth;
using SextouIA.Application.Achievements;

namespace SextouIA.API.Controllers;

[ApiController]
[Route("api/achievements")]
public class AchievementsController(AchievementService achievementService) : ControllerBase
{
    /// <summary>As 12 conquistas, desbloqueadas ou não. Avalia as regras e grava o que acabou de ser conquistado.</summary>
    [HttpGet]
    public async Task<ActionResult<AchievementsDto>> Get(CancellationToken cancellationToken)
    {
        return Ok(await achievementService.EvaluateAsync(User.GetUserId(), cancellationToken));
    }
}
