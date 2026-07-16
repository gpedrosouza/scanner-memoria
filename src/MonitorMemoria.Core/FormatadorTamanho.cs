namespace MonitorMemoria.Core;

/// <summary>Formatação humana de tamanhos em bytes — compartilhada entre o prompt da IA (Fase 3) e a CLI (Fase 7).</summary>
public static class FormatadorTamanho
{
    private const double Mb = 1024 * 1024;
    private const double Gb = Mb * 1024;

    public static string Formatar(long bytes) =>
        bytes >= Gb ? $"{bytes / Gb:F2} GB" : $"{bytes / Mb:F1} MB";
}
