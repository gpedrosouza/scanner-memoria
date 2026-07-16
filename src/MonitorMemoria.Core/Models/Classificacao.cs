using System.Text.Json.Serialization;

namespace MonitorMemoria.Core.Models;

/// <summary>Veredito final de uma pasta — usado pela heurística, pela IA e persistido no SQLite (seções 3.2, 3.3 e 3.5 do VAULT.md).</summary>
[JsonConverter(typeof(ClassificacaoJsonConverter))]
public enum Classificacao
{
    Util,
    LixoProvavel,
    Ambiguo
}
