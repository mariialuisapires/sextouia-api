using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SextouIA.Application.Categories;
using SextouIA.Domain.Enums;
using SextouIA.Infrastructure.Persistence;
using SextouIA.Infrastructure.Repositories;

namespace SextouIA.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, string connectionString)
    {
        services.AddDbContext<AppDbContext>(options =>
            options.UseNpgsql(connectionString, npgsql =>
            {
                npgsql.MapEnum<TransactionType>("transaction_type");
                npgsql.MapEnum<TransactionSource>("transaction_source");
                npgsql.MapEnum<BudgetStatus>("budget_status");
                npgsql.MapEnum<GoalStatus>("goal_status");
                npgsql.MapEnum<AchievementType>("achievement_type");
                npgsql.MapEnum<SuggestionType>("suggestion_type");
            })
            .UseSnakeCaseNamingConvention());

        services.AddScoped<ICategoryRepository, CategoryRepository>();

        return services;
    }
}
