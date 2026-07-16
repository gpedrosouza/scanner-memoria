using MonitorMemoria.Orquestrador;

namespace MonitorMemoria.Cli;

public sealed class ArgumentosCli
{
    public required string Caminho { get; init; }
    public ModoExecucao Modo { get; init; } = ModoExecucao.Relatorio;
    public required string CaminhoConfig { get; init; }
}

/// <summary>Parsing manual dos argumentos: <c>scan &lt;caminho&gt; [--modo=relatorio|interativo] [--config=&lt;heuristics.json&gt;]</c> (item 1 da Fase 7).</summary>
public static class AnalisadorArgumentos
{
    public const string Uso = "Uso: scan <caminho> [--modo=relatorio|interativo] [--config=<heuristics.json>]";

    public static ArgumentosCli Analisar(string[] args)
    {
        if (args.Length < 2 || !string.Equals(args[0], "scan", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException($"Comando inválido.\n{Uso}");

        var caminho = Path.GetFullPath(args[1]);
        var modo = ModoExecucao.Relatorio;
        var caminhoConfig = Path.GetFullPath(Path.Combine(Environment.CurrentDirectory, "config", "heuristics.json"));

        foreach (var arg in args.Skip(2))
        {
            if (arg.StartsWith("--modo=", StringComparison.OrdinalIgnoreCase))
            {
                var valor = arg["--modo=".Length..];
                if (!ModoExecucaoTexto.TentarInterpretar(valor, out modo))
                    throw new ArgumentException($"Modo desconhecido: '{valor}'. Use 'relatorio' ou 'interativo'.");
            }
            else if (arg.StartsWith("--config=", StringComparison.OrdinalIgnoreCase))
            {
                caminhoConfig = Path.GetFullPath(arg["--config=".Length..]);
            }
            else
            {
                throw new ArgumentException($"Argumento desconhecido: '{arg}'.\n{Uso}");
            }
        }

        return new ArgumentosCli { Caminho = caminho, Modo = modo, CaminhoConfig = caminhoConfig };
    }
}
