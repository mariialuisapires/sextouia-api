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
    public DbSet<User> Users => Set<User>();
    public DbSet<Category> Categories => Set<Category>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // As colunas do script são TIMESTAMP (sem fuso). Sem isto o Npgsql assumiria timestamptz.
        configurationBuilder.Properties<DateTime>().HaveColumnType("timestamp without time zone");
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Colunas com DEFAULT no banco: o EF não as envia no INSERT e lê o valor gerado de volta.
        modelBuilder.Entity<User>(user =>
        {
            user.Property(u => u.CreatedAt).HasDefaultValueSql("CURRENT_TIMESTAMP");
            user.Property(u => u.UpdatedAt).HasDefaultValueSql("CURRENT_TIMESTAMP");
        });

        modelBuilder.Entity<Category>(category =>
        {
            category.Property(c => c.CreatedAt).HasDefaultValueSql("CURRENT_TIMESTAMP");
        });
    }
}
