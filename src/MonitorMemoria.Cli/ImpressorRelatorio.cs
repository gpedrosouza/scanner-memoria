using MonitorMemoria.Core;
using MonitorMemoria.Core.Models;
using MonitorMemoria.Orquestrador;

namespace MonitorMemoria.Cli;

/// <summary>Exibe o relatório final formatado no terminal (item 2 da Fase 7).</summary>
public static class ImpressorRelatorio
{
    public static void Exibir(RelatorioFinal relatorio, TimeSpan tempoDecorrido)
    {
        Console.WriteLine("=== Relatório final ===");
        Console.WriteLine($"Tempo de execução: {tempoDecorrido.TotalSeconds:F1}s");
        Console.WriteLine($"Pastas analisadas: {relatorio.TotalPastasAnalisadas}");
        Console.WriteLine($"Espaço recuperável (lixo provável): {relatorio.EspacoRecuperavelMb:F1} MB");
        Console.WriteLine();

        if (relatorio.Itens.Count == 0)
        {
            Console.WriteLine("(nenhuma pasta encontrada acima do threshold de 5MB)");
            return;
        }

        foreach (var item in relatorio.Itens)
        {
            if (item.AcessoNegado)
            {
                Console.WriteLine($"[ACESSO NEGADO] {FormatadorTamanho.Formatar(item.TamanhoBytes),10}  {item.Caminho}");
                continue;
            }

            var rotulo = item.Classificacao switch
            {
                Classificacao.Util => "ÚTIL      ",
                Classificacao.LixoProvavel => "LIXO PROV.",
                Classificacao.Ambiguo => "AMBÍGUO   ",
                _ => "?         "
            };

            Console.WriteLine($"[{rotulo}] {FormatadorTamanho.Formatar(item.TamanhoBytes),10}  {item.Caminho}");
            Console.WriteLine($"             ({item.Origem}) {item.Justificativa}");
        }
    }
}
