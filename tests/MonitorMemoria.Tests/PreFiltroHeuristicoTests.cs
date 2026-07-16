using MonitorMemoria.Core.Models;
using MonitorMemoria.Core.Regras;
using MonitorMemoria.Heuristica;

namespace MonitorMemoria.Tests;

public sealed class PreFiltroHeuristicoTests
{
    private static ConjuntoHeuristicas CarregarHeuristicasDoProjeto()
    {
        // sobe de tests/MonitorMemoria.Tests/bin/Debug/net8.0 até a raiz do repo
        var raizRepo = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
        var caminho = Path.Combine(raizRepo, "config", "heuristics.json");
        return LeitorHeuristicas.CarregarDeArquivo(caminho);
    }

    [Fact]
    public void Deve_carregar_heuristics_json_do_repositorio()
    {
        var conjunto = CarregarHeuristicasDoProjeto();

        Assert.Equal("1.0", conjunto.Version);
        Assert.NotEmpty(conjunto.Regras);
        Assert.Contains(conjunto.Regras, r => r.Padrao == "node_modules");
    }

    [Fact]
    public void Deve_classificar_por_nome_de_pasta_case_insensitive()
    {
        var filtro = new PreFiltroHeuristico(CarregarHeuristicasDoProjeto());

        var resultado = filtro.Classificar(@"C:\Projetos\MeuApp\NODE_MODULES");

        Assert.NotNull(resultado);
        Assert.Equal(Classificacao.LixoProvavel, resultado!.Classificacao);
        Assert.Equal("node_modules", resultado.PadraoCorrespondente);
    }

    [Fact]
    public void Deve_classificar_por_caminho_completo()
    {
        var filtro = new PreFiltroHeuristico(CarregarHeuristicasDoProjeto());

        var resultado = filtro.Classificar(@"C:\Users\Guilherme\AppData\Local\Temp");

        Assert.NotNull(resultado);
        Assert.Equal(Classificacao.LixoProvavel, resultado!.Classificacao);
    }

    [Fact]
    public void Deve_classificar_descendentes_de_um_padrao_de_caminho()
    {
        var filtro = new PreFiltroHeuristico(CarregarHeuristicasDoProjeto());

        var resultado = filtro.Classificar(@"C:\Users\Guilherme\AppData\Local\Temp\algum-subdir\arquivo-temp");

        Assert.NotNull(resultado);
        Assert.Equal(Classificacao.LixoProvavel, resultado!.Classificacao);
    }

    [Fact]
    public void Nao_deve_confundir_prefixo_parcial_de_segmento()
    {
        // "Temp" não pode casar com uma pasta chamada "Temporary" (falso positivo de substring)
        var regras = new List<RegraHeuristica>
        {
            new() { Padrao = "AppData/Local/Temp", Tipo = TipoRegra.Caminho, Classificacao = Classificacao.LixoProvavel, Motivo = "teste" }
        };
        var filtro = new PreFiltroHeuristico(regras);

        var resultado = filtro.Classificar(@"C:\Users\Guilherme\AppData\Local\Temporary");

        Assert.Null(resultado);
    }

    [Fact]
    public void Deve_retornar_null_quando_nenhuma_regra_bate()
    {
        var filtro = new PreFiltroHeuristico(CarregarHeuristicasDoProjeto());

        var resultado = filtro.Classificar(@"C:\Users\Guilherme\Documentos\FotosDeFamilia");

        Assert.Null(resultado);
    }

    [Fact]
    public void Primeira_regra_que_bate_na_ordem_do_arquivo_decide_o_veredito()
    {
        var regras = new List<RegraHeuristica>
        {
            new() { Padrao = "cache", Tipo = TipoRegra.NomePasta, Classificacao = Classificacao.LixoProvavel, Motivo = "primeira" },
            new() { Padrao = "cache", Tipo = TipoRegra.NomePasta, Classificacao = Classificacao.Util, Motivo = "segunda" }
        };
        var filtro = new PreFiltroHeuristico(regras);

        var resultado = filtro.Classificar(@"C:\Projetos\cache");

        Assert.Equal("primeira", resultado!.Motivo);
    }

    [Fact]
    public void Deve_classificar_git_como_util()
    {
        var filtro = new PreFiltroHeuristico(CarregarHeuristicasDoProjeto());

        var resultado = filtro.Classificar(@"C:\Projetos\MeuApp\.git");

        Assert.NotNull(resultado);
        Assert.Equal(Classificacao.Util, resultado!.Classificacao);
    }
}
