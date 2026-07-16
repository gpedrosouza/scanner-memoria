using MonitorMemoria.Dados;

namespace MonitorMemoria.Tests;

public sealed class RepositorioExecucoesTests : IDisposable
{
    private readonly string _caminhoBanco;
    private readonly ConexaoSqlite _conexao;

    public RepositorioExecucoesTests()
    {
        _caminhoBanco = Path.Combine(Path.GetTempPath(), $"monitor_memoria_teste_{Guid.NewGuid():N}.db");
        _conexao = new ConexaoSqlite(_caminhoBanco);
    }

    public void Dispose()
    {
        try { File.Delete(_caminhoBanco); } catch { /* melhor esforço */ }
    }

    [Fact]
    public async Task Deve_registrar_e_listar_metricas_de_execucao()
    {
        var repositorio = new RepositorioExecucoes(_conexao);
        await repositorio.RegistrarAsync(new Execucao
        {
            Data = new DateTime(2026, 7, 15, 12, 0, 0, DateTimeKind.Utc),
            TotalPastasAnalisadas = 108,
            EspacoRecuperavelMb = 4523.7
        });

        var todas = await repositorio.ListarTodasAsync();
        var execucao = Assert.Single(todas);

        Assert.Equal(108, execucao.TotalPastasAnalisadas);
        Assert.Equal(4523.7, execucao.EspacoRecuperavelMb);
        Assert.Equal(0, execucao.EspacoRecuperadoMb); // Fase 6 (exclusão) ainda não existe
    }

    [Fact]
    public async Task Deve_ordenar_execucoes_da_mais_recente_para_a_mais_antiga()
    {
        var repositorio = new RepositorioExecucoes(_conexao);
        await repositorio.RegistrarAsync(new Execucao { Data = new DateTime(2026, 7, 1), TotalPastasAnalisadas = 10, EspacoRecuperavelMb = 100 });
        await repositorio.RegistrarAsync(new Execucao { Data = new DateTime(2026, 7, 15), TotalPastasAnalisadas = 20, EspacoRecuperavelMb = 200 });

        var todas = await repositorio.ListarTodasAsync();

        Assert.Equal(20, todas[0].TotalPastasAnalisadas);
        Assert.Equal(10, todas[1].TotalPastasAnalisadas);
    }
}
