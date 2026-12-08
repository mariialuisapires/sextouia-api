using Microsoft.Extensions.DependencyInjection;
using SextouIA.Application.Admin;
using SextouIA.Application.Auth;
using SextouIA.Application.Budgets;
using SextouIA.Application.Goals;
using SextouIA.Application.Transactions;
using SextouIA.Application.Users;
using SextouIA.Infrastructure;
using SextouIA.Infrastructure.AI;
using SextouIA.Infrastructure.Auth;
using Testcontainers.PostgreSql;

namespace SextouIA.IntegrationTests;

/// <summary>
/// Sobe um PostgreSQL 16 descartável (Docker), roda o script do banco (a fonte da verdade, com os triggers)
/// e registra os serviços como a API faz. Cada "requisição" dos testes usa um scope próprio,
/// com o seu próprio DbContext, como acontece com requisições HTTP de verdade.
/// </summary>
public sealed class PostgresFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:16").Build();

    public ServiceProvider Services { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        await _container.StartAsync();

        var script = await File.ReadAllTextAsync(FindScript());
        var result = await _container.ExecScriptAsync(script);
        if (result.ExitCode != 0)
            throw new InvalidOperationException("O script do banco falhou: " + result.Stderr);

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddInfrastructure(
            _container.GetConnectionString(),
            new JwtOptions { Key = new string('k', 64), Issuer = "testes", Audience = "testes" },
            "America/Sao_Paulo",
            new AIOptions()); // sem chave: nada aqui chama a IA
        services.AddScoped<AuthService>();
        services.AddScoped<BudgetService>();
        services.AddScoped<IUserBudgetUpdater>(sp => sp.GetRequiredService<BudgetService>());
        services.AddScoped<TransactionService>();
        services.AddScoped<GoalService>();
        services.AddScoped<AdminService>();
        Services = services.BuildServiceProvider();
    }

    public async Task DisposeAsync()
    {
        await Services.DisposeAsync();
        await _container.DisposeAsync();
    }

    /// <summary>Usuário novo para cada teste (renda alta para os aportes caberem na semana).</summary>
    public async Task<Guid> NewUserAsync()
    {
        using var scope = Services.CreateScope();
        var auth = scope.ServiceProvider.GetRequiredService<AuthService>();
        var response = await auth.RegisterAsync(new RegisterRequest
        {
            Name = "Teste Integração",
            Email = $"teste-{Guid.NewGuid():N}@example.com",
            Password = "senha-de-teste-123",
            WeeklyIncome = 1000m,
        });
        return response.User.Id;
    }

    private static string FindScript()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            var path = Path.Combine(dir.FullName, "database", "01_sextouia_database.sql");
            if (File.Exists(path)) return path;
        }
        throw new FileNotFoundException("Não achei database/01_sextouia_database.sql subindo a partir da pasta do teste.");
    }
}
