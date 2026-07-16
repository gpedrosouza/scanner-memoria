using MonitorMemoria.Core.Models;
using MonitorMemoria.Core.Regras;
using MonitorMemoria.Dados;

namespace MonitorMemoria.Tests;

public sealed class RepositorioPreferenciasUsuarioTests : IDisposable
{
    private readonly string _caminhoBanco;
    private readonly ConexaoSqlite _conexao;

    public RepositorioPreferenciasUsuarioTests()
    {
        _caminhoBanco = Path.Combine(Path.GetTempPath(), $"monitor_memoria_teste_{Guid.NewGuid():N}.db");
        _conexao = new ConexaoSqlite(_caminhoBanco);
    }

    public void Dispose()
    {
        try { File.Delete(_caminhoBanco); } catch { /* melhor esforço */ }
    }

    [Fact]
    public async Task Deve_salvar_e_listar_preferencia()
    {
        var repositorio = new RepositorioPreferenciasUsuario(_conexao);
        await repositorio.SalvarAsync(new PreferenciaUsuario
        {
            Padrao = "MeuProjetoEspecial",
            Tipo = TipoRegra.NomePasta,
            ClassificacaoForcada = Classificacao.Util,
            AtualizadoEm = DateTime.UtcNow
        });

        var todas = await repositorio.ListarTodasAsync();
        var preferencia = Assert.Single(todas);
        Assert.Equal("MeuProjetoEspecial", preferencia.Padrao);
        Assert.Equal(Classificacao.Util, preferencia.ClassificacaoForcada);
    }

    [Fact]
    public async Task Deve_fazer_upsert_em_vez_de_duplicar_ao_salvar_o_mesmo_padrao_de_novo()
    {
        var repositorio = new RepositorioPreferenciasUsuario(_conexao);

        await repositorio.SalvarAsync(new PreferenciaUsuario
        {
            Padrao = "Backups",
            Tipo = TipoRegra.NomePasta,
            ClassificacaoForcada = Classificacao.LixoProvavel,
            AtualizadoEm = DateTime.UtcNow
        });

        // usuário muda de ideia depois — a mesma pasta/padrão é forçada de novo com outra classificação
        await repositorio.SalvarAsync(new PreferenciaUsuario
        {
            Padrao = "Backups",
            Tipo = TipoRegra.NomePasta,
            ClassificacaoForcada = Classificacao.Util,
            AtualizadoEm = DateTime.UtcNow.AddMinutes(1)
        });

        var todas = await repositorio.ListarTodasAsync();
        var preferencia = Assert.Single(todas);
        Assert.Equal(Classificacao.Util, preferencia.ClassificacaoForcada);
    }

    [Fact]
    public async Task Deve_aplicar_preferencia_tendo_prioridade_sobre_heuristica()
    {
        // node_modules normalmente é lixo_provavel pela heurística (Fase 2), mas o usuário forçou "util" pra este caso
        var repositorio = new RepositorioPreferenciasUsuario(_conexao);
        await repositorio.SalvarAsync(new PreferenciaUsuario
        {
            Padrao = "node_modules",
            Tipo = TipoRegra.NomePasta,
            ClassificacaoForcada = Classificacao.Util,
            AtualizadoEm = DateTime.UtcNow
        });

        var aplicador = new AplicadorPreferencias(await repositorio.ListarTodasAsync());
        var resultado = aplicador.Classificar(@"C:\Projetos\MeuApp\node_modules");

        Assert.NotNull(resultado);
        Assert.Equal(Classificacao.Util, resultado!.ClassificacaoForcada);
    }

    [Fact]
    public async Task Deve_retornar_null_quando_nenhuma_preferencia_bate()
    {
        var repositorio = new RepositorioPreferenciasUsuario(_conexao);
        var aplicador = new AplicadorPreferencias(await repositorio.ListarTodasAsync());

        var resultado = aplicador.Classificar(@"C:\Qualquer\Pasta");

        Assert.Null(resultado);
    }

    [Fact]
    public async Task Preferencia_mais_recente_vence_quando_padroes_diferentes_combinam_com_o_mesmo_caminho()
    {
        var repositorio = new RepositorioPreferenciasUsuario(_conexao);
        await repositorio.SalvarAsync(new PreferenciaUsuario
        {
            Padrao = "Cache",
            Tipo = TipoRegra.NomePasta,
            ClassificacaoForcada = Classificacao.LixoProvavel,
            AtualizadoEm = DateTime.UtcNow
        });
        await repositorio.SalvarAsync(new PreferenciaUsuario
        {
            Padrao = "Projetos/App/Cache",
            Tipo = TipoRegra.Caminho,
            ClassificacaoForcada = Classificacao.Util,
            AtualizadoEm = DateTime.UtcNow.AddMinutes(5)
        });

        var aplicador = new AplicadorPreferencias(await repositorio.ListarTodasAsync());
        var resultado = aplicador.Classificar(@"C:\Projetos\App\Cache");

        Assert.Equal(Classificacao.Util, resultado!.ClassificacaoForcada);
    }
}
