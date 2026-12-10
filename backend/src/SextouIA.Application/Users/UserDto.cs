using System.ComponentModel.DataAnnotations;
using SextouIA.Domain.Entities;

namespace SextouIA.Application.Users;

public record UserDto(Guid Id, string Name, string Email, decimal WeeklyIncome)
{
    public static UserDto From(User user) => new(user.Id, user.Name, user.Email, user.WeeklyIncome);
}

public record UpdateMeRequest
{
    [Required(ErrorMessage = "Informe seu nome.")]
    [MaxLength(100, ErrorMessage = "O nome pode ter no máximo 100 caracteres.")]
    public string Name { get; init; } = string.Empty;

    // total_budget > 0 no banco: a renda semanal precisa ser positiva.
    [Range(0.01, 99_999_999.99, ErrorMessage = "A renda semanal deve ser maior que zero.")]
    public decimal WeeklyIncome { get; init; }
}

/// <summary>Foto de perfil como data URL ("data:image/jpeg;base64,..."), ou null sem foto.</summary>
public record ProfilePhotoDto(string? Photo);

public record UpdatePhotoRequest
{
    // 300 KB em base64 ocupam ~400 mil caracteres; o limite exato é conferido no UserService.
    [Required(ErrorMessage = "Envie a foto.")]
    [MaxLength(450_000, ErrorMessage = "A foto é grande demais (máximo de 300 KB).")]
    public string Photo { get; init; } = string.Empty;
}
