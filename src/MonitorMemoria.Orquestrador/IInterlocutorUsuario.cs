using MonitorMemoria.Core.Models;

namespace MonitorMemoria.Orquestrador;

/// <summary>
/// Abstração para "perguntar ao usuário" no modo interativo — o Orquestrador não conhece CLI, console
/// ou UI (seção 2 do VAULT.md: "Engine deve expor uma interface limpa... para não acoplar UI ao core").
/// A Fase 7 (CLI provisória) e a futura UI (Fase 8) implementam isto de acordo com sua própria interface.
/// </summary>
public interface IInterlocutorUsuario
{
    /// <summary>Pergunta ao usuário como classificar uma pasta ambígua; retorna a classificação escolhida.</summary>
    Task<Classificacao> PerguntarAsync(NodoPasta pasta, string justificativa, CancellationToken cancellationToken = default);
}
