using System.Net;
using System.Text;
using System.Text.Json;
using MonitorMemoria.IA;

namespace MonitorMemoria.Tests;

public sealed class ClienteOllamaTests
{
    private sealed class HandlerFalso(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
    {
        public HttpRequestMessage? UltimaRequisicao { get; private set; }
        public string? CorpoUltimaRequisicao { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            UltimaRequisicao = request;
            if (request.Content is not null)
                CorpoUltimaRequisicao = await request.Content.ReadAsStringAsync(cancellationToken);
            return responder(request);
        }
    }

    [Fact]
    public async Task Deve_enviar_modelo_e_prompt_e_extrair_campo_response()
    {
        var handler = new HandlerFalso(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(
                """{"model":"llama3.1:8b","response":"{\"categoria\":\"util\",\"confianca\":0.7,\"justificativa\":\"ok\"}","done":true}""",
                Encoding.UTF8, "application/json")
        });
        using var httpClient = new HttpClient(handler) { BaseAddress = new Uri("http://localhost:11434") };
        using var cliente = new ClienteOllama(httpClient);

        var resposta = await cliente.GerarAsync("llama3.1:8b", "prompt de teste");

        Assert.Contains("\"categoria\":\"util\"", resposta);
        Assert.NotNull(handler.UltimaRequisicao);
        Assert.Equal("/api/generate", handler.UltimaRequisicao!.RequestUri!.AbsolutePath);

        using var corpoJson = JsonDocument.Parse(handler.CorpoUltimaRequisicao!);
        Assert.Equal("llama3.1:8b", corpoJson.RootElement.GetProperty("model").GetString());
        Assert.Equal("prompt de teste", corpoJson.RootElement.GetProperty("prompt").GetString());
        Assert.Equal("json", corpoJson.RootElement.GetProperty("format").GetString());
        Assert.False(corpoJson.RootElement.GetProperty("stream").GetBoolean());
    }

    [Fact]
    public async Task Deve_lancar_quando_servidor_retorna_erro()
    {
        var handler = new HandlerFalso(_ => new HttpResponseMessage(HttpStatusCode.InternalServerError));
        using var httpClient = new HttpClient(handler) { BaseAddress = new Uri("http://localhost:11434") };
        using var cliente = new ClienteOllama(httpClient);

        await Assert.ThrowsAsync<HttpRequestException>(() => cliente.GerarAsync("llama3.1:8b", "prompt"));
    }
}
