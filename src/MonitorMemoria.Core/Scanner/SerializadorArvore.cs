using System.Text.Json;
using System.Text.Json.Serialization;
using MonitorMemoria.Core.Models;

namespace MonitorMemoria.Core.Scanner;

public static class SerializadorArvore
{
    private static readonly JsonSerializerOptions Opcoes = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public static string ParaJson(NodoPasta raiz) => JsonSerializer.Serialize(raiz, Opcoes);

    public static void EscreverArquivo(NodoPasta raiz, string caminhoArquivo) =>
        File.WriteAllText(caminhoArquivo, ParaJson(raiz));
}
