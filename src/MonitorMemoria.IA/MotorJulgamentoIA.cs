using MonitorMemoria.Core.Models;

namespace MonitorMemoria.IA;

/// <summary>Motor de julgamento via Ollama (seção 3.3 do VAULT.md) — monta o prompt, consulta o modelo e interpreta o veredito.</summary>
public sealed class MotorJulgamentoIA
{
    private readonly ClienteOllama _cliente;
    private readonly string _modelo;

    public MotorJulgamentoIA(ClienteOllama cliente, string modelo)
    {
        _cliente = cliente;
        _modelo = modelo;
    }

    public async Task<VeredictoIA> JulgarAsync(FichaPasta ficha, CancellationToken cancellationToken = default)
    {
        var prompt = ConstrutorPrompt.Montar(ficha);

        string respostaBruta;
        try
        {
            respostaBruta = await _cliente.GerarAsync(_modelo, prompt, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return new VeredictoIA
            {
                Categoria = Classificacao.Ambiguo,
                Confianca = 0.0,
                Justificativa = $"Erro ao consultar o Ollama: {ex.Message}"
            };
        }

        return ParserVeredicto.Interpretar(respostaBruta);
    }
}
