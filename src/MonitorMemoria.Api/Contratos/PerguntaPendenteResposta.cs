namespace MonitorMemoria.Api.Contratos;

public sealed class PerguntaPendenteResposta
{
    public required string Caminho { get; init; }
    public required long TamanhoBytes { get; init; }
    public required string Justificativa { get; init; }
}
