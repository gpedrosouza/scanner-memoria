using System.Globalization;
using System.Text;
using MonitorMemoria.Core;

namespace MonitorMemoria.IA;

/// <summary>Monta o prompt estruturado enviado ao Ollama a partir da ficha de metadados (seção 3.3 do VAULT.md).</summary>
public static class ConstrutorPrompt
{
    public static string Montar(FichaPasta ficha)
    {
        var sb = new StringBuilder();

        sb.AppendLine("Você ajuda a decidir se uma pasta de um computador Windows é útil ou candidata a exclusão.");
        sb.AppendLine("Baseie-se APENAS nos metadados agregados abaixo. Você não tem acesso ao conteúdo dos arquivos, só a estas estatísticas.");
        sb.AppendLine();
        sb.AppendLine("Ficha da pasta:");
        sb.AppendLine($"- Caminho: {ficha.Caminho}");
        sb.AppendLine($"- Tamanho total: {FormatadorTamanho.Formatar(ficha.TamanhoTotalBytes)}");
        sb.AppendLine($"- Quantidade de arquivos (recursivo): {ficha.QuantidadeArquivos}");
        sb.AppendLine($"- Quantidade de subpastas diretas: {ficha.QuantidadeSubpastas}");

        if (ficha.ExtensoesPredominantes.Count > 0)
        {
            sb.AppendLine("- Extensões predominantes (por espaço ocupado):");
            foreach (var ext in ficha.ExtensoesPredominantes)
                sb.AppendLine($"  - {ext.Extensao}: {ext.QuantidadeArquivos} arquivo(s), {FormatadorTamanho.Formatar(ext.TamanhoBytes)}");
        }
        else
        {
            sb.AppendLine("- Extensões predominantes: nenhuma (sem arquivos diretos relevantes)");
        }

        sb.AppendLine($"- Data de criação: {FormatarData(ficha.DataCriacao)}");
        sb.AppendLine($"- Data de última escrita: {FormatarData(ficha.DataUltimaEscrita)}");
        sb.AppendLine($"- Data de último acesso: {FormatarData(ficha.DataUltimoAcesso)}");
        sb.AppendLine($"- Atributos: {(ficha.Atributos.Count > 0 ? string.Join(", ", ficha.Atributos) : "nenhum")}");
        sb.AppendLine();
        sb.AppendLine("Responda APENAS com um objeto JSON válido, sem texto antes ou depois e sem blocos de código markdown, exatamente neste formato:");
        sb.AppendLine("""{"categoria": "util" | "lixo_provavel" | "ambiguo", "confianca": <número entre 0.0 e 1.0>, "justificativa": "<texto curto em português explicando o motivo>"}""");

        return sb.ToString();
    }

    private static string FormatarData(DateTime? data) =>
        data?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "desconhecida";
}
