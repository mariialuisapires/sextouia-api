using System.Globalization;
using SextouIA.Application.AI;

namespace SextouIA.Application.Suggestions;

/// <summary>
/// Análise da semana sem IA (sem AI:ApiKey ou se o Claude falhar). Usa só os números do resumo,
/// no mesmo formato da resposta da IA, com confiança menor.
/// </summary>
public static class RuleBasedAdvice
{
    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");
    private static string Money(decimal v) => v.ToString("C", PtBr);

    public static WeeklyAdvice Create(WeeklySnapshot s)
    {
        var days = Math.Max(s.DaysLeft, 1);
        var top = s.SpendingByCategory.OrderByDescending(c => c.Amount).FirstOrDefault();
        var totalByCategory = s.SpendingByCategory.Sum(c => c.Amount);

        var headline = s.Available < 0
            ? new AdviceItem(
                "Orçamento da semana ultrapassado",
                $"Você já passou {Money(-s.Available)} do planejado. Vale segurar os gastos até domingo.")
            : s.PercentSpent >= 80
                ? new AdviceItem(
                    $"Atenção: {s.PercentSpent.ToString("0.#", PtBr)}% do orçamento já foi",
                    $"Restam {Money(s.Available)} para {days} dia(s), cerca de {Money(s.Available / days)} por dia.")
                : new AdviceItem(
                    $"Você tem {Money(s.Available)} para {days} dia(s)",
                    $"Dá cerca de {Money(s.Available / days)} por dia até domingo.");

        string insight;
        if (top is null)
        {
            insight = $"Ainda não há despesas nesta semana. Seu orçamento é de {Money(s.TotalBudget)}.";
        }
        else
        {
            var share = totalByCategory > 0 ? top.Amount / totalByCategory * 100 : 0;
            insight = $"Você gastou {Money(s.TotalSpent)} de {Money(s.TotalBudget)} ({s.PercentSpent.ToString("0.#", PtBr)}%). " +
                      $"{top.Category} é onde mais saiu dinheiro: {Money(top.Amount)} ({share.ToString("0", PtBr)}% dos gastos).";
            var avg = s.AveragePreviousWeeks.FirstOrDefault(a => a.Category == top.Category);
            if (avg is not null && avg.AveragePerWeek > 0)
            {
                var diff = (top.Amount - avg.AveragePerWeek) / avg.AveragePerWeek * 100;
                insight += diff >= 0
                    ? $" Isso está {diff.ToString("0", PtBr)}% acima da sua média das últimas semanas."
                    : $" Isso está {(-diff).ToString("0", PtBr)}% abaixo da sua média das últimas semanas.";
            }
        }

        var tips = new List<AdviceItem>
        {
            new("Defina um limite por dia",
                s.Available > 0
                    ? $"Com {Money(s.Available)} disponíveis, gastar até {Money(s.Available / days)} por dia fecha a semana no azul."
                    : "Evite novas compras até domingo e comece a próxima semana revisando o que pesou mais."),
        };

        if (top is not null)
        {
            var cut = Math.Round(top.Amount * 0.2m, 2);
            tips.Add(new($"Reduza {top.Category.ToLower(PtBr)}",
                $"Cortar 20% em {top.Category} na próxima semana economiza cerca de {Money(cut)}."));
        }

        var goal = s.ActiveGoals.Where(g => g.WeeklyAmount is > 0).OrderBy(g => g.Deadline).FirstOrDefault();
        tips.Add(goal is not null
            ? new($"Reserve para \"{goal.Title}\"",
                $"Guardando {Money(goal.WeeklyAmount!.Value)} por semana você chega lá no prazo.")
            : s.ActiveGoals.Count > 0
                ? new($"Guarde um pouco para \"{s.ActiveGoals[0].Title}\"",
                    "Mesmo um valor pequeno por semana faz a meta andar.")
                : new("Crie uma meta", "Ter um objetivo (uma viagem, uma reserva) ajuda a decidir onde cortar."));

        if (tips.Count < 3)
            tips.Add(new("Revise as assinaturas", "Confira se todos os serviços mensais ainda fazem sentido para você."));

        // Poucos dados = análise menos confiável.
        var confidence = s.ExpenseCount >= 5 ? 0.5m : 0.35m;
        return new WeeklyAdvice(headline, insight, tips.Take(3).ToList(), confidence);
    }
}
