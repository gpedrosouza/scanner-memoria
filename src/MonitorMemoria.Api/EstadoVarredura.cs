namespace MonitorMemoria.Api;

/// <summary>Estado observável de uma varredura em andamento — não há progresso percentual granular ainda, só estas 4 fases.</summary>
public enum EstadoVarredura
{
    EmAndamento,
    AguardandoResposta,
    Concluida,
    Erro
}
