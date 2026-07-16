using Dapper;
using MonitorMemoria.Core.Models;
using MonitorMemoria.Core.Regras;

namespace MonitorMemoria.Dados;

/// <summary>
/// Grava e lê as preferências que o usuário forçou manualmente (seção 3.5 do VAULT.md).
/// Uma preferência é upsert por (padrao, tipo): forçar a mesma pasta/padrão de novo atualiza
/// a classificação existente em vez de acumular linhas contraditórias.
/// </summary>
public sealed class RepositorioPreferenciasUsuario
{
    private readonly ConexaoSqlite _conexao;

    public RepositorioPreferenciasUsuario(ConexaoSqlite conexao)
    {
        _conexao = conexao;
    }

    public async Task SalvarAsync(PreferenciaUsuario preferencia)
    {
        using var conexaoSql = _conexao.Abrir();
        await conexaoSql.ExecuteAsync(
            """
            INSERT INTO preferencias_usuario (padrao, tipo, classificacao_forcada, atualizado_em)
            VALUES (@Padrao, @Tipo, @ClassificacaoForcada, @AtualizadoEm)
            ON CONFLICT(padrao, tipo) DO UPDATE SET
                classificacao_forcada = excluded.classificacao_forcada,
                atualizado_em = excluded.atualizado_em
            """,
            new
            {
                preferencia.Padrao,
                Tipo = TipoRegraTexto.ParaTexto(preferencia.Tipo),
                ClassificacaoForcada = ClassificacaoTexto.ParaTexto(preferencia.ClassificacaoForcada),
                AtualizadoEm = preferencia.AtualizadoEm == default ? DateTime.UtcNow : preferencia.AtualizadoEm
            });
    }

    public async Task<IReadOnlyList<PreferenciaUsuario>> ListarTodasAsync()
    {
        using var conexaoSql = _conexao.Abrir();
        var linhas = await conexaoSql.QueryAsync<LinhaPreferencia>(
            "SELECT * FROM preferencias_usuario ORDER BY atualizado_em DESC");

        return linhas.Select(MapearParaDominio).ToList();
    }

    private static PreferenciaUsuario MapearParaDominio(LinhaPreferencia linha) => new()
    {
        Id = linha.Id,
        Padrao = linha.Padrao,
        Tipo = TipoRegraTexto.DeTexto(linha.Tipo),
        ClassificacaoForcada = ClassificacaoTexto.DeTexto(linha.ClassificacaoForcada),
        AtualizadoEm = linha.AtualizadoEm
    };

    private sealed class LinhaPreferencia
    {
        public int Id { get; init; }
        public string Padrao { get; init; } = "";
        public string Tipo { get; init; } = "";
        public string ClassificacaoForcada { get; init; } = "";
        public DateTime AtualizadoEm { get; init; }
    }
}
