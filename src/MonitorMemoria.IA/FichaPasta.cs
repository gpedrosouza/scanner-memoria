using MonitorMemoria.Core.Models;

namespace MonitorMemoria.IA;

/// <summary>
/// Metadados agregados de uma pasta enviados ao modelo de IA — nunca inclui conteúdo bruto
/// de arquivo (seção 2 do VAULT.md: "Nunca envia conteúdo bruto de arquivo para a IA").
/// </summary>
public sealed class FichaPasta
{
    public required string Caminho { get; init; }
    public required long TamanhoTotalBytes { get; init; }
    public required int QuantidadeArquivos { get; init; }
    public required int QuantidadeSubpastas { get; init; }
    public required List<ContagemExtensao> ExtensoesPredominantes { get; init; }
    public DateTime? DataCriacao { get; init; }
    public DateTime? DataUltimaEscrita { get; init; }
    public DateTime? DataUltimoAcesso { get; init; }
    public required List<string> Atributos { get; init; }

    public static FichaPasta DeNodoPasta(NodoPasta nodo) => new()
    {
        Caminho = nodo.Caminho,
        TamanhoTotalBytes = nodo.TamanhoTotalBytes,
        QuantidadeArquivos = nodo.QuantidadeArquivos,
        QuantidadeSubpastas = nodo.Subpastas.Count,
        ExtensoesPredominantes = nodo.ExtensoesPredominantes,
        DataCriacao = nodo.DataCriacao,
        DataUltimaEscrita = nodo.DataUltimaEscrita,
        DataUltimoAcesso = nodo.DataUltimoAcesso,
        Atributos = nodo.Atributos
    };
}
