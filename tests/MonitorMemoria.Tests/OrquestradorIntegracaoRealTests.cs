using MonitorMemoria.Core.Models;
using MonitorMemoria.Core.Regras;
using MonitorMemoria.Core.Scanner;
using MonitorMemoria.Dados;
using MonitorMemoria.Heuristica;
using MonitorMemoria.IA;
using MonitorMemoria.Orquestrador;
using Xunit.Abstractions;
using OrquestradorSut = MonitorMemoria.Orquestrador.Orquestrador;

namespace MonitorMemoria.Tests;

/// <summary>
/// Ponta a ponta real: scanner real, heuristics.json real do repositório, SQLite real em arquivo
/// temporário, e o Mistral rodando de verdade (decisão da Fase 3) — sem nenhum fake. Pula graciosamente
/// se o Ollama não estiver acessível nesta máquina, mesmo padrão já usado desde a Fase 1 (ACL) e Fase 3 (IA).
/// </summary>
public sealed class OrquestradorIntegracaoRealTests : IDisposable
{
    private readonly string _raiz;
    private readonly string _caminhoBanco;
    private readonly ITestOutputHelper _output;

    public OrquestradorIntegracaoRealTests(ITestOutputHelper output)
    {
        _output = output;

        // Fora de %TEMP% de propósito: o heuristics.json real tem uma regra para "AppData/Local/Temp"
        // que classificaria a própria raiz do teste como lixo_provável antes de chegar em "MeuProjeto".
        var baseFora = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        _raiz = Path.Combine(baseFora, "MonitorMemoria_OrqReal_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_raiz);
        _caminhoBanco = Path.Combine(Path.GetTempPath(), $"monitor_memoria_orq_real_{Guid.NewGuid():N}.db");
    }

    public void Dispose()
    {
        try { Directory.Delete(_raiz, recursive: true); } catch { /* melhor esforço */ }
        try { File.Delete(_caminhoBanco); } catch { /* melhor esforço */ }
    }

    private static void CriarArquivo(string caminho, int tamanhoBytes)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(caminho)!);
        File.WriteAllBytes(caminho, new byte[tamanhoBytes]);
    }

    private static async Task<bool> OllamaDisponivelAsync()
    {
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };
            var resposta = await http.GetAsync("http://localhost:11434/api/tags");
            return resposta.IsSuccessStatusCode;
        }
        catch
        {
            return false;
        }
    }

    [Fact]
    public async Task Pipeline_completa_real_roda_em_modo_relatorio_sem_mocks()
    {
        if (!await OllamaDisponivelAsync())
        {
            _output.WriteLine("Ollama não está acessível em http://localhost:11434 — teste de integração pulado.");
            return;
        }

        // node_modules deve ser resolvido pela heurística real, sem gastar IA
        CriarArquivo(Path.Combine(_raiz, "MeuProjeto", "node_modules", "pacote", "arquivo.bin"), 6 * 1024 * 1024);
        // pasta genérica precisa passar pela IA real
        CriarArquivo(Path.Combine(_raiz, "MeuProjeto", "src", "arquivo.cs"), 6 * 1024 * 1024);

        var raizRepo = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
        var caminhoHeuristicas = Path.Combine(raizRepo, "config", "heuristics.json");
        var heuristica = new PreFiltroHeuristico(LeitorHeuristicas.CarregarDeArquivo(caminhoHeuristicas));

        var conexao = new ConexaoSqlite(_caminhoBanco);
        using var clienteOllama = new ClienteOllama();
        var motorIA = new MotorJulgamentoIA(clienteOllama, "mistral");

        var orquestrador = new OrquestradorSut(
            new VarredorDiretorios(),
            heuristica,
            new RepositorioPreferenciasUsuario(conexao),
            new RepositorioPastasRevisadas(conexao),
            new RepositorioExecucoes(conexao),
            motorIA);

        var relatorio = await orquestrador.ExecutarAsync(_raiz, new OpcoesOrquestrador { Modo = ModoExecucao.Relatorio });

        foreach (var item in relatorio.Itens)
            _output.WriteLine($"{item.Caminho} -> {item.Classificacao} ({item.Origem}): {item.Justificativa}");

        var nodeModules = relatorio.Itens.Single(i => i.Caminho.EndsWith("node_modules"));
        Assert.Equal(Classificacao.LixoProvavel, nodeModules.Classificacao);
        Assert.Equal(OrigemDecisao.Heuristica, nodeModules.Origem);

        var src = relatorio.Itens.Single(i => i.Caminho.EndsWith("src"));
        Assert.Equal(OrigemDecisao.Ia, src.Origem);
        Assert.NotNull(src.Classificacao);

        var pastasGravadas = await new RepositorioPastasRevisadas(conexao).ListarTodasAsync();
        Assert.NotEmpty(pastasGravadas);

        var execucoes = await new RepositorioExecucoes(conexao).ListarTodasAsync();
        Assert.Single(execucoes);
    }
}
