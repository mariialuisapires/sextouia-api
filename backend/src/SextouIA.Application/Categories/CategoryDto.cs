using System.ComponentModel.DataAnnotations;
using SextouIA.Domain.Entities;

namespace SextouIA.Application.Categories;

public record CategoryDto(Guid Id, string Name, string Icon, string Color, bool IsDefault)
{
    public static CategoryDto From(Category c) => new(c.Id, c.Name, c.Icon, c.Color, c.IsDefault);
}

public record CategoryRequest
{
    [Required(ErrorMessage = "Dê um nome para a categoria.")]
    [MaxLength(50, ErrorMessage = "O nome pode ter no máximo 50 caracteres.")]
    public string Name { get; init; } = string.Empty;

    /// <summary>Emoji da categoria (nas padrão, é o nome de um ícone; o app converte).</summary>
    [MaxLength(30, ErrorMessage = "Escolha um único emoji.")]
    public string? Icon { get; init; }

    // Mesmo padrão do CHECK ck_categories_color_hex.
    [RegularExpression("^#[0-9A-Fa-f]{6}$", ErrorMessage = "Cor inválida (use #RRGGBB).")]
    public string? Color { get; init; }
}
