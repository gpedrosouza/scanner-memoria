namespace MonitorMemoria.Orquestrador;

/// <summary>Saída agregada de uma execução completa da pipeline — ordenada por espaço ocupado (seção 3.4 do VAULT.md).</summary>
public sealed class RelatorioFinal
{
    public required IReadOnlyList<ItemRelatorio> Itens { get; init; }
    public required int TotalPastasAnalisadas { get; init; }
    public required double EspacoRecuperavelMb { get; init; }
}
