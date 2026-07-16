using System.Text.Json;
using System.Text.Json.Serialization;
using MonitorMemoria.Core.Models;

namespace MonitorMemoria.IA;

/// <summary>
/// Interpreta a resposta bruta do modelo de forma defensiva — se o modelo alucinar o formato
/// (texto extra, JSON malformado, categoria desconhecida), cai em <see cref="Classificacao.Ambiguo"/>
/// em vez de propagar uma exceção (seção 7 do VAULT.md: "Parsing defensivo com... fallback para 'ambiguo'").
/// </summary>
public static class ParserVeredicto
{
    private static readonly JsonSerializerOptions Opcoes = new() { PropertyNameCaseInsensitive = true };

    public static VeredictoIA Interpretar(string respostaBruta)
    {
        if (string.IsNullOrWhiteSpace(respostaBruta))
            return Fallback("Resposta vazia do modelo");

        string json;
        try
        {
            json = ExtrairJson(respostaBruta);
        }
        catch (FormatException)
        {
            return Fallback("Nenhum objeto JSON encontrado na resposta do modelo");
        }

        VeredictoDto? dto;
        try
        {
            dto = JsonSerializer.Deserialize<VeredictoDto>(json, Opcoes);
        }
        catch (JsonException)
        {
            return Fallback("JSON malformado na resposta do modelo");
        }

        if (dto is null)
            return Fallback("Resposta do modelo desserializou como nula");

        var categoria = InterpretarCategoria(dto.Categoria);
        if (categoria is null)
            return Fallback($"Categoria desconhecida retornada pelo modelo: '{dto.Categoria}'");

        var confianca = double.IsFinite(dto.Confianca) ? Math.Clamp(dto.Confianca, 0.0, 1.0) : 0.0;
        var justificativa = string.IsNullOrWhiteSpace(dto.Justificativa) ? "(sem justificativa)" : dto.Justificativa.Trim();

        return new VeredictoIA { Categoria = categoria.Value, Confianca = confianca, Justificativa = justificativa };
    }

    private static VeredictoIA Fallback(string motivo) =>
        new() { Categoria = Classificacao.Ambiguo, Confianca = 0.0, Justificativa = motivo };

    private static Classificacao? InterpretarCategoria(string? valor) => valor?.Trim().ToLowerInvariant() switch
    {
        "util" or "útil" => Classificacao.Util,
        "lixo_provavel" or "lixo_provável" or "lixo-provavel" or "lixo provavel" => Classificacao.LixoProvavel,
        "ambiguo" or "ambíguo" or "ambigua" or "ambígua" => Classificacao.Ambiguo,
        _ => null
    };

    /// <summary>Extrai o primeiro objeto JSON top-level do texto, tolerando prosa ou blocos ```json ao redor.</summary>
    private static string ExtrairJson(string texto)
    {
        var inicio = texto.IndexOf('{');
        var fim = texto.LastIndexOf('}');
        if (inicio < 0 || fim < inicio)
            throw new FormatException("Nenhum objeto JSON encontrado");

        return texto[inicio..(fim + 1)];
    }

    private sealed class VeredictoDto
    {
        [JsonPropertyName("categoria")]
        public string? Categoria { get; init; }

        [JsonPropertyName("confianca")]
        public double Confianca { get; init; }

        [JsonPropertyName("justificativa")]
        public string? Justificativa { get; init; }
    }
}
