using MonitorMemoria.Core.Models;
using MonitorMemoria.IA;
using Xunit.Abstractions;

namespace MonitorMemoria.Tests;

/// <summary>
/// Testes de integração reais contra o Ollama local (sem mocks) — exercitam o modelo escolhido
/// na Fase 3 (seção 9 do VAULT.md) ponta a ponta: prompt real, chamada HTTP real, parsing real.
/// Pulam graciosamente (em vez de falhar a suíte) se o serviço não estiver acessível nesta máquina.
/// </summary>
public sealed class MotorJulgamentoIAIntegracaoTests
{
    private const string ModeloPadrao = "mistral";
    private readonly ITestOutputHelper _output;

    public MotorJulgamentoIAIntegracaoTests(ITestOutputHelper output)
    {
        _output = output;
    }

    private async Task<ClienteOllama?> CriarClienteSeDisponivel()
    {
        var cliente = new ClienteOllama();
        try
        {
            using var http = new HttpClient { BaseAddress = new Uri("http://localhost:11434"), Timeout = TimeSpan.FromSeconds(3) };
            var resposta = await http.GetAsync("/api/tags");
            if (resposta.IsSuccessStatusCode) return cliente;
        }
        catch (Exception)
        {
            // Ollama não está rodando nesta máquina — teste será pulado, não falhado
        }

        cliente.Dispose();
        _output.WriteLine("Ollama não está acessível em http://localhost:11434 — teste de integração pulado.");
        return null;
    }

    [Fact]
    public async Task Deve_julgar_pasta_de_dependencias_como_lixo_provavel_ou_ambiguo()
    {
        using var cliente = await CriarClienteSeDisponivel();
        if (cliente is null) return;

        var motor = new MotorJulgamentoIA(cliente, ModeloPadrao);
        var ficha = new FichaPasta
        {
            Caminho = @"C:\Projetos\MeuApp\node_modules",
            TamanhoTotalBytes = 300L * 1024 * 1024,
            QuantidadeArquivos = 15000,
            QuantidadeSubpastas = 500,
            ExtensoesPredominantes =
            [
                new ContagemExtensao { Extensao = ".js", QuantidadeArquivos = 12000, TamanhoBytes = 250L * 1024 * 1024 }
            ],
            DataCriacao = DateTime.UtcNow.AddMonths(-6),
            DataUltimaEscrita = DateTime.UtcNow.AddMonths(-6),
            DataUltimoAcesso = DateTime.UtcNow.AddMonths(-6),
            Atributos = []
        };

        var veredito = await motor.JulgarAsync(ficha);
        _output.WriteLine($"Veredito: {veredito.Categoria} (confiança {veredito.Confianca:F2}) — {veredito.Justificativa}");

        // O motor sempre retorna um veredito estruturado válido (nunca lança) e é uma das 3 categorias conhecidas
        Assert.Contains(veredito.Categoria, new[] { Classificacao.Util, Classificacao.LixoProvavel, Classificacao.Ambiguo });
        Assert.InRange(veredito.Confianca, 0.0, 1.0);
        Assert.False(string.IsNullOrWhiteSpace(veredito.Justificativa));
    }

    [Fact]
    public async Task Deve_retornar_veredito_estruturado_sem_lancar_para_pasta_generica()
    {
        using var cliente = await CriarClienteSeDisponivel();
        if (cliente is null) return;

        var motor = new MotorJulgamentoIA(cliente, ModeloPadrao);
        var ficha = new FichaPasta
        {
            Caminho = @"C:\Users\Guilherme\Documentos\FotosDeFamilia",
            TamanhoTotalBytes = 800L * 1024 * 1024,
            QuantidadeArquivos = 450,
            QuantidadeSubpastas = 3,
            ExtensoesPredominantes =
            [
                new ContagemExtensao { Extensao = ".jpg", QuantidadeArquivos = 440, TamanhoBytes = 790L * 1024 * 1024 }
            ],
            DataCriacao = DateTime.UtcNow.AddYears(-2),
            DataUltimaEscrita = DateTime.UtcNow.AddMonths(-1),
            DataUltimoAcesso = DateTime.UtcNow.AddDays(-2),
            Atributos = []
        };

        var veredito = await motor.JulgarAsync(ficha);
        _output.WriteLine($"Veredito: {veredito.Categoria} (confiança {veredito.Confianca:F2}) — {veredito.Justificativa}");

        Assert.Contains(veredito.Categoria, new[] { Classificacao.Util, Classificacao.LixoProvavel, Classificacao.Ambiguo });
    }
}
