using MonitorMemoria.Core.Models;
using MonitorMemoria.IA;

namespace MonitorMemoria.Tests;

public sealed class ParserVeredictoTests
{
    [Fact]
    public void Deve_interpretar_json_valido()
    {
        var veredito = ParserVeredicto.Interpretar(
            """{"categoria": "lixo_provavel", "confianca": 0.85, "justificativa": "Cache reconstruível"}""");

        Assert.Equal(Classificacao.LixoProvavel, veredito.Categoria);
        Assert.Equal(0.85, veredito.Confianca);
        Assert.Equal("Cache reconstruível", veredito.Justificativa);
    }

    [Fact]
    public void Deve_aceitar_variante_feminina_ambigua()
    {
        // achado real da Fase 7: o Mistral às vezes concorda gramaticalmente com "categoria" (fem.) e responde "ambigua"
        var veredito = ParserVeredicto.Interpretar(
            """{"categoria": "ambigua", "confianca": 0.5, "justificativa": "Difícil dizer"}""");

        Assert.Equal(Classificacao.Ambiguo, veredito.Categoria);
        Assert.Equal("Difícil dizer", veredito.Justificativa);
    }

    [Fact]
    public void Deve_tolerar_texto_e_blocos_markdown_ao_redor_do_json()
    {
        var respostaComRuido = """
            Claro, aqui está minha análise:
            ```json
            {"categoria": "util", "confianca": 0.9, "justificativa": "Projeto ativo"}
            ```
            Espero ter ajudado!
            """;

        var veredito = ParserVeredicto.Interpretar(respostaComRuido);

        Assert.Equal(Classificacao.Util, veredito.Categoria);
        Assert.Equal(0.9, veredito.Confianca);
    }

    [Fact]
    public void Deve_cair_em_ambiguo_quando_json_e_malformado()
    {
        var veredito = ParserVeredicto.Interpretar("""{"categoria": "util", "confianca": 0.9,""");

        Assert.Equal(Classificacao.Ambiguo, veredito.Categoria);
        Assert.Equal(0.0, veredito.Confianca);
    }

    [Fact]
    public void Deve_cair_em_ambiguo_quando_nao_ha_json_na_resposta()
    {
        var veredito = ParserVeredicto.Interpretar("Desculpe, não posso ajudar com isso.");

        Assert.Equal(Classificacao.Ambiguo, veredito.Categoria);
    }

    [Fact]
    public void Deve_cair_em_ambiguo_quando_categoria_e_desconhecida()
    {
        var veredito = ParserVeredicto.Interpretar(
            """{"categoria": "talvez", "confianca": 0.5, "justificativa": "não tenho certeza"}""");

        Assert.Equal(Classificacao.Ambiguo, veredito.Categoria);
    }

    [Fact]
    public void Deve_cair_em_ambiguo_para_resposta_vazia()
    {
        var veredito = ParserVeredicto.Interpretar("");

        Assert.Equal(Classificacao.Ambiguo, veredito.Categoria);
    }

    [Fact]
    public void Deve_limitar_confianca_fora_do_intervalo_0_a_1()
    {
        var veredito = ParserVeredicto.Interpretar(
            """{"categoria": "util", "confianca": 5.0, "justificativa": "teste"}""");

        Assert.Equal(1.0, veredito.Confianca);
    }

    [Fact]
    public void Deve_preencher_justificativa_padrao_quando_ausente()
    {
        var veredito = ParserVeredicto.Interpretar("""{"categoria": "util", "confianca": 0.5}""");

        Assert.Equal("(sem justificativa)", veredito.Justificativa);
    }
}
