using System.Text.Json.Serialization;

namespace MonitorMemoria.Dados;

/// <summary>
/// Origem de uma classificação registrada em <c>pastas_revisadas</c>. Refinamento da seção 3.5:
/// o vault original listava só 'heuristica' | 'ia' | 'usuario' — adicionado 'preferencia' porque o
/// pipeline (seção 3.4) tem "preferências salvas" como uma etapa própria entre heurística e IA;
/// registrar essas decisões como 'heuristica' ou 'usuario' seria enganoso.
/// </summary>
[JsonConverter(typeof(OrigemDecisaoJsonConverter))]
public enum OrigemDecisao
{
    Heuristica,
    Preferencia,
    Ia,
    Usuario
}

public static class OrigemDecisaoTexto
{
    public static string ParaTexto(OrigemDecisao valor) => valor switch
    {
        OrigemDecisao.Heuristica => "heuristica",
        OrigemDecisao.Preferencia => "preferencia",
        OrigemDecisao.Ia => "ia",
        OrigemDecisao.Usuario => "usuario",
        _ => throw new ArgumentOutOfRangeException(nameof(valor))
    };

    public static OrigemDecisao DeTexto(string valor) => valor switch
    {
        "heuristica" => OrigemDecisao.Heuristica,
        "preferencia" => OrigemDecisao.Preferencia,
        "ia" => OrigemDecisao.Ia,
        "usuario" => OrigemDecisao.Usuario,
        _ => throw new ArgumentOutOfRangeException(nameof(valor), $"Origem de decisão desconhecida: '{valor}'")
    };
}
