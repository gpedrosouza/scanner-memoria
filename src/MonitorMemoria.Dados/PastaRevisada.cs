using MonitorMemoria.Core.Models;

namespace MonitorMemoria.Dados;

/// <summary>Linha de <c>pastas_revisadas</c> — registro do veredito final de uma pasta em uma execução.</summary>
public sealed class PastaRevisada
{
    public int Id { get; init; }
    public required string Caminho { get; init; }
    public required Classificacao ClassificacaoFinal { get; init; }
    public required DateTime DataRevisao { get; init; }
    public required OrigemDecisao OrigemDecisao { get; init; }
}
