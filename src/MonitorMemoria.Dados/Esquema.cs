namespace MonitorMemoria.Dados;

/// <summary>
/// Schema SQLite — refinamento da seção 3.5 do VAULT.md (mudanças documentadas na seção 9, sessões das Fases 4 e 6):
/// adicionada coluna <c>tipo</c> em <c>preferencias_usuario</c> (necessária para aplicar a preferência com a
/// mesma semântica nome_pasta/caminho das regras heurísticas), <c>UNIQUE(padrao, tipo)</c> + <c>atualizado_em</c>
/// para que uma preferência seja upsert (uma única fonte de verdade por padrão, não linhas acumuladas),
/// e <c>origem_decisao</c> passa a aceitar também <c>'preferencia'</c> além de heuristica/ia/usuario.
/// A Fase 6 adiciona <c>itens_quarentena</c> — log de toda tentativa de exclusão (sucesso ou falha),
/// já que a decisão da Fase 6 foi mover para quarentena em vez de apagar direto (ver seção 9).
/// </summary>
internal static class Esquema
{
    public const string Sql = """
        CREATE TABLE IF NOT EXISTS pastas_revisadas (
            id INTEGER PRIMARY KEY AUTOINCREMENT,
            caminho TEXT NOT NULL,
            classificacao_final TEXT NOT NULL,
            data_revisao DATETIME NOT NULL,
            origem_decisao TEXT NOT NULL
        );

        CREATE TABLE IF NOT EXISTS preferencias_usuario (
            id INTEGER PRIMARY KEY AUTOINCREMENT,
            padrao TEXT NOT NULL,
            tipo TEXT NOT NULL,
            classificacao_forcada TEXT NOT NULL,
            atualizado_em DATETIME NOT NULL,
            UNIQUE(padrao, tipo)
        );

        CREATE TABLE IF NOT EXISTS execucoes (
            id INTEGER PRIMARY KEY AUTOINCREMENT,
            data DATETIME NOT NULL,
            total_pastas_analisadas INTEGER NOT NULL,
            espaco_recuperavel_mb REAL NOT NULL,
            espaco_recuperado_mb REAL NOT NULL DEFAULT 0
        );

        CREATE TABLE IF NOT EXISTS itens_quarentena (
            id INTEGER PRIMARY KEY AUTOINCREMENT,
            caminho_original TEXT NOT NULL,
            caminho_quarentena TEXT,
            tamanho_bytes INTEGER NOT NULL,
            justificativa TEXT NOT NULL,
            data_movimentacao DATETIME NOT NULL,
            sucesso INTEGER NOT NULL,
            erro TEXT
        );
        """;
}
