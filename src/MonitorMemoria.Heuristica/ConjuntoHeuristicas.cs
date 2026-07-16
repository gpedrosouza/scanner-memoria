using System.Text.Json.Serialization;

namespace MonitorMemoria.Heuristica;

public sealed class ConjuntoHeuristicas
{
    [JsonPropertyName("version")]
    public required string Version { get; init; }

    [JsonPropertyName("regras")]
    public required List<RegraHeuristica> Regras { get; init; }
}
