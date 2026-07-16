using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MonitorMemoria.IA;

/// <summary>Cliente HTTP para a API local do Ollama (seção 3.3 do VAULT.md).</summary>
public sealed class ClienteOllama : IDisposable
{
    private readonly HttpClient _http;
    private readonly bool _proprioHttpClient;

    public ClienteOllama(string enderecoBase = "http://localhost:11434")
    {
        _http = new HttpClient { BaseAddress = new Uri(enderecoBase), Timeout = TimeSpan.FromMinutes(5) };
        _proprioHttpClient = true;
    }

    public ClienteOllama(HttpClient httpClient)
    {
        _http = httpClient;
        _proprioHttpClient = false;
    }

    public async Task<string> GerarAsync(string modelo, string prompt, CancellationToken cancellationToken = default)
    {
        var corpo = new RequisicaoGeracao(modelo, prompt, "json", false);
        using var resposta = await _http.PostAsJsonAsync("/api/generate", corpo, cancellationToken);
        resposta.EnsureSuccessStatusCode();

        var payload = await resposta.Content.ReadFromJsonAsync<RespostaGeracao>(cancellationToken: cancellationToken);
        return payload?.Response ?? string.Empty;
    }

    public void Dispose()
    {
        if (_proprioHttpClient) _http.Dispose();
    }

    private sealed record RequisicaoGeracao(
        [property: JsonPropertyName("model")] string Model,
        [property: JsonPropertyName("prompt")] string Prompt,
        [property: JsonPropertyName("format")] string Format,
        [property: JsonPropertyName("stream")] bool Stream);

    private sealed class RespostaGeracao
    {
        [JsonPropertyName("response")]
        public string? Response { get; init; }
    }
}
