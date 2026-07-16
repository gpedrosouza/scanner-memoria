using MonitorMemoria.Core.Regras;

namespace MonitorMemoria.Heuristica;

/// <summary>
/// Classifica pastas com base nas regras de <c>heuristics.json</c> (seção 3.2 do VAULT.md),
/// sem envolver a IA. A primeira regra que bater (na ordem do arquivo) decide o veredito.
/// </summary>
public sealed class PreFiltroHeuristico
{
    private readonly List<RegraHeuristica> _regras;

    public PreFiltroHeuristico(ConjuntoHeuristicas conjunto) : this(conjunto.Regras)
    {
    }

    public PreFiltroHeuristico(IEnumerable<RegraHeuristica> regras)
    {
        _regras = regras.ToList();
    }

    public ResultadoPreFiltro? Classificar(string caminhoPasta)
    {
        foreach (var regra in _regras)
        {
            if (CasadorDePadrao.Corresponde(caminhoPasta, regra.Tipo, regra.Padrao))
            {
                return new ResultadoPreFiltro
                {
                    Classificacao = regra.Classificacao,
                    Motivo = regra.Motivo,
                    PadraoCorrespondente = regra.Padrao
                };
            }
        }

        return null;
    }
}
