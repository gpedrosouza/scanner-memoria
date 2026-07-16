namespace MonitorMemoria.Core.Scanner;

public sealed class OpcoesVarredura
{
    /// <summary>Pastas com tamanho total abaixo deste limite não entram na árvore de saída (seção 3.1 do vault: 5MB).</summary>
    public long ThresholdBytes { get; init; } = 5L * 1024 * 1024;

    /// <summary>Grau máximo de paralelismo ao varrer subpastas irmãs.</summary>
    public int GrauParalelismo { get; init; } = Environment.ProcessorCount;

    /// <summary>Quantidade de extensões predominantes a reter por pasta (agregado recursivo da subárvore).</summary>
    public int TopExtensoes { get; init; } = 5;
}
