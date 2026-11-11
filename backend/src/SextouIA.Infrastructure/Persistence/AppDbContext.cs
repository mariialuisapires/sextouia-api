using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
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
    public DbSet<WeeklyBudget> WeeklyBudgets => Set<WeeklyBudget>();
    public DbSet<Transaction> Transactions => Set<Transaction>();
    public DbSet<Goal> Goals => Set<Goal>();
    public DbSet<Achievement> Achievements => Set<Achievement>();
    public DbSet<AiSuggestion> AiSuggestions => Set<AiSuggestion>(); // "Ai" para gerar ai_suggestions

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // As colunas do script são TIMESTAMP (sem fuso). Sem isto o Npgsql assumiria timestamptz.
        configurationBuilder.Properties<DateTime>().HaveColumnType("timestamp without time zone");
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // created_at: DEFAULT no banco; o EF não envia no INSERT e lê o valor gerado.
        // updated_at: DEFAULT no INSERT e trigger no UPDATE; o EF nunca envia e sempre relê.
        modelBuilder.Entity<User>(user =>
        {
            user.Property(u => u.CreatedAt).HasDefaultValueSql("CURRENT_TIMESTAMP");
            user.Property(u => u.UpdatedAt).HasDefaultValueSql("CURRENT_TIMESTAMP").ValueGeneratedOnAddOrUpdate();
        });

        modelBuilder.Entity<Category>(category =>
        {
            category.Property(c => c.CreatedAt).HasDefaultValueSql("CURRENT_TIMESTAMP");
        });

        modelBuilder.Entity<WeeklyBudget>(budget =>
        {
            budget.Property(b => b.CreatedAt).HasDefaultValueSql("CURRENT_TIMESTAMP");

            // total_spent é do trigger fn_update_budget_spent: o EF nunca deve sobrescrever num UPDATE.
            budget.Property(b => b.TotalSpent).Metadata.SetAfterSaveBehavior(PropertySaveBehavior.Ignore);
        });

        modelBuilder.Entity<Transaction>(transaction =>
        {
            transaction.Property(t => t.CreatedAt).HasDefaultValueSql("CURRENT_TIMESTAMP");
            transaction.Property(t => t.UpdatedAt).HasDefaultValueSql("CURRENT_TIMESTAMP").ValueGeneratedOnAddOrUpdate();

            transaction.HasOne(t => t.Category)
                .WithMany()
                .HasForeignKey(t => t.CategoryId)
                .OnDelete(DeleteBehavior.SetNull);

            transaction.HasOne<Goal>()
                .WithMany()
                .HasForeignKey(t => t.GoalId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<Goal>(goal =>
        {
            goal.Property(g => g.CreatedAt).HasDefaultValueSql("CURRENT_TIMESTAMP");
            goal.Ignore(g => g.Remaining); // calculado, não é coluna
        });

        modelBuilder.Entity<Achievement>(achievement =>
        {
            achievement.Property(a => a.UnlockedAt).HasDefaultValueSql("CURRENT_TIMESTAMP");
        });

        modelBuilder.Entity<AiSuggestion>(suggestion =>
        {
            // DEFAULT CURRENT_TIMESTAMP = início da transação: as linhas de um lote saem com o mesmo valor.
            suggestion.Property(s => s.CreatedAt).HasDefaultValueSql("CURRENT_TIMESTAMP");
            suggestion.Property(s => s.Confidence).HasPrecision(3, 2);
        });
    }
}
