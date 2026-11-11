namespace SextouIA.Application.Categories;

public class CategoryService(ICategoryRepository repository)
{
    public async Task<IReadOnlyList<CategoryDto>> ListAsync(Guid? userId, CancellationToken cancellationToken = default)
    {
        var categories = await repository.ListAvailableAsync(userId, cancellationToken);

        return categories
            .Select(c => new CategoryDto(c.Id, c.Name, c.Icon, c.Color, c.IsDefault))
            .ToList();
    }
}
