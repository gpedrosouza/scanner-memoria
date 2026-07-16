using Dapper;
using Microsoft.Data.Sqlite;

namespace MonitorMemoria.Dados;

/// <summary>Abre conexões para o banco SQLite de estado do usuário (seção 3.5 do VAULT.md) e garante o schema.</summary>
public sealed class ConexaoSqlite
{
    private readonly string _connectionString;

    static ConexaoSqlite()
    {
        // Mapeia colunas snake_case (caminho, classificacao_final, ...) para propriedades PascalCase sem exigir alias em cada SELECT
        DefaultTypeMap.MatchNamesWithUnderscores = true;
    }

    public ConexaoSqlite(string caminhoArquivoBanco)
    {
        var pasta = Path.GetDirectoryName(caminhoArquivoBanco);
        if (!string.IsNullOrEmpty(pasta)) Directory.CreateDirectory(pasta);

        _connectionString = new SqliteConnectionStringBuilder { DataSource = caminhoArquivoBanco }.ToString();
        GarantirEsquema();
    }

    /// <summary>Local padrão do banco em uma instalação Windows normal (seção 2 do VAULT.md: plataforma alvo Windows).</summary>
    public static string CaminhoPadrao =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MonitorMemoria", "dados.db");

    public SqliteConnection Abrir()
    {
        var conexao = new SqliteConnection(_connectionString);
        conexao.Open();
        return conexao;
    }

    private void GarantirEsquema()
    {
        using var conexao = Abrir();
        conexao.Execute(Esquema.Sql);
    }
}
