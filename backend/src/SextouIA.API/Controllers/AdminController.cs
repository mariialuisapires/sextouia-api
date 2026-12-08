using System.IdentityModel.Tokens.Jwt;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SextouIA.API.Auth;
using SextouIA.Application.Admin;

namespace SextouIA.API.Controllers;

/// <summary>Painel admin (/admin): só para os e-mails de Admin:Emails. Cada alteração fica no log da API.</summary>
[ApiController]
[Route("api/admin")]
[Authorize(Policy = AdminOptions.Policy)]
public class AdminController(AdminService adminService, ILogger<AdminController> logger) : ControllerBase
{
    private string AdminEmail => User.FindFirst(JwtRegisteredClaimNames.Email)?.Value ?? "?";

    /// <summary>O painel usa para confirmar que o token é de um admin.</summary>
    [HttpGet("me")]
    public ActionResult<object> Me() =>
        Ok(new { id = User.GetUserId(), email = AdminEmail, name = User.FindFirst(JwtRegisteredClaimNames.Name)?.Value });

    /// <summary>Contas com resumo de uso, das mais novas para as mais antigas. Busca por nome ou e-mail.</summary>
    [HttpGet("users")]
    public async Task<ActionResult<IReadOnlyList<AdminUserDto>>> List([FromQuery] string? search, CancellationToken cancellationToken) =>
        Ok(await adminService.ListAsync(search, cancellationToken));

    /// <summary>Edita nome, e-mail e renda semanal (a renda nova vale para a semana atual).</summary>
    [HttpPut("users/{id:guid}")]
    public async Task<ActionResult<AdminUserDto>> Update(Guid id, AdminUpdateUserRequest request, CancellationToken cancellationToken)
    {
        var result = await adminService.UpdateAsync(id, request, cancellationToken);
        logger.LogInformation("Admin {Admin} editou os dados da conta {UserId}.", AdminEmail, id);
        return Ok(result);
    }

    /// <summary>Define uma nova senha. Tokens já emitidos continuam valendo até vencer.</summary>
    [HttpPut("users/{id:guid}/password")]
    public async Task<IActionResult> SetPassword(Guid id, AdminSetPasswordRequest request, CancellationToken cancellationToken)
    {
        await adminService.SetPasswordAsync(id, request, cancellationToken);
        logger.LogInformation("Admin {Admin} trocou a senha da conta {UserId}.", AdminEmail, id);
        return NoContent();
    }

    /// <summary>Desativa (bloqueia login e tokens) ou reativa a conta, sem apagar dados.</summary>
    [HttpPatch("users/{id:guid}/active")]
    public async Task<ActionResult<AdminUserDto>> SetActive(Guid id, AdminSetActiveRequest request, CancellationToken cancellationToken)
    {
        var result = await adminService.SetActiveAsync(User.GetUserId(), id, request, cancellationToken);
        logger.LogInformation("Admin {Admin} {Action} a conta {UserId}.", AdminEmail, request.IsActive ? "reativou" : "desativou", id);
        return Ok(result);
    }

    /// <summary>Exclui a conta e todos os dados dela (cascade no banco). Não tem volta.</summary>
    [HttpDelete("users/{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await adminService.DeleteAsync(User.GetUserId(), id, cancellationToken);
        logger.LogWarning("Admin {Admin} excluiu a conta {UserId} e todos os dados dela.", AdminEmail, id);
        return NoContent();
    }
}
