namespace MonitorMemoria.Dados;

/// <summary>Linha de <c>execucoes</c> — métricas agregadas de uma rodada completa da pipeline.</summary>
public sealed class Execucao
{
    public int Id { get; init; }
    public required DateTime Data { get; init; }
    public required int TotalPastasAnalisadas { get; init; }
    public required double EspacoRecuperavelMb { get; init; }

    /// <summary>Sempre 0 até a Fase 6 (Ação de exclusão) existir — nenhuma exclusão real é executada ainda.</summary>
    public double EspacoRecuperadoMb { get; init; }
}
