using MonitorMemoria.Core.Models;

namespace MonitorMemoria.Dados;

/// <summary>Veredito aplicado a partir de uma preferência salva do usuário — pasta resolvida sem heurística nem IA.</summary>
public sealed class ResultadoPreferencia
{
    public required Classificacao ClassificacaoForcada { get; init; }
    public required string PadraoCorrespondente { get; init; }
}
