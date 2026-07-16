using MonitorMemoria.Core.Models;
using MonitorMemoria.Orquestrador;

namespace MonitorMemoria.Tests;

/// <summary>Simula o usuário respondendo no modo interativo — devolve uma classificação fixa e registra as chamadas recebidas.</summary>
internal sealed class InterlocutorFalso : IInterlocutorUsuario
{
    private readonly Classificacao _resposta;

    public List<string> CaminhosPerguntados { get; } = [];

    public InterlocutorFalso(Classificacao resposta)
    {
        _resposta = resposta;
    }

    public Task<Classificacao> PerguntarAsync(NodoPasta pasta, string justificativa, CancellationToken cancellationToken = default)
    {
        CaminhosPerguntados.Add(pasta.Caminho);
        return Task.FromResult(_resposta);
    }
}
