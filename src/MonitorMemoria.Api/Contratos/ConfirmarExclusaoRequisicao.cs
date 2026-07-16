namespace MonitorMemoria.Api.Contratos;

public sealed class ConfirmarExclusaoRequisicao
{
    public required IReadOnlyList<string> Caminhos { get; init; }
}
