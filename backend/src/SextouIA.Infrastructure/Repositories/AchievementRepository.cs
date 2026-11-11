using Microsoft.EntityFrameworkCore;
using Npgsql;
using SextouIA.Application.Achievements;
using SextouIA.Domain.Entities;
using SextouIA.Infrastructure.Persistence;

namespace SextouIA.Infrastructure.Repositories;

public class AchievementRepository(AppDbContext db) : IAchievementRepository
{
    public async Task<IReadOnlyList<Achievement>> ListAsync(Guid userId, CancellationToken cancellationToken = default) =>
        await db.Achievements.AsNoTracking().Where(a => a.UserId == userId).ToListAsync(cancellationToken);

    public async Task AddRangeAsync(IReadOnlyList<Achievement> achievements, CancellationToken cancellationToken = default)
    {
        db.Achievements.AddRange(achievements);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // Dashboard e tela Conquistas avaliando ao mesmo tempo: a outra requisição já gravou.
        }
        finally
        {
            foreach (var a in achievements) db.Entry(a).State = EntityState.Detached;
        }
    }
}
