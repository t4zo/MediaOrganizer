namespace MediaOrganizer.Core.Updates;

/// <summary>O que a última consulta ao GitHub disse, em <c>data/update.json</c>.</summary>
public sealed class UpdateState
{
    /// <summary>Quando foi a última consulta que deu certo.</summary>
    public DateTimeOffset? CheckedAt { get; set; }

    /// <summary>A versão publicada mais nova: "1.6.0".</summary>
    public string? Latest { get; set; }
}
