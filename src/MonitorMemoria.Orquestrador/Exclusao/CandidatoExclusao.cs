namespace MonitorMemoria.Orquestrador.Exclusao;

/// <summary>Uma pasta classificada como <c>lixo_provavel</c>, candidata a exclusão (seção 3.6 do VAULT.md).</summary>
public sealed class CandidatoExclusao
{
    public required string Caminho { get; init; }
    public required long TamanhoBytes { get; init; }
    public required string Justificativa { get; init; }
}
