using SextouIA.Domain.Entities;

namespace SextouIA.Application.Categories;

public record CategoryDto(Guid Id, string Name, string Icon, string Color, bool IsDefault)
{
    public static CategoryDto From(Category c) => new(c.Id, c.Name, c.Icon, c.Color, c.IsDefault);
}
