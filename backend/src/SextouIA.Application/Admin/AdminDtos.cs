using System.ComponentModel.DataAnnotations;

namespace SextouIA.Application.Admin;

/// <summary>Conta vista pelo painel admin, com um resumo de uso.</summary>
/// <param name="LastActivityAt">Quando a última transação foi registrada (null se nunca registrou).</param>
public record AdminUserDto(
    Guid Id,
    string Name,
    string Email,
    decimal WeeklyIncome,
    bool IsActive,
    DateTime CreatedAt,
    int TransactionCount,
    int GoalCount,
    DateTime? LastActivityAt);

/// <summary>Edição de nome, e-mail e renda pelo admin (mesmas regras do cadastro).</summary>
public record AdminUpdateUserRequest
{
    [Required(ErrorMessage = "Informe o nome.")]
    [MaxLength(100, ErrorMessage = "O nome pode ter no máximo 100 caracteres.")]
    public string Name { get; init; } = string.Empty;

    // Mesmo padrão do CHECK ck_users_email_format no banco.
    [Required(ErrorMessage = "Informe o e-mail.")]
    [MaxLength(255, ErrorMessage = "O e-mail pode ter no máximo 255 caracteres.")]
    [RegularExpression(@"^\s*[A-Za-z0-9._%+-]+@[A-Za-z0-9.-]+\.[A-Za-z]{2,}\s*$", ErrorMessage = "E-mail inválido.")]
    public string Email { get; init; } = string.Empty;

    [Range(0.01, 99_999_999.99, ErrorMessage = "A renda semanal deve ser maior que zero.")]
    public decimal WeeklyIncome { get; init; }
}

public record AdminSetPasswordRequest
{
    // BCrypt só considera os primeiros 72 bytes da senha.
    [Required(ErrorMessage = "Informe a nova senha.")]
    [StringLength(72, MinimumLength = 8, ErrorMessage = "A senha deve ter entre 8 e 72 caracteres.")]
    public string Password { get; init; } = string.Empty;
}

public record AdminSetActiveRequest
{
    public bool IsActive { get; init; }
}
