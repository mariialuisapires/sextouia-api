using SextouIA.Application.Categories;
using SextouIA.Domain.Entities;

namespace SextouIA.Tests;

public class CategoryServiceTests
{
    [Fact]
    public async Task ListAsync_MapeiaCategoriasParaDto()
    {
        var alimentacao = new Category
        {
            Id = Guid.NewGuid(),
            Name = "Alimentação",
            Icon = "utensils",
            Color = "#EF4444",
            IsDefault = true,
            IsActive = true,
        };
        var service = new CategoryService(new FakeCategories(alimentacao));

        var result = await service.ListAsync(userId: null);

        var dto = Assert.Single(result);
        Assert.Equal(new CategoryDto(alimentacao.Id, "Alimentação", "utensils", "#EF4444", true), dto);
    }
}
