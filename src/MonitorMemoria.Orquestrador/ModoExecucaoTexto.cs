namespace MonitorMemoria.Orquestrador;

/// <summary>Conversão texto↔enum de <see cref="ModoExecucao"/> — compartilhada entre a CLI (Fase 7) e a API (Fase 8).</summary>
public static class ModoExecucaoTexto
{
    public static bool TentarInterpretar(string? valor, out ModoExecucao modo)
    {
        switch (valor?.Trim().ToLowerInvariant())
        {
            case "relatorio":
                modo = ModoExecucao.Relatorio;
                return true;
            case "interativo":
                modo = ModoExecucao.Interativo;
                return true;
            default:
                modo = default;
                return false;
        }
    }

    public static string ParaTexto(ModoExecucao modo) => modo switch
    {
        ModoExecucao.Relatorio => "relatorio",
        ModoExecucao.Interativo => "interativo",
        _ => throw new ArgumentOutOfRangeException(nameof(modo))
    };
}
