using Microsoft.EntityFrameworkCore;
using SextouIA.Application.Admin;
using SextouIA.Domain.Entities;
using SextouIA.Infrastructure.Persistence;

namespace SextouIA.Infrastructure.Repositories;

public class AdminRepository(AppDbContext db) : IAdminRepository
{
    public async Task<IReadOnlyList<AdminUserDto>> ListUsersAsync(string? search, CancellationToken cancellationToken = default)
    {
        var query = db.Users.AsNoTracking();
        if (search is not null)
        {
            // % e _ digitados na busca valem como texto, não como curinga do LIKE.
            var pattern = "%" + search.Replace(@"\", @"\\").Replace("%", @"\%").Replace("_", @"\_") + "%";
            query = query.Where(u => EF.Functions.ILike(u.Name, pattern) || EF.Functions.ILike(u.Email, pattern));
        }

        return await Project(query.OrderByDescending(u => u.CreatedAt)).ToListAsync(cancellationToken);
    }

    public Task<AdminUserDto?> GetUserAsync(Guid id, CancellationToken cancellationToken = default) =>
        Project(db.Users.AsNoTracking().Where(u => u.Id == id)).FirstOrDefaultAsync(cancellationToken);

    public async Task DeleteUserAsync(User user, CancellationToken cancellationToken = default)
    {
        db.Users.Remove(user);
        await db.SaveChangesAsync(cancellationToken);
    }

    private IQueryable<AdminUserDto> Project(IQueryable<User> users) =>
        users.Select(u => new AdminUserDto(
            u.Id,
            u.Name,
            u.Email,
            u.WeeklyIncome,
            u.IsActive,
            u.CreatedAt,
            db.Transactions.Count(t => t.UserId == u.Id),
            db.Goals.Count(g => g.UserId == u.Id),
            db.Transactions.Where(t => t.UserId == u.Id).Max(t => (DateTime?)t.CreatedAt)));
}
