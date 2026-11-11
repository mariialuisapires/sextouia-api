using SextouIA.Application.Common;

namespace SextouIA.Infrastructure.Services;

/// <param name="timeZoneId">Fuso IANA do app, ex.: "America/Sao_Paulo" (config App:TimeZone).</param>
public class DateProvider(string timeZoneId) : IDateProvider
{
    private readonly TimeZoneInfo _timeZone = TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);

    public DateOnly Today => DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, _timeZone));

    // Colunas TIMESTAMP (sem fuso) guardam UTC; o Npgsql exige Kind diferente de Utc para esse tipo.
    public DateTime UtcNow => DateTime.SpecifyKind(DateTime.UtcNow, DateTimeKind.Unspecified);
}
