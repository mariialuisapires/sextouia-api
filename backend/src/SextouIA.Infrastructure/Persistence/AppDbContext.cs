using Microsoft.EntityFrameworkCore;
using SextouIA.Domain.Entities;

namespace SextouIA.Infrastructure.Persistence;

/// <summary>
/// As tabelas já existem (database/01_sextouia_database.sql é a fonte da verdade).
/// Não usamos migrations; os nomes snake_case vêm do UseSnakeCaseNamingConvention.
/// Os demais DbSets entram nas sprints em que forem usados.
/// </summary>
public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Category> Categories => Set<Category>();
}
