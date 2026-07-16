using MonitorMemoria.Core.Models;

namespace MonitorMemoria.IA;

/// <summary>Veredito do modelo de IA sobre uma pasta (seção 3.3 do VAULT.md).</summary>
public sealed class VeredictoIA
{
    public required Classificacao Categoria { get; init; }
    public required double Confianca { get; init; }
    public required string Justificativa { get; init; }
}
