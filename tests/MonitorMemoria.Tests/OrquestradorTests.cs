using MonitorMemoria.Core.Models;
using MonitorMemoria.Core.Regras;
using MonitorMemoria.Core.Scanner;
using MonitorMemoria.Dados;
using MonitorMemoria.Heuristica;
using MonitorMemoria.Orquestrador;
using OrquestradorSut = MonitorMemoria.Orquestrador.Orquestrador;

namespace MonitorMemoria.Tests;

public sealed class OrquestradorTests : IDisposable
{
    private readonly string _raiz;
    private readonly string _caminhoBanco;
    private readonly ConexaoSqlite _conexao;
    private readonly PreFiltroHeuristico _heuristica;

    public OrquestradorTests()
    {
        _raiz = Path.Combine(Path.GetTempPath(), "MonitorMemoria_Orq_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_raiz);

        _caminhoBanco = Path.Combine(Path.GetTempPath(), $"monitor_memoria_orq_{Guid.NewGuid():N}.db");
        _conexao = new ConexaoSqlite(_caminhoBanco);

        var regras = new List<RegraHeuristica>
        {
            new() { Padrao = "node_modules", Tipo = TipoRegra.NomePasta, Classificacao = Classificacao.LixoProvavel, Motivo = "Dependências reinstaláveis" }
        };
        _heuristica = new PreFiltroHeuristico(regras);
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

    private OrquestradorSut CriarOrquestrador(MonitorMemoria.IA.MotorJulgamentoIA motorIA) => new(
        new VarredorDiretorios(),
        _heuristica,
        new RepositorioPreferenciasUsuario(_conexao),
        new RepositorioPastasRevisadas(_conexao),
        new RepositorioExecucoes(_conexao),
        motorIA);

    [Fact]
    public async Task Pasta_resolvida_por_heuristica_nao_recorre_para_subpastas()
    {
        var caminhoNodeModules = Path.Combine(_raiz, "Projeto", "node_modules");
        CriarArquivo(Path.Combine(caminhoNodeModules, "pacote-grande", "arquivo.bin"), 6 * 1024 * 1024);

        var orquestrador = CriarOrquestrador(FakeIA.CriarMotor()); // nenhuma resposta fake necessária — nunca deveria chamar a IA
        var relatorio = await orquestrador.ExecutarAsync(_raiz, new OpcoesOrquestrador());

        Assert.Single(relatorio.Itens, i => i.Caminho == caminhoNodeModules);
        Assert.DoesNotContain(relatorio.Itens, i => i.Caminho.Contains("pacote-grande"));

        var item = relatorio.Itens.Single(i => i.Caminho == caminhoNodeModules);
        Assert.Equal(Classificacao.LixoProvavel, item.Classificacao);
        Assert.Equal(OrigemDecisao.Heuristica, item.Origem);
    }

    [Fact]
    public async Task Preferencia_salva_tem_prioridade_sobre_heuristica()
    {
        var caminhoNodeModules = Path.Combine(_raiz, "Projeto", "node_modules");
        CriarArquivo(Path.Combine(caminhoNodeModules, "arquivo.bin"), 6 * 1024 * 1024);

        await new RepositorioPreferenciasUsuario(_conexao).SalvarAsync(new PreferenciaUsuario
        {
            Padrao = "node_modules",
            Tipo = TipoRegra.NomePasta,
            ClassificacaoForcada = Classificacao.Util,
            AtualizadoEm = DateTime.UtcNow
        });

        var orquestrador = CriarOrquestrador(FakeIA.CriarMotor());
        var relatorio = await orquestrador.ExecutarAsync(_raiz, new OpcoesOrquestrador());

        var item = relatorio.Itens.Single(i => i.Caminho == caminhoNodeModules);
        Assert.Equal(Classificacao.Util, item.Classificacao);
        Assert.Equal(OrigemDecisao.Preferencia, item.Origem);
    }

    [Fact]
    public async Task Veredito_de_ia_nao_ambiguo_continua_recorrendo_para_subpastas()
    {
        var caminhoPai = Path.Combine(_raiz, "ProjetoAtivo");
        var caminhoFilho = Path.Combine(caminhoPai, "cache_interno");
        CriarArquivo(Path.Combine(caminhoFilho, "arquivo.bin"), 6 * 1024 * 1024);
        CriarArquivo(Path.Combine(caminhoPai, "outro.bin"), 6 * 1024 * 1024);

        var motor = FakeIA.CriarMotor(
            (caminhoFilho, "lixo_provavel", 0.9, "Cache descartável"),
            (caminhoPai, "util", 0.8, "Projeto ativo"));

        var orquestrador = CriarOrquestrador(motor);
        var relatorio = await orquestrador.ExecutarAsync(_raiz, new OpcoesOrquestrador());

        var itemPai = relatorio.Itens.Single(i => i.Caminho == caminhoPai);
        var itemFilho = relatorio.Itens.Single(i => i.Caminho == caminhoFilho);

        Assert.Equal(Classificacao.Util, itemPai.Classificacao);
        Assert.Equal(OrigemDecisao.Ia, itemPai.Origem);
        Assert.Equal(Classificacao.LixoProvavel, itemFilho.Classificacao);
        Assert.Equal(OrigemDecisao.Ia, itemFilho.Origem);
    }

    [Fact]
    public async Task Modo_relatorio_registra_ambiguo_sem_perguntar_e_sem_interlocutor()
    {
        var caminho = Path.Combine(_raiz, "PastaAmbigua");
        CriarArquivo(Path.Combine(caminho, "arquivo.bin"), 6 * 1024 * 1024);

        var motor = FakeIA.CriarMotor((caminho, "ambiguo", 0.5, "Não dá pra saber com certeza"));
        var orquestrador = CriarOrquestrador(motor);

        var relatorio = await orquestrador.ExecutarAsync(_raiz, new OpcoesOrquestrador { Modo = ModoExecucao.Relatorio });

        var item = relatorio.Itens.Single(i => i.Caminho == caminho);
        Assert.Equal(Classificacao.Ambiguo, item.Classificacao);
        Assert.Equal(OrigemDecisao.Ia, item.Origem);
    }

    [Fact]
    public async Task Modo_interativo_sem_interlocutor_lanca_excecao()
    {
        var orquestrador = CriarOrquestrador(FakeIA.CriarMotor());

        await Assert.ThrowsAsync<ArgumentException>(() =>
            orquestrador.ExecutarAsync(_raiz, new OpcoesOrquestrador { Modo = ModoExecucao.Interativo }));
    }

    [Fact]
    public async Task Modo_interativo_pergunta_ao_usuario_em_pasta_ambigua_e_grava_como_preferencia()
    {
        var caminho = Path.Combine(_raiz, "PastaAmbigua");
        CriarArquivo(Path.Combine(caminho, "arquivo.bin"), 6 * 1024 * 1024);

        var motor = FakeIA.CriarMotor(
            (_raiz, "util", 0.8, "Raiz de desenvolvimento normal"),
            (caminho, "ambiguo", 0.5, "Não dá pra saber"));
        var orquestrador = CriarOrquestrador(motor);
        var interlocutor = new InterlocutorFalso(Classificacao.Util);

        var relatorio = await orquestrador.ExecutarAsync(_raiz, new OpcoesOrquestrador { Modo = ModoExecucao.Interativo }, interlocutor);

        Assert.Equal([caminho], interlocutor.CaminhosPerguntados);

        var item = relatorio.Itens.Single(i => i.Caminho == caminho);
        Assert.Equal(Classificacao.Util, item.Classificacao);
        Assert.Equal(OrigemDecisao.Usuario, item.Origem);

        var preferencias = await new RepositorioPreferenciasUsuario(_conexao).ListarTodasAsync();
        var preferencia = Assert.Single(preferencias);
        Assert.Equal(caminho, preferencia.Padrao);
        Assert.Equal(TipoRegra.Caminho, preferencia.Tipo);
        Assert.Equal(Classificacao.Util, preferencia.ClassificacaoForcada);
    }

    [Fact]
    public async Task Decisao_interativa_nao_recorre_para_subpastas()
    {
        var caminhoPai = Path.Combine(_raiz, "PastaAmbigua");
        var caminhoFilho = Path.Combine(caminhoPai, "sub");
        CriarArquivo(Path.Combine(caminhoFilho, "arquivo.bin"), 6 * 1024 * 1024);

        var motor = FakeIA.CriarMotor(
            (_raiz, "util", 0.8, "Raiz de desenvolvimento normal"),
            (caminhoPai, "ambiguo", 0.5, "Não dá pra saber"));
        var orquestrador = CriarOrquestrador(motor);
        var interlocutor = new InterlocutorFalso(Classificacao.LixoProvavel);

        var relatorio = await orquestrador.ExecutarAsync(_raiz, new OpcoesOrquestrador { Modo = ModoExecucao.Interativo }, interlocutor);

        Assert.Single(relatorio.Itens, i => i.Caminho == caminhoPai);
        Assert.DoesNotContain(relatorio.Itens, i => i.Caminho == caminhoFilho);
    }

    [Fact]
    public async Task Registra_lote_em_pastas_revisadas_e_metricas_em_execucoes()
    {
        var caminho = Path.Combine(_raiz, "Projeto", "node_modules");
        CriarArquivo(Path.Combine(caminho, "arquivo.bin"), 10 * 1024 * 1024);

        var orquestrador = CriarOrquestrador(FakeIA.CriarMotor());
        var relatorio = await orquestrador.ExecutarAsync(_raiz, new OpcoesOrquestrador());

        Assert.Equal(10, relatorio.EspacoRecuperavelMb, precision: 3);

        var pastasGravadas = await new RepositorioPastasRevisadas(_conexao).ListarTodasAsync();
        Assert.Contains(pastasGravadas, p => p.Caminho == caminho && p.ClassificacaoFinal == Classificacao.LixoProvavel);

        var execucoes = await new RepositorioExecucoes(_conexao).ListarTodasAsync();
        var execucao = Assert.Single(execucoes);
        Assert.Equal(10, execucao.EspacoRecuperavelMb, precision: 3);
    }

    [Fact]
    public async Task Pasta_com_acesso_negado_nao_e_classificada_nem_persistida()
    {
        var caminhoSemAcesso = Path.Combine(_raiz, "SemAcesso");
        CriarArquivo(Path.Combine(caminhoSemAcesso, "arquivo.bin"), 6 * 1024 * 1024);

        if (!AcessoNegadoHelper.TentarNegarAcesso(caminhoSemAcesso))
        {
            return; // ambiente não permite manipular ACL — teste inconclusivo, mesmo padrão da Fase 1
        }

        try
        {
            var orquestrador = CriarOrquestrador(FakeIA.CriarMotor());
            var relatorio = await orquestrador.ExecutarAsync(_raiz, new OpcoesOrquestrador());

            var item = relatorio.Itens.Single(i => i.Caminho == caminhoSemAcesso);
            Assert.True(item.AcessoNegado);
            Assert.Null(item.Classificacao);

            var pastasGravadas = await new RepositorioPastasRevisadas(_conexao).ListarTodasAsync();
            Assert.DoesNotContain(pastasGravadas, p => p.Caminho == caminhoSemAcesso);
        }
        finally
        {
            AcessoNegadoHelper.LiberarAcesso(caminhoSemAcesso);
        }
    }
}
