using MonitorMemoria.Orquestrador;

namespace MonitorMemoria.Api;

/// <summary>Estado em memória de uma varredura iniciada via <c>POST /varreduras</c>.</summary>
public sealed class RegistroVarredura
{
    public required Guid Id { get; init; }
    public EstadoVarredura Estado { get; set; } = EstadoVarredura.EmAndamento;
    public RelatorioFinal? Relatorio { get; set; }
    public string? Erro { get; set; }
    public InterlocutorHttp? Interlocutor { get; init; }

    /// <summary>
    /// Estado reportado à UI: <see cref="Estado"/> só é gravado explicitamente ao final (Concluida/Erro);
    /// enquanto isso, deriva de <see cref="Interlocutor"/> ter ou não uma pergunta pendente no momento.
    /// </summary>
    public EstadoVarredura EstadoEfetivo => Estado switch
    {
        EstadoVarredura.Concluida or EstadoVarredura.Erro => Estado,
        _ => Interlocutor?.PastaPendente is not null ? EstadoVarredura.AguardandoResposta : EstadoVarredura.EmAndamento
    };
}
