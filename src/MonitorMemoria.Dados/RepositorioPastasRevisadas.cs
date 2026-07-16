using Dapper;
using MonitorMemoria.Core.Models;

namespace MonitorMemoria.Dados;

/// <summary>Grava e lê o veredito final de cada pasta revisada (seção 3.5 do VAULT.md).</summary>
public sealed class RepositorioPastasRevisadas
{
    private readonly ConexaoSqlite _conexao;

    public RepositorioPastasRevisadas(ConexaoSqlite conexao)
    {
        _conexao = conexao;
    }

    public async Task RegistrarAsync(PastaRevisada pasta)
    {
        using var conexaoSql = _conexao.Abrir();
        await conexaoSql.ExecuteAsync(
            """
            INSERT INTO pastas_revisadas (caminho, classificacao_final, data_revisao, origem_decisao)
            VALUES (@Caminho, @ClassificacaoFinal, @DataRevisao, @OrigemDecisao)
            """,
            new
            {
                pasta.Caminho,
                ClassificacaoFinal = ClassificacaoTexto.ParaTexto(pasta.ClassificacaoFinal),
                pasta.DataRevisao,
                OrigemDecisao = OrigemDecisaoTexto.ParaTexto(pasta.OrigemDecisao)
            });
    }

    /// <summary>Grava o lote inteiro de uma execução — uma linha por pasta revisada (item 3 da Fase 4).</summary>
    public async Task RegistrarLoteAsync(IEnumerable<PastaRevisada> pastas)
    {
        using var conexaoSql = _conexao.Abrir();
        var parametros = pastas.Select(pasta => new
        {
            pasta.Caminho,
            ClassificacaoFinal = ClassificacaoTexto.ParaTexto(pasta.ClassificacaoFinal),
            pasta.DataRevisao,
            OrigemDecisao = OrigemDecisaoTexto.ParaTexto(pasta.OrigemDecisao)
        });

        await conexaoSql.ExecuteAsync(
            """
            INSERT INTO pastas_revisadas (caminho, classificacao_final, data_revisao, origem_decisao)
            VALUES (@Caminho, @ClassificacaoFinal, @DataRevisao, @OrigemDecisao)
            """,
            parametros);
    }

    public async Task<IReadOnlyList<PastaRevisada>> ListarTodasAsync()
    {
        using var conexaoSql = _conexao.Abrir();
        var linhas = await conexaoSql.QueryAsync<LinhaPastaRevisada>(
            "SELECT * FROM pastas_revisadas ORDER BY data_revisao DESC");

        return linhas.Select(MapearParaDominio).ToList();
    }

    private static PastaRevisada MapearParaDominio(LinhaPastaRevisada linha) => new()
    {
        Id = linha.Id,
        Caminho = linha.Caminho,
        ClassificacaoFinal = ClassificacaoTexto.DeTexto(linha.ClassificacaoFinal),
        DataRevisao = linha.DataRevisao,
        OrigemDecisao = OrigemDecisaoTexto.DeTexto(linha.OrigemDecisao)
    };

    private sealed class LinhaPastaRevisada
    {
        public int Id { get; init; }
        public string Caminho { get; init; } = "";
        public string ClassificacaoFinal { get; init; } = "";
        public DateTime DataRevisao { get; init; }
        public string OrigemDecisao { get; init; } = "";
    }
}
