using System.Text.Json;

namespace MonitorMemoria.Heuristica;

public static class LeitorHeuristicas
{
    private static readonly JsonSerializerOptions Opcoes = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public static ConjuntoHeuristicas CarregarDeArquivo(string caminhoArquivo)
    {
        var json = File.ReadAllText(caminhoArquivo);
        return CarregarDeJson(json);
    }

    public static ConjuntoHeuristicas CarregarDeJson(string json)
    {
        return JsonSerializer.Deserialize<ConjuntoHeuristicas>(json, Opcoes)
               ?? throw new JsonException("heuristics.json vazio ou inválido");
    }
}
