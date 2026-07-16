using MonitorMemoria.Core.Regras;

namespace MonitorMemoria.Dados;

/// <summary>
/// Aplica as preferências salvas do usuário a uma pasta — tem prioridade sobre o pré-filtro
/// heurístico da Fase 2 (seção 3.4 do VAULT.md: "scanner → heurística → preferências salvas → IA",
/// mas preferências do usuário sempre vencem quando presentes, então são checadas antes da heurística).
/// Quando mais de uma preferência combina com o mesmo caminho, a mais recentemente atualizada vence.
/// </summary>
public sealed class AplicadorPreferencias
{
    private readonly List<PreferenciaUsuario> _preferencias;

    public AplicadorPreferencias(IEnumerable<PreferenciaUsuario> preferencias)
    {
        _preferencias = preferencias.OrderByDescending(p => p.AtualizadoEm).ToList();
    }

    public ResultadoPreferencia? Classificar(string caminhoPasta)
    {
        foreach (var preferencia in _preferencias)
        {
            if (CasadorDePadrao.Corresponde(caminhoPasta, preferencia.Tipo, preferencia.Padrao))
            {
                return new ResultadoPreferencia
                {
                    ClassificacaoForcada = preferencia.ClassificacaoForcada,
                    PadraoCorrespondente = preferencia.Padrao
                };
            }
        }

        return null;
    }

    /// <summary>
    /// Aplica uma preferência recém-salva imediatamente, sem esperar uma nova leitura do banco —
    /// necessário para o modo interativo do Orquestrador (Fase 5): uma decisão do usuário passa a
    /// valer para o restante da MESMA execução, não só em execuções futuras.
    /// </summary>
    public void Adicionar(PreferenciaUsuario preferencia)
    {
        _preferencias.RemoveAll(p => p.Padrao == preferencia.Padrao && p.Tipo == preferencia.Tipo);
        _preferencias.Insert(0, preferencia);
    }
}
