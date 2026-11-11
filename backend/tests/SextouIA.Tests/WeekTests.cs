using SextouIA.Domain;

namespace SextouIA.Tests;

public class WeekTests
{
    // Semana de 09/11/2026 (segunda) a 15/11/2026 (domingo).
    [Theory]
    [InlineData("2026-11-09")] // segunda
    [InlineData("2026-11-10")] // terça
    [InlineData("2026-11-11")] // quarta
    [InlineData("2026-11-12")] // quinta
    [InlineData("2026-11-13")] // sexta
    [InlineData("2026-11-14")] // sábado
    [InlineData("2026-11-15")] // domingo
    public void TodosOsDiasDaSemana_CaemNaMesmaSegundaADomingo(string dia)
    {
        var date = DateOnly.Parse(dia);

        Assert.Equal(new DateOnly(2026, 11, 9), Week.StartOf(date));
        Assert.Equal(new DateOnly(2026, 11, 15), Week.EndOf(date));
    }

    [Fact]
    public void SegundaSeguinte_ComecaNovaSemana()
    {
        Assert.Equal(new DateOnly(2026, 11, 16), Week.StartOf(new DateOnly(2026, 11, 16)));
    }

    [Fact]
    public void SemanaQueAtravessaOAno_ComecaNaSegundaDoAnoAnterior()
    {
        // 01/01/2027 é sexta-feira.
        Assert.Equal(new DateOnly(2026, 12, 28), Week.StartOf(new DateOnly(2027, 1, 1)));
        Assert.Equal(new DateOnly(2027, 1, 3), Week.EndOf(new DateOnly(2027, 1, 1)));
    }

    [Fact]
    public void Semana_TemSempreSeteDias()
    {
        var date = new DateOnly(2026, 2, 25);
        Assert.Equal(6, Week.EndOf(date).DayNumber - Week.StartOf(date).DayNumber);
    }
}
