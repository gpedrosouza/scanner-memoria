using MonitorMemoria.Core.Models;
using MonitorMemoria.Dados;

namespace MonitorMemoria.Orquestrador;

/// <summary>Uma unidade de decisão do relatório final — uma pasta (ou subárvore inteira, quando herdada) já julgada.</summary>
public sealed class ItemRelatorio
{
    public required string Caminho { get; init; }
    public required long TamanhoBytes { get; init; }

    /// <summary>null quando <see cref="AcessoNegado"/> — pasta nunca chegou a ser classificada.</summary>
    public Classificacao? Classificacao { get; init; }

    public string? Justificativa { get; init; }
    public OrigemDecisao? Origem { get; init; }

    /// <summary>true quando o scanner (Fase 1) não conseguiu ler a pasta — nunca entra na pipeline de classificação.</summary>
    public bool AcessoNegado { get; init; }
}
