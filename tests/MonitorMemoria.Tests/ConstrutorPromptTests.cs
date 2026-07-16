using MonitorMemoria.Core.Models;
using MonitorMemoria.IA;

namespace MonitorMemoria.Tests;

public sealed class ConstrutorPromptTests
{
    private static FichaPasta CriarFicha() => new()
    {
        Caminho = @"C:\Projetos\MeuApp\node_modules",
        TamanhoTotalBytes = 250L * 1024 * 1024,
        QuantidadeArquivos = 12000,
        QuantidadeSubpastas = 340,
        ExtensoesPredominantes =
        [
            new ContagemExtensao { Extensao = ".js", QuantidadeArquivos = 8000, TamanhoBytes = 200L * 1024 * 1024 }
        ],
        DataCriacao = new DateTime(2026, 1, 10),
        DataUltimaEscrita = new DateTime(2026, 6, 1),
        DataUltimoAcesso = new DateTime(2026, 7, 1),
        Atributos = []
    };

    [Fact]
    public void Deve_incluir_caminho_e_metadados_agregados()
    {
        var prompt = ConstrutorPrompt.Montar(CriarFicha());

        Assert.Contains(@"C:\Projetos\MeuApp\node_modules", prompt);
        Assert.Contains("12000", prompt);
        Assert.Contains(".js", prompt);
    }

    [Fact]
    public void Deve_instruir_o_modelo_a_responder_so_com_json()
    {
        var prompt = ConstrutorPrompt.Montar(CriarFicha());

        Assert.Contains("APENAS com um objeto JSON", prompt);
        Assert.Contains("categoria", prompt);
        Assert.Contains("confianca", prompt);
        Assert.Contains("justificativa", prompt);
    }

    [Fact]
    public void Deve_lidar_com_datas_ausentes()
    {
        var ficha = CriarFicha();
        var semDatas = new FichaPasta
        {
            Caminho = ficha.Caminho,
            TamanhoTotalBytes = ficha.TamanhoTotalBytes,
            QuantidadeArquivos = ficha.QuantidadeArquivos,
            QuantidadeSubpastas = ficha.QuantidadeSubpastas,
            ExtensoesPredominantes = ficha.ExtensoesPredominantes,
            DataCriacao = null,
            DataUltimaEscrita = null,
            DataUltimoAcesso = null,
            Atributos = ficha.Atributos
        };

        var prompt = ConstrutorPrompt.Montar(semDatas);

        Assert.Contains("desconhecida", prompt);
    }
}
