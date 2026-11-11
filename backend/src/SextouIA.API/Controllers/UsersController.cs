using Microsoft.AspNetCore.Mvc;
using SextouIA.API.Auth;
using SextouIA.Application.Users;

namespace SextouIA.API.Controllers;

[ApiController]
[Route("api/users")]
public class UsersController(UserService userService) : ControllerBase
{
    /// <summary>Dados do usuário logado. O app usa para conferir se o token salvo ainda vale.</summary>
    [HttpGet("me")]
    [ProducesResponseType<UserDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<UserDto>> GetMe(CancellationToken cancellationToken)
    {
        return Ok(await userService.GetMeAsync(User.GetUserId(), cancellationToken));
    }

    /// <summary>Atualiza nome e renda semanal. A nova renda vale a partir da semana atual.</summary>
    [HttpPut("me")]
    [ProducesResponseType<UserDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<UserDto>> UpdateMe(UpdateMeRequest request, CancellationToken cancellationToken)
    {
        return Ok(await userService.UpdateMeAsync(User.GetUserId(), request, cancellationToken));
    }
}
