using MonitorMemoria.Core.Models;

namespace MonitorMemoria.Heuristica;

/// <summary>Veredito emitido pelo pré-filtro heurístico — pasta resolvida sem gastar IA.</summary>
public sealed class ResultadoPreFiltro
{
    public required Classificacao Classificacao { get; init; }
    public required string Motivo { get; init; }
    public required string PadraoCorrespondente { get; init; }
}
