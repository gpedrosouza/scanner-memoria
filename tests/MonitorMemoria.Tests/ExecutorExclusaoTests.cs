using MonitorMemoria.Dados;
using MonitorMemoria.Orquestrador.Exclusao;

namespace MonitorMemoria.Tests;

public sealed class ExecutorExclusaoTests : IDisposable
{
    private readonly string _raiz;
    private readonly string _caminhoBanco;
    private readonly ConexaoSqlite _conexao;
    private readonly List<string> _raizesQuarentenaParaLimpar = [];

    public ExecutorExclusaoTests()
    {
        _raiz = Path.Combine(Path.GetTempPath(), "MonitorMemoria_Exclusao_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_raiz);

        _caminhoBanco = Path.Combine(Path.GetTempPath(), $"monitor_memoria_exclusao_{Guid.NewGuid():N}.db");
        _conexao = new ConexaoSqlite(_caminhoBanco);
    }

    public void Dispose()
    {
        try { Directory.Delete(_raiz, recursive: true); } catch { /* melhor esforço */ }
        try { File.Delete(_caminhoBanco); } catch { /* melhor esforço */ }

        foreach (var raizQuarentena in _raizesQuarentenaParaLimpar)
        {
            try
            {
                new DirectoryInfo(raizQuarentena).Attributes &= ~FileAttributes.Hidden;
                Directory.Delete(raizQuarentena, recursive: true);
            }
            catch { /* melhor esforço */ }
        }
    }

    private static void CriarPasta(string caminho)
    {
        Directory.CreateDirectory(caminho);
        File.WriteAllBytes(Path.Combine(caminho, "arquivo.bin"), new byte[1024]);
    }

    private string RaizQuarentenaEsperada()
    {
        var raiz = Path.Combine(Path.GetPathRoot(_raiz)!, "$MonitorMemoria.Quarentena");
        _raizesQuarentenaParaLimpar.Add(raiz);
        return raiz;
    }

    [Fact]
    public async Task So_move_candidatos_que_estejam_na_lista_de_confirmados()
    {
        var caminhoConfirmado = Path.Combine(_raiz, "ConfirmadoParaExcluir");
        var caminhoNaoConfirmado = Path.Combine(_raiz, "NaoConfirmado");
        CriarPasta(caminhoConfirmado);
        CriarPasta(caminhoNaoConfirmado);
        RaizQuarentenaEsperada();

        var candidatos = new List<CandidatoExclusao>
        {
            new() { Caminho = caminhoConfirmado, TamanhoBytes = 1024, Justificativa = "lixo" },
            new() { Caminho = caminhoNaoConfirmado, TamanhoBytes = 1024, Justificativa = "lixo" }
        };

        var executor = new ExecutorExclusao(new RepositorioItensQuarentena(_conexao));
        var resultados = await executor.ExcluirAsync(candidatos, new HashSet<string> { caminhoConfirmado });

        Assert.Single(resultados);
        Assert.False(Directory.Exists(caminhoConfirmado), "a pasta confirmada deveria ter sido movida");
        Assert.True(Directory.Exists(caminhoNaoConfirmado), "a pasta NÃO confirmada não deveria ser tocada");
    }

    [Fact]
    public async Task Move_pasta_confirmada_para_quarentena_na_mesma_unidade_e_marca_oculta()
    {
        var caminhoOriginal = Path.Combine(_raiz, "PastaLixo");
        CriarPasta(caminhoOriginal);
        var raizQuarentena = RaizQuarentenaEsperada();

        var candidatos = new List<CandidatoExclusao> { new() { Caminho = caminhoOriginal, TamanhoBytes = 1024, Justificativa = "lixo" } };
        var executor = new ExecutorExclusao(new RepositorioItensQuarentena(_conexao));

        var resultados = await executor.ExcluirAsync(candidatos, new HashSet<string> { caminhoOriginal });

        var resultado = Assert.Single(resultados);
        Assert.True(resultado.Sucesso);
        Assert.NotNull(resultado.CaminhoQuarentena);
        Assert.False(Directory.Exists(caminhoOriginal));
        Assert.True(Directory.Exists(resultado.CaminhoQuarentena));
        Assert.StartsWith(raizQuarentena, resultado.CaminhoQuarentena);

        // conteúdo original precisa ter sobrevivido à movimentação, não só a pasta vazia
        Assert.True(File.Exists(Path.Combine(resultado.CaminhoQuarentena!, "arquivo.bin")));

        var infoQuarentena = new DirectoryInfo(raizQuarentena);
        Assert.True(infoQuarentena.Attributes.HasFlag(FileAttributes.Hidden));
    }

    [Fact]
    public async Task Registra_sucesso_em_itens_quarentena()
    {
        var caminhoOriginal = Path.Combine(_raiz, "PastaLixo");
        CriarPasta(caminhoOriginal);
        RaizQuarentenaEsperada();

        var candidatos = new List<CandidatoExclusao> { new() { Caminho = caminhoOriginal, TamanhoBytes = 1024, Justificativa = "cache descartável" } };
        var repositorio = new RepositorioItensQuarentena(_conexao);
        var executor = new ExecutorExclusao(repositorio);

        await executor.ExcluirAsync(candidatos, new HashSet<string> { caminhoOriginal });

        var itens = await repositorio.ListarTodosAsync();
        var item = Assert.Single(itens);
        Assert.True(item.Sucesso);
        Assert.Equal(caminhoOriginal, item.CaminhoOriginal);
        Assert.NotNull(item.CaminhoQuarentena);
        Assert.Null(item.Erro);
        Assert.Equal("cache descartável", item.Justificativa);
    }

    [Fact]
    public async Task Registra_falha_sem_derrubar_o_restante_do_lote()
    {
        var caminhoInexistente = Path.Combine(_raiz, "NaoExiste");
        var caminhoValido = Path.Combine(_raiz, "PastaValida");
        CriarPasta(caminhoValido);
        RaizQuarentenaEsperada();

        var candidatos = new List<CandidatoExclusao>
        {
            new() { Caminho = caminhoInexistente, TamanhoBytes = 1024, Justificativa = "lixo" },
            new() { Caminho = caminhoValido, TamanhoBytes = 1024, Justificativa = "lixo" }
        };

        var repositorio = new RepositorioItensQuarentena(_conexao);
        var executor = new ExecutorExclusao(repositorio);

        var resultados = await executor.ExcluirAsync(candidatos, new HashSet<string> { caminhoInexistente, caminhoValido });

        Assert.Equal(2, resultados.Count);

        var falha = resultados.Single(r => r.CaminhoOriginal == caminhoInexistente);
        Assert.False(falha.Sucesso);
        Assert.NotNull(falha.Erro);

        var sucesso = resultados.Single(r => r.CaminhoOriginal == caminhoValido);
        Assert.True(sucesso.Sucesso);
        Assert.False(Directory.Exists(caminhoValido), "a segunda pasta deveria ter sido movida normalmente, mesmo após a falha da primeira");

        var itens = await repositorio.ListarTodosAsync();
        Assert.Equal(2, itens.Count);
        Assert.Contains(itens, i => !i.Sucesso && i.CaminhoOriginal == caminhoInexistente);
        Assert.Contains(itens, i => i.Sucesso && i.CaminhoOriginal == caminhoValido);
    }

    [Fact]
    public async Task Nao_colide_quando_duas_pastas_com_mesmo_nome_sao_movidas_no_mesmo_lote()
    {
        var caminhoA = Path.Combine(_raiz, "ProjetoA", "node_modules");
        var caminhoB = Path.Combine(_raiz, "ProjetoB", "node_modules");
        CriarPasta(caminhoA);
        CriarPasta(caminhoB);
        RaizQuarentenaEsperada();

        var candidatos = new List<CandidatoExclusao>
        {
            new() { Caminho = caminhoA, TamanhoBytes = 1024, Justificativa = "lixo" },
            new() { Caminho = caminhoB, TamanhoBytes = 1024, Justificativa = "lixo" }
        };

        var executor = new ExecutorExclusao(new RepositorioItensQuarentena(_conexao));
        var resultados = await executor.ExcluirAsync(candidatos, new HashSet<string> { caminhoA, caminhoB });

        Assert.All(resultados, r => Assert.True(r.Sucesso));
        Assert.Equal(2, resultados.Select(r => r.CaminhoQuarentena).Distinct().Count());
    }
}
