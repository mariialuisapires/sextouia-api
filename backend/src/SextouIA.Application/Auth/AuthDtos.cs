using System.ComponentModel.DataAnnotations;
using SextouIA.Application.Users;

namespace SextouIA.Application.Auth;

public record RegisterRequest
{
    [Required(ErrorMessage = "Informe seu nome.")]
    [MaxLength(100, ErrorMessage = "O nome pode ter no máximo 100 caracteres.")]
    public string Name { get; init; } = string.Empty;

    // Mesmo padrão do CHECK ck_users_email_format no banco.
    [Required(ErrorMessage = "Informe seu e-mail.")]
    [MaxLength(255, ErrorMessage = "O e-mail pode ter no máximo 255 caracteres.")]
    [RegularExpression(@"^\s*[A-Za-z0-9._%+-]+@[A-Za-z0-9.-]+\.[A-Za-z]{2,}\s*$", ErrorMessage = "E-mail inválido.")]
    public string Email { get; init; } = string.Empty;

    // BCrypt só considera os primeiros 72 bytes da senha.
    [Required(ErrorMessage = "Informe uma senha.")]
    [StringLength(72, MinimumLength = 8, ErrorMessage = "A senha deve ter entre 8 e 72 caracteres.")]
    public string Password { get; init; } = string.Empty;

    // total_budget > 0 no banco exige renda semanal positiva. DECIMAL(10,2) vai até 99.999.999,99.
    [Range(0.01, 99_999_999.99, ErrorMessage = "A renda semanal deve ser maior que zero.")]
    public decimal WeeklyIncome { get; init; }
}

public record LoginRequest
{
    [Required(ErrorMessage = "Informe seu e-mail.")]
    public string Email { get; init; } = string.Empty;

    [Required(ErrorMessage = "Informe sua senha.")]
    public string Password { get; init; } = string.Empty;
}

public record AuthResponse(string Token, DateTime ExpiresAt, UserDto User);
