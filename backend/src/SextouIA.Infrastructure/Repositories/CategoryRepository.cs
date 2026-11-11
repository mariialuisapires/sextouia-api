using Microsoft.EntityFrameworkCore;
using SextouIA.Application.Categories;
using SextouIA.Domain.Entities;
using SextouIA.Infrastructure.Persistence;

namespace SextouIA.Infrastructure.Repositories;

public class CategoryRepository(AppDbContext db) : ICategoryRepository
{
    public async Task<IReadOnlyList<Category>> ListAvailableAsync(Guid? userId, CancellationToken cancellationToken = default)
    {
        return await db.Categories
            .AsNoTracking()
            .Where(c => c.IsActive && (c.UserId == null || c.UserId == userId))
            .OrderByDescending(c => c.IsDefault)
            .ThenBy(c => c.Name)
            .ToListAsync(cancellationToken);
    }

    public Task<bool> IsAvailableAsync(Guid userId, Guid categoryId, CancellationToken cancellationToken = default) =>
        db.Categories.AnyAsync(
            c => c.Id == categoryId && c.IsActive && (c.UserId == null || c.UserId == userId),
            cancellationToken);

    public Task<Category?> GetDefaultByNameAsync(string name, CancellationToken cancellationToken = default) =>
        db.Categories.AsNoTracking().FirstOrDefaultAsync(c => c.UserId == null && c.IsActive && c.Name == name, cancellationToken);

    public Task<bool> NameTakenAsync(Guid userId, string name, CancellationToken cancellationToken = default) =>
        db.Categories.AnyAsync(
            c => c.IsActive && (c.UserId == null || c.UserId == userId) && c.Name.ToLower() == name.ToLower(),
            cancellationToken);

    public async Task AddAsync(Category category, CancellationToken cancellationToken = default)
    {
        db.Categories.Add(category);
        await db.SaveChangesAsync(cancellationToken);
    }
}
