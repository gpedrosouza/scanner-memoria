namespace MonitorMemoria.Orquestrador;

/// <summary>Configuração para alternar entre os modos de execução (item 5 da Fase 5).</summary>
public sealed class OpcoesOrquestrador
{
    public ModoExecucao Modo { get; init; } = ModoExecucao.Relatorio;
}
