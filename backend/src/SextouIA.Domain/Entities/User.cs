namespace SextouIA.Domain.Entities;

public class User
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public decimal WeeklyIncome { get; set; }
    public string? ProfilePhoto { get; set; }
    public bool IsActive { get; set; } = true;

    // Preenchidos pelo banco (DEFAULT CURRENT_TIMESTAMP e trigger trg_users_updated_at).
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}
