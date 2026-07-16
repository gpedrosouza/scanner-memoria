using System.Net;
using System.Text;
using System.Text.Json;
using MonitorMemoria.IA;

namespace MonitorMemoria.Tests;

/// <summary>
/// Simula respostas do Ollama de forma determinística para testar a lógica de controle do Orquestrador
/// sem depender da IA real estar rodando — decide o veredito a devolver conforme qual caminho de pasta
/// aparece no prompt (o `ConstrutorPrompt.Montar` sempre escreve "- Caminho: {ficha.Caminho}").
/// </summary>
internal static class FakeIA
{
    private sealed class HandlerFalso(Func<string, string> responderPorPrompt) : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var corpo = await request.Content!.ReadAsStringAsync(cancellationToken);
            using var documento = JsonDocument.Parse(corpo);
            var prompt = documento.RootElement.GetProperty("prompt").GetString() ?? "";

            var respostaIA = responderPorPrompt(prompt);
            var envelope = JsonSerializer.Serialize(new { response = respostaIA });

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(envelope, Encoding.UTF8, "application/json")
            };
        }
    }

    /// <summary>
    /// Monta um MotorJulgamentoIA fake: devolve o veredito registrado para o caminho exato da pasta sendo
    /// julgada; qualquer caminho não listado explicitamente recebe uma resposta padrão não-ambígua
    /// ("util") — assim um teste só precisa configurar os caminhos que realmente quer controlar, sem
    /// precisar enumerar toda pasta intermediária da árvore (ex.: a própria raiz da varredura).
    /// </summary>
    public static MotorJulgamentoIA CriarMotor(params (string Caminho, string CategoriaTexto, double Confianca, string Justificativa)[] respostas)
    {
        var handler = new HandlerFalso(prompt =>
        {
            var caminhoDoPrompt = ExtrairCaminho(prompt);

            foreach (var resposta in respostas)
            {
                if (string.Equals(caminhoDoPrompt, resposta.Caminho, StringComparison.OrdinalIgnoreCase))
                {
                    return JsonSerializer.Serialize(new
                    {
                        categoria = resposta.CategoriaTexto,
                        confianca = resposta.Confianca,
                        justificativa = resposta.Justificativa
                    });
                }
            }

            return JsonSerializer.Serialize(new
            {
                categoria = "util",
                confianca = 0.7,
                justificativa = "Resposta padrão de teste (caminho não configurado explicitamente)"
            });
        });

        var httpClient = new HttpClient(handler) { BaseAddress = new Uri("http://localhost:11434") };
        var cliente = new ClienteOllama(httpClient);
        return new MotorJulgamentoIA(cliente, "modelo-fake");
    }

    /// <summary>Extrai o valor exato da linha "- Caminho: X" gerada por ConstrutorPrompt.Montar — evita que
    /// um caminho-prefixo (ex.: a raiz da varredura) case incorretamente com um caminho mais profundo via substring.</summary>
    private static string ExtrairCaminho(string prompt)
    {
        const string marcador = "- Caminho: ";
        var inicio = prompt.IndexOf(marcador, StringComparison.Ordinal);
        if (inicio < 0) return "";

        inicio += marcador.Length;
        var fim = prompt.IndexOf('\n', inicio);
        var linha = fim < 0 ? prompt[inicio..] : prompt[inicio..fim];
        return linha.TrimEnd('\r').Trim();
    }
}
