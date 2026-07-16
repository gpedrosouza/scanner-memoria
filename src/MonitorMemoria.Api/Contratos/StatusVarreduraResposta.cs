using MonitorMemoria.Orquestrador;

namespace MonitorMemoria.Api.Contratos;

public sealed class StatusVarreduraResposta
{
    public required Guid Id { get; init; }
    public required EstadoVarredura Estado { get; init; }
    public PerguntaPendenteResposta? PerguntaPendente { get; init; }
    public RelatorioFinal? Relatorio { get; init; }
    public string? Erro { get; init; }
}
