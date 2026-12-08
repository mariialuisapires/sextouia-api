using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Scalar.AspNetCore;
using SextouIA.API.Auth;
using SextouIA.API.Errors;
using SextouIA.Application.Achievements;
using SextouIA.Application.Admin;
using SextouIA.Application.Auth;
using SextouIA.Application.Budgets;
using SextouIA.Application.Categorization;
using SextouIA.Application.Categories;
using SextouIA.Application.Goals;
using SextouIA.Application.Imports;
using SextouIA.Application.Suggestions;
using SextouIA.Application.Transactions;
using SextouIA.Application.Users;
using SextouIA.Infrastructure;
using SextouIA.Infrastructure.AI;
using SextouIA.Infrastructure.Auth;

var builder = WebApplication.CreateBuilder(args);

// Render (e outros hosts de container) informam a porta na variável PORT.
if (Environment.GetEnvironmentVariable("PORT") is { Length: > 0 } port)
{
    builder.WebHost.UseUrls($"http://0.0.0.0:{port}");
}

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("ConnectionStrings:DefaultConnection não configurada.");

var jwtOptions = builder.Configuration.GetSection(JwtOptions.SectionName).Get<JwtOptions>() ?? new JwtOptions();
if (Encoding.UTF8.GetByteCount(jwtOptions.Key) < 32)
{
    throw new InvalidOperationException(
        "Jwt:Key ausente ou curta (mínimo 32 bytes). Em dev: " +
        "dotnet user-secrets set \"Jwt:Key\" \"$(openssl rand -base64 48)\" --project backend/src/SextouIA.API");
}

var timeZoneId = builder.Configuration["App:TimeZone"] ?? "America/Sao_Paulo";

// Seção "AI": Model e TimeoutSeconds no appsettings; ApiKey só em user-secrets (dev) ou AI__ApiKey (Render).
var aiOptions = builder.Configuration.GetSection(AIOptions.SectionName).Get<AIOptions>() ?? new AIOptions();

builder.Services.AddInfrastructure(connectionString, jwtOptions, timeZoneId, aiOptions);
builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<UserService>();
builder.Services.AddScoped<CategoryService>();
builder.Services.AddScoped<BudgetService>();
builder.Services.AddScoped<IUserBudgetUpdater>(sp => sp.GetRequiredService<BudgetService>());
builder.Services.AddScoped<TransactionService>();
builder.Services.AddScoped<GoalService>();
builder.Services.AddScoped<ImportService>();
builder.Services.AddScoped<CategorizationService>();
builder.Services.AddScoped<SuggestionService>();
builder.Services.AddScoped<AchievementService>();
builder.Services.AddScoped<AdminService>();

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false; // Mantém "sub", "email" e "name" com os nomes originais.
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwtOptions.Issuer,
            ValidateAudience = true,
            ValidAudience = jwtOptions.Audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtOptions.Key)),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromMinutes(1),
        };

        // Conta excluída ou desativada (painel admin) perde o acesso na hora, sem esperar o token de 7 dias vencer.
        options.Events = new JwtBearerEvents
        {
            OnTokenValidated = async context =>
            {
                var sub = context.Principal?.FindFirst(System.IdentityModel.Tokens.Jwt.JwtRegisteredClaimNames.Sub)?.Value;
                var db = context.HttpContext.RequestServices.GetRequiredService<SextouIA.Infrastructure.Persistence.AppDbContext>();
                var active = Guid.TryParse(sub, out var userId)
                    && await db.Users.AsNoTracking().AnyAsync(u => u.Id == userId && u.IsActive, context.HttpContext.RequestAborted);
                if (!active) context.Fail("Conta inexistente ou desativada.");
            },
        };
    });

// Toda rota exige JWT, exceto as marcadas com [AllowAnonymous] (auth).
// Painel admin (/admin): só os e-mails de Admin:Emails (user-secrets em dev, Admin__Emails__0 no Render).
builder.Services.AddAuthorizationBuilder()
    .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build())
    .AddPolicy(AdminOptions.Policy, policy => policy.RequireAuthenticatedUser().AddRequirements(new AdminRequirement()));
builder.Services.Configure<AdminOptions>(builder.Configuration.GetSection(AdminOptions.SectionName));
builder.Services.AddSingleton<IAuthorizationHandler, AdminAuthorizationHandler>();

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<AppExceptionHandler>();

// Enums no JSON como texto em camelCase: "expense", "income", "active", "weeklySummary"...
builder.Services.AddControllers()
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase)));
builder.Services.AddOpenApi(options => options.AddDocumentTransformer<BearerSecuritySchemeTransformer>());

var app = builder.Build();

app.Logger.LogInformation(string.IsNullOrWhiteSpace(aiOptions.ApiKey)
    ? "IA desligada (sem AI:ApiKey): categorização e sugestões usam só as regras."
    : "IA ligada: {Model}.", aiOptions.Model);

app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi().AllowAnonymous();
    app.MapScalarApiReference().AllowAnonymous();
}

// Página do painel admin (wwwroot/admin), pública; os dados vêm de /api/admin/*, que exige token de admin.
app.UseDefaultFiles();
app.UseStaticFiles();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

// Saúde da API para o Render (e para o app "acordar" o servidor gratuito, que dorme sem uso).
app.MapGet("/health", async (SextouIA.Infrastructure.Persistence.AppDbContext db, CancellationToken ct) =>
        await db.Database.CanConnectAsync(ct)
            ? Results.Ok(new { status = "ok" })
            : Results.Json(new { status = "sem banco" }, statusCode: StatusCodes.Status503ServiceUnavailable))
    .AllowAnonymous()
    .ExcludeFromDescription();

app.Run();
