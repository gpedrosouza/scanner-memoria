using MonitorMemoria.Core.Models;

namespace MonitorMemoria.Orquestrador.Exclusao;

/// <summary>Gera a lista de candidatos a exclusão a partir de um relatório — item 1 da Fase 6.</summary>
public static class GeradorCandidatosExclusao
{
    public static IReadOnlyList<CandidatoExclusao> Gerar(RelatorioFinal relatorio) =>
        relatorio.Itens
            .Where(item => item.Classificacao == Classificacao.LixoProvavel)
            .OrderByDescending(item => item.TamanhoBytes)
            .Select(item => new CandidatoExclusao
            {
                Caminho = item.Caminho,
                TamanhoBytes = item.TamanhoBytes,
                Justificativa = item.Justificativa ?? "(sem justificativa)"
            })
            .ToList();
}
