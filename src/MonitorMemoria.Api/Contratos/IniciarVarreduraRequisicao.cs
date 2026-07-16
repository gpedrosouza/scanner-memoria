namespace MonitorMemoria.Api.Contratos;

public sealed class IniciarVarreduraRequisicao
{
    public required string Caminho { get; init; }
    public string Modo { get; init; } = "relatorio";
    public string? ConfigHeuristicas { get; init; }
}
