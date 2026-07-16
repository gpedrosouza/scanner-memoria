namespace MonitorMemoria.Core.Models;

public sealed class ContagemExtensao
{
    public required string Extensao { get; init; }
    public int QuantidadeArquivos { get; init; }
    public long TamanhoBytes { get; init; }
}
