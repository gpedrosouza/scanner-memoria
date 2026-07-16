namespace MonitorMemoria.Core.Regras;

/// <summary>
/// Matching de um padrão (<c>nome_pasta</c> ou <c>caminho</c>) contra um caminho de pasta —
/// compartilhado pelo pré-filtro heurístico e pelas preferências aprendidas do usuário,
/// que usam exatamente a mesma semântica de regra (seções 3.2 e 3.5 do VAULT.md).
/// </summary>
public static class CasadorDePadrao
{
    public static bool Corresponde(string caminhoPasta, TipoRegra tipo, string padrao)
    {
        var segmentosCaminho = NormalizarEmSegmentos(caminhoPasta);
        if (segmentosCaminho.Length == 0) return false;

        return tipo switch
        {
            TipoRegra.NomePasta => string.Equals(segmentosCaminho[^1], padrao, StringComparison.OrdinalIgnoreCase),
            TipoRegra.Caminho => ContemSegmentos(segmentosCaminho, NormalizarEmSegmentos(padrao)),
            _ => false
        };
    }

    /// <summary>true se os segmentos de <paramref name="padrao"/> aparecem, na mesma ordem e contíguos,
    /// em algum ponto dos segmentos de <paramref name="caminho"/> — casa tanto a pasta-alvo quanto suas descendentes.</summary>
    private static bool ContemSegmentos(string[] caminho, string[] padrao)
    {
        if (padrao.Length == 0 || padrao.Length > caminho.Length) return false;

        for (var inicio = 0; inicio <= caminho.Length - padrao.Length; inicio++)
        {
            var combina = true;
            for (var offset = 0; offset < padrao.Length; offset++)
            {
                if (!string.Equals(caminho[inicio + offset], padrao[offset], StringComparison.OrdinalIgnoreCase))
                {
                    combina = false;
                    break;
                }
            }

            if (combina) return true;
        }

        return false;
    }

    private static string[] NormalizarEmSegmentos(string caminho) =>
        caminho.Replace('\\', '/').Split('/', StringSplitOptions.RemoveEmptyEntries);
}
