namespace SextouIA.Domain.Entities;

/// <summary>
/// Categoria de transação. UserId nulo = categoria padrão do sistema;
/// preenchido = categoria personalizada do usuário.
/// </summary>
public class Category
{
    public Guid Id { get; set; }
    public Guid? UserId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Icon { get; set; } = "tag";
    public string Color { get; set; } = "#6B7280";
    public bool IsDefault { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; }
}
