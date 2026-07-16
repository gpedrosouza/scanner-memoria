using MonitorMemoria.Core.Models;
using MonitorMemoria.Dados;

namespace MonitorMemoria.Tests;

public sealed class RepositorioPastasRevisadasTests : IDisposable
{
    private readonly string _caminhoBanco;
    private readonly ConexaoSqlite _conexao;

    public RepositorioPastasRevisadasTests()
    {
        _caminhoBanco = Path.Combine(Path.GetTempPath(), $"monitor_memoria_teste_{Guid.NewGuid():N}.db");
        _conexao = new ConexaoSqlite(_caminhoBanco);
    }

    public void Dispose()
    {
        try { File.Delete(_caminhoBanco); } catch { /* melhor esforço */ }
    }

    [Fact]
    public async Task Deve_gravar_e_listar_uma_pasta_revisada()
    {
        var repositorio = new RepositorioPastasRevisadas(_conexao);
        var pasta = new PastaRevisada
        {
            Caminho = @"C:\Projetos\MeuApp\node_modules",
            ClassificacaoFinal = Classificacao.LixoProvavel,
            DataRevisao = new DateTime(2026, 7, 15, 10, 0, 0, DateTimeKind.Utc),
            OrigemDecisao = OrigemDecisao.Heuristica
        };

        await repositorio.RegistrarAsync(pasta);
        var todas = await repositorio.ListarTodasAsync();

        var gravada = Assert.Single(todas);
        Assert.Equal(pasta.Caminho, gravada.Caminho);
        Assert.Equal(Classificacao.LixoProvavel, gravada.ClassificacaoFinal);
        Assert.Equal(OrigemDecisao.Heuristica, gravada.OrigemDecisao);
    }

    [Fact]
    public async Task Deve_gravar_lote_de_pastas_de_uma_execucao()
    {
        var repositorio = new RepositorioPastasRevisadas(_conexao);
        var lote = new[]
        {
            new PastaRevisada { Caminho = @"C:\A", ClassificacaoFinal = Classificacao.Util, DataRevisao = DateTime.UtcNow, OrigemDecisao = OrigemDecisao.Ia },
            new PastaRevisada { Caminho = @"C:\B", ClassificacaoFinal = Classificacao.Ambiguo, DataRevisao = DateTime.UtcNow, OrigemDecisao = OrigemDecisao.Ia },
            new PastaRevisada { Caminho = @"C:\C", ClassificacaoFinal = Classificacao.LixoProvavel, DataRevisao = DateTime.UtcNow, OrigemDecisao = OrigemDecisao.Preferencia }
        };

        await repositorio.RegistrarLoteAsync(lote);
        var todas = await repositorio.ListarTodasAsync();

        Assert.Equal(3, todas.Count);
        Assert.Contains(todas, p => p.Caminho == @"C:\C" && p.OrigemDecisao == OrigemDecisao.Preferencia);
    }

    [Fact]
    public async Task Deve_persistir_entre_conexoes_diferentes_no_mesmo_arquivo()
    {
        await new RepositorioPastasRevisadas(_conexao).RegistrarAsync(new PastaRevisada
        {
            Caminho = @"C:\Persistente",
            ClassificacaoFinal = Classificacao.Util,
            DataRevisao = DateTime.UtcNow,
            OrigemDecisao = OrigemDecisao.Usuario
        });

        // nova instância de ConexaoSqlite apontando pro mesmo arquivo — simula uma nova execução do programa
        var novaConexao = new ConexaoSqlite(_caminhoBanco);
        var todas = await new RepositorioPastasRevisadas(novaConexao).ListarTodasAsync();

        Assert.Single(todas);
    }
}
