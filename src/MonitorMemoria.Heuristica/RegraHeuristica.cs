using System.Text.Json.Serialization;
using MonitorMemoria.Core.Models;
using MonitorMemoria.Core.Regras;

namespace MonitorMemoria.Heuristica;

public sealed class RegraHeuristica
{
    [JsonPropertyName("padrao")]
    public required string Padrao { get; init; }

    [JsonPropertyName("tipo")]
    public required TipoRegra Tipo { get; init; }

    [JsonPropertyName("classificacao")]
    public required Classificacao Classificacao { get; init; }

    [JsonPropertyName("motivo")]
    public required string Motivo { get; init; }
}
