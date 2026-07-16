namespace MonitorMemoria.Orquestrador;

/// <summary>Modos de operação do Orquestrador (seção 3.4 do VAULT.md).</summary>
public enum ModoExecucao
{
    /// <summary>Roda a pipeline inteira sem interrupção; pastas ambíguas ficam registradas como tal no relatório final.</summary>
    Relatorio,

    /// <summary>Pausa e pergunta ao usuário sempre que uma pasta é classificada como ambígua.</summary>
    Interativo
}
