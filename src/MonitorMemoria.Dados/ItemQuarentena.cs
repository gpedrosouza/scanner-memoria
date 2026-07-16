namespace MonitorMemoria.Dados;

/// <summary>
/// Linha de <c>itens_quarentena</c> — log de uma tentativa de exclusão (seção 3.6 do VAULT.md).
/// Registra tanto sucessos (pasta movida para a quarentena) quanto falhas (ex.: arquivo em uso,
/// permissão negada) — <see cref="Sucesso"/> distingue os dois casos.
/// </summary>
public sealed class ItemQuarentena
{
    public int Id { get; init; }
    public required string CaminhoOriginal { get; init; }

    /// <summary>null quando <see cref="Sucesso"/> é false — a movimentação nunca chegou a acontecer.</summary>
    public string? CaminhoQuarentena { get; init; }

    public required long TamanhoBytes { get; init; }
    public required string Justificativa { get; init; }
    public required DateTime DataMovimentacao { get; init; }
    public required bool Sucesso { get; init; }
    public string? Erro { get; init; }
}
