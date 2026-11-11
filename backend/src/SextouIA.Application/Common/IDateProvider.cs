namespace SextouIA.Application.Common;

public interface IDateProvider
{
    /// <summary>Data de hoje no fuso do app (America/Sao_Paulo), não do servidor.</summary>
    DateOnly Today { get; }

    /// <summary>Agora em UTC, no formato das colunas TIMESTAMP (sem fuso) do banco.</summary>
    DateTime UtcNow { get; }
}
