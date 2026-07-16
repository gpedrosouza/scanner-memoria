using MonitorMemoria.Core;
using MonitorMemoria.Core.Models;
using MonitorMemoria.Orquestrador;

namespace MonitorMemoria.Cli;

/// <summary>Implementação concreta de <see cref="IInterlocutorUsuario"/> via console — primeira vez que o modo interativo (Fase 5) roda fora de testes.</summary>
public sealed class InterlocutorConsole : IInterlocutorUsuario
{
    public Task<Classificacao> PerguntarAsync(NodoPasta pasta, string justificativa, CancellationToken cancellationToken = default)
    {
        Console.WriteLine();
        Console.WriteLine($"AMBÍGUO: {pasta.Caminho}");
        Console.WriteLine($"  Tamanho: {FormatadorTamanho.Formatar(pasta.TamanhoTotalBytes)}");
        Console.WriteLine($"  Motivo: {justificativa}");

        while (true)
        {
            Console.Write("  Classificar como [u]til, [l]ixo provável ou [a]mbíguo (deixar pendente)? ");
            var entrada = Console.ReadLine()?.Trim().ToLowerInvariant();

            switch (entrada)
            {
                case "u": return Task.FromResult(Classificacao.Util);
                case "l": return Task.FromResult(Classificacao.LixoProvavel);
                case "a": return Task.FromResult(Classificacao.Ambiguo);
                default:
                    Console.WriteLine("  Opção inválida — digite 'u', 'l' ou 'a'.");
                    break;
            }
        }
    }
}
