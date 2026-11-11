using SextouIA.Application.Common;
using SextouIA.Domain.Entities;

namespace SextouIA.Application.Categories;

public class CategoryService(ICategoryRepository repository)
{
    public async Task<IReadOnlyList<CategoryDto>> ListAsync(Guid? userId, CancellationToken cancellationToken = default)
    {
        var categories = await repository.ListAvailableAsync(userId, cancellationToken);
        return categories.Select(CategoryDto.From).ToList();
    }

    public async Task<CategoryDto> CreateAsync(Guid userId, CategoryRequest request, CancellationToken cancellationToken = default)
    {
        var name = request.Name.Trim();
        if (name.Length == 0) throw new BusinessRuleException("Dê um nome para a categoria.");
        if (await repository.NameTakenAsync(userId, name, cancellationToken))
            throw new ConflictException("Já existe uma categoria com esse nome.");

        var category = new Category
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Name = name,
            Icon = string.IsNullOrWhiteSpace(request.Icon) ? "🏷️" : request.Icon.Trim(),
            Color = string.IsNullOrWhiteSpace(request.Color) ? "#6B7280" : request.Color.ToUpperInvariant(),
            IsDefault = false,
            IsActive = true,
        };
        await repository.AddAsync(category, cancellationToken);
        return CategoryDto.From(category);
    }
}
