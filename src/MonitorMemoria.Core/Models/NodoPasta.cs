namespace MonitorMemoria.Core.Models;

public sealed class NodoPasta
{
    public required string Caminho { get; init; }
    public long TamanhoTotalBytes { get; init; }
    public int QuantidadeArquivos { get; init; }
    public List<ContagemExtensao> ExtensoesPredominantes { get; init; } = [];
    public DateTime? DataCriacao { get; init; }
    public DateTime? DataUltimaEscrita { get; init; }
    public DateTime? DataUltimoAcesso { get; init; }
    public List<string> Atributos { get; init; } = [];

    /// <summary>
    /// true quando a pasta não pôde ser lida (permissão negada) — a pasta é marcada
    /// como "não analisada" em vez de interromper a varredura inteira.
    /// </summary>
    public bool AcessoNegado { get; init; }

    public List<NodoPasta> Subpastas { get; init; } = [];
}
