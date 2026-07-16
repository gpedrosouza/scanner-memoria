using Dapper;

namespace MonitorMemoria.Dados;

/// <summary>Registra métricas agregadas de cada rodada da pipeline (seção 3.5 do VAULT.md).</summary>
public sealed class RepositorioExecucoes
{
    private readonly ConexaoSqlite _conexao;

    public RepositorioExecucoes(ConexaoSqlite conexao)
    {
        _conexao = conexao;
    }

    public async Task RegistrarAsync(Execucao execucao)
    {
        using var conexaoSql = _conexao.Abrir();
        await conexaoSql.ExecuteAsync(
            """
            INSERT INTO execucoes (data, total_pastas_analisadas, espaco_recuperavel_mb, espaco_recuperado_mb)
            VALUES (@Data, @TotalPastasAnalisadas, @EspacoRecuperavelMb, @EspacoRecuperadoMb)
            """,
            execucao);
    }

    public async Task<IReadOnlyList<Execucao>> ListarTodasAsync()
    {
        using var conexaoSql = _conexao.Abrir();
        var linhas = await conexaoSql.QueryAsync<Execucao>("SELECT * FROM execucoes ORDER BY data DESC");
        return linhas.ToList();
    }
}
