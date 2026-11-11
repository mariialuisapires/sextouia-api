using SextouIA.Application.Categories;
using SextouIA.Domain.Entities;

namespace SextouIA.Tests;

public class CategoryServiceTests
{
    private sealed class FakeCategoryRepository(params Category[] categories) : ICategoryRepository
    {
        public Task<IReadOnlyList<Category>> ListAvailableAsync(Guid? userId, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<Category>>(categories);

        public Task<bool> IsAvailableAsync(Guid userId, Guid categoryId, CancellationToken cancellationToken = default)
            => Task.FromResult(categories.Any(c => c.Id == categoryId));
    }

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
        };
        var service = new CategoryService(new FakeCategoryRepository(alimentacao));

        var result = await service.ListAsync(userId: null);

        var dto = Assert.Single(result);
        Assert.Equal(new CategoryDto(alimentacao.Id, "Alimentação", "utensils", "#EF4444", true), dto);
    }
}
