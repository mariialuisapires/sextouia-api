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

    /// <summary>Foto de perfil (data URL) ou null.</summary>
    [HttpGet("me/photo")]
    [ProducesResponseType<ProfilePhotoDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<ProfilePhotoDto>> GetPhoto(CancellationToken cancellationToken)
    {
        return Ok(await userService.GetPhotoAsync(User.GetUserId(), cancellationToken));
    }

    /// <summary>Troca a foto de perfil: data URL de JPEG ou PNG, até 300 KB.</summary>
    [HttpPut("me/photo")]
    [ProducesResponseType<ProfilePhotoDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<ProfilePhotoDto>> UpdatePhoto(UpdatePhotoRequest request, CancellationToken cancellationToken)
    {
        return Ok(await userService.UpdatePhotoAsync(User.GetUserId(), request, cancellationToken));
    }

    /// <summary>Remove a foto de perfil.</summary>
    [HttpDelete("me/photo")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeletePhoto(CancellationToken cancellationToken)
    {
        await userService.DeletePhotoAsync(User.GetUserId(), cancellationToken);
        return NoContent();
    }
}
