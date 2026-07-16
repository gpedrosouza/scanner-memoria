using System.Text.Json.Serialization;

namespace MonitorMemoria.Core.Regras;

/// <summary>
/// Forma de correspondência de um padrão contra um caminho de pasta — compartilhado entre
/// as regras de <c>heuristics.json</c> (Heuristica) e as preferências aprendidas do usuário (Dados),
/// já que ambas usam o mesmo mecanismo de matching (seções 3.2 e 3.5 do VAULT.md).
/// </summary>
[JsonConverter(typeof(TipoRegraJsonConverter))]
public enum TipoRegra
{
    NomePasta,
    Caminho
}

public static class TipoRegraTexto
{
    public static string ParaTexto(TipoRegra valor) => valor switch
    {
        TipoRegra.NomePasta => "nome_pasta",
        TipoRegra.Caminho => "caminho",
        _ => throw new ArgumentOutOfRangeException(nameof(valor))
    };

    public static TipoRegra DeTexto(string valor) => valor switch
    {
        "nome_pasta" => TipoRegra.NomePasta,
        "caminho" => TipoRegra.Caminho,
        _ => throw new ArgumentOutOfRangeException(nameof(valor), $"Tipo de regra desconhecido: '{valor}'")
    };
}
