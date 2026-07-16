using MonitorMemoria.Core.Models;
using MonitorMemoria.Orquestrador;

namespace MonitorMemoria.Api;

/// <summary>
/// Implementação de <see cref="IInterlocutorUsuario"/> para o modo interativo via HTTP: em vez de
/// bloquear em <c>Console.ReadLine()</c> (Fase 7), suspende a varredura num <see cref="TaskCompletionSource{T}"/>
/// até a UI enviar a resposta pelo endpoint <c>POST /varreduras/{id}/respostas</c>.
/// </summary>
public sealed class InterlocutorHttp : IInterlocutorUsuario
{
    private TaskCompletionSource<Classificacao>? _pendente;

    public NodoPasta? PastaPendente { get; private set; }
    public string? JustificativaPendente { get; private set; }

    public Task<Classificacao> PerguntarAsync(NodoPasta pasta, string justificativa, CancellationToken cancellationToken = default)
    {
        var tcs = new TaskCompletionSource<Classificacao>(TaskCreationOptions.RunContinuationsAsynchronously);
        _pendente = tcs;
        PastaPendente = pasta;
        JustificativaPendente = justificativa;
        return tcs.Task;
    }

    public void Responder(Classificacao classificacao)
    {
        var tcs = _pendente ?? throw new InvalidOperationException("Não há pergunta pendente para esta varredura.");
        _pendente = null;
        PastaPendente = null;
        JustificativaPendente = null;
        tcs.TrySetResult(classificacao);
    }
}
