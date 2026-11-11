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
