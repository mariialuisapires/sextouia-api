using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SextouIA.Application.Achievements;
using SextouIA.Application.Admin;
using SextouIA.Application.AI;
using SextouIA.Application.Auth;
using SextouIA.Application.Budgets;
using SextouIA.Application.Categorization;
using SextouIA.Application.Categories;
using SextouIA.Application.Common;
using SextouIA.Application.Goals;
using SextouIA.Application.Imports;
using SextouIA.Application.Suggestions;
using SextouIA.Application.Transactions;
using SextouIA.Application.Users;
using SextouIA.Domain.Enums;
using SextouIA.Infrastructure.AI;
using SextouIA.Infrastructure.Auth;
using SextouIA.Infrastructure.Categorization;
using SextouIA.Infrastructure.Imports;
using SextouIA.Infrastructure.Persistence;
using SextouIA.Infrastructure.Repositories;
using SextouIA.Infrastructure.Services;

namespace SextouIA.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        string connectionString,
        JwtOptions jwtOptions,
        string timeZoneId,
        AIOptions aiOptions)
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
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IBudgetRepository, BudgetRepository>();
        services.AddScoped<ITransactionRepository, TransactionRepository>();
        services.AddScoped<IGoalRepository, GoalRepository>();
        services.AddScoped<ISuggestionRepository, SuggestionRepository>();
        services.AddScoped<IAchievementRepository, AchievementRepository>();
        services.AddScoped<IAdminRepository, AdminRepository>();
        services.AddScoped<IUnitOfWork, UnitOfWork>();

        services.AddSingleton<IDateProvider>(new DateProvider(timeZoneId));

        // Importação de extratos.
        services.AddSingleton<IStatementParser, OfxParser>();
        services.AddSingleton<IStatementParser, CsvStatementParser>();

        // IA (Claude) com as regras de palavras-chave como reserva. Sem AI:ApiKey, só regras.
        services.AddSingleton(aiOptions);
        services.AddSingleton<IAIService, LLMService>();
        services.AddSingleton<RuleBasedCategorizer>();
        services.AddSingleton<ICategorizer, AiCategorizer>();

        services.AddSingleton(jwtOptions);
        services.AddSingleton<IPasswordHasher, BcryptPasswordHasher>();
        services.AddSingleton<ITokenService, JwtTokenService>();

        return services;
    }
}
