namespace MonitorMemoria.Orquestrador.Exclusao;

/// <summary>Resultado de uma tentativa de mover um candidato para a quarentena.</summary>
public sealed class ResultadoExclusao
{
    public required string CaminhoOriginal { get; init; }
    public required bool Sucesso { get; init; }
    public string? CaminhoQuarentena { get; init; }
    public string? Erro { get; init; }
}
