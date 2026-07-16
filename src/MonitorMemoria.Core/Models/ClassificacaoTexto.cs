namespace MonitorMemoria.Core.Models;

/// <summary>Conversão texto↔enum reutilizada tanto pelo JSON (Ollama/heuristics.json) quanto pelas colunas TEXT do SQLite (Fase 4).</summary>
public static class ClassificacaoTexto
{
    public static string ParaTexto(Classificacao valor) => valor switch
    {
        Classificacao.Util => "util",
        Classificacao.LixoProvavel => "lixo_provavel",
        Classificacao.Ambiguo => "ambiguo",
        _ => throw new ArgumentOutOfRangeException(nameof(valor))
    };

    public static Classificacao DeTexto(string valor) => valor switch
    {
        "util" => Classificacao.Util,
        "lixo_provavel" => Classificacao.LixoProvavel,
        "ambiguo" => Classificacao.Ambiguo,
        _ => throw new ArgumentOutOfRangeException(nameof(valor), $"Classificação desconhecida: '{valor}'")
    };
}
