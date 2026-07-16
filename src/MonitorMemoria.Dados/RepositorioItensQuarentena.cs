using Dapper;

namespace MonitorMemoria.Dados;

/// <summary>Log de tentativas de exclusão — cada movimentação (ou falha) para a quarentena vira uma linha aqui (seção 3.6 do VAULT.md).</summary>
public sealed class RepositorioItensQuarentena
{
    private readonly ConexaoSqlite _conexao;

    public RepositorioItensQuarentena(ConexaoSqlite conexao)
    {
        _conexao = conexao;
    }

    public async Task RegistrarAsync(ItemQuarentena item)
    {
        using var conexaoSql = _conexao.Abrir();
        await conexaoSql.ExecuteAsync(
            """
            INSERT INTO itens_quarentena
                (caminho_original, caminho_quarentena, tamanho_bytes, justificativa, data_movimentacao, sucesso, erro)
            VALUES
                (@CaminhoOriginal, @CaminhoQuarentena, @TamanhoBytes, @Justificativa, @DataMovimentacao, @Sucesso, @Erro)
            """,
            item);
    }

    public async Task<IReadOnlyList<ItemQuarentena>> ListarTodosAsync()
    {
        using var conexaoSql = _conexao.Abrir();
        var linhas = await conexaoSql.QueryAsync<ItemQuarentena>(
            "SELECT * FROM itens_quarentena ORDER BY data_movimentacao DESC");
        return linhas.ToList();
    }
}
