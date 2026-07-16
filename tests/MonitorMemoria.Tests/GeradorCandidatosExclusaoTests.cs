using MonitorMemoria.Core.Models;
using MonitorMemoria.Dados;
using MonitorMemoria.Orquestrador;
using MonitorMemoria.Orquestrador.Exclusao;

namespace MonitorMemoria.Tests;

public sealed class GeradorCandidatosExclusaoTests
{
    private static ItemRelatorio CriarItem(string caminho, Classificacao? classificacao, long tamanhoBytes) => new()
    {
        Caminho = caminho,
        Classificacao = classificacao,
        TamanhoBytes = tamanhoBytes,
        Justificativa = "motivo de teste",
        Origem = classificacao is null ? null : OrigemDecisao.Heuristica
    };

    [Fact]
    public void Deve_incluir_so_itens_lixo_provavel()
    {
        var relatorio = new RelatorioFinal
        {
            Itens =
            [
                CriarItem(@"C:\Util", Classificacao.Util, 10 * 1024 * 1024),
                CriarItem(@"C:\Lixo", Classificacao.LixoProvavel, 20 * 1024 * 1024),
                CriarItem(@"C:\Ambiguo", Classificacao.Ambiguo, 30 * 1024 * 1024)
            ],
            TotalPastasAnalisadas = 3,
            EspacoRecuperavelMb = 20
        };

        var candidatos = GeradorCandidatosExclusao.Gerar(relatorio);

        var candidato = Assert.Single(candidatos);
        Assert.Equal(@"C:\Lixo", candidato.Caminho);
    }

    [Fact]
    public void Deve_ordenar_por_espaco_ocupado_decrescente()
    {
        var relatorio = new RelatorioFinal
        {
            Itens =
            [
                CriarItem(@"C:\Pequeno", Classificacao.LixoProvavel, 5 * 1024 * 1024),
                CriarItem(@"C:\Grande", Classificacao.LixoProvavel, 500 * 1024 * 1024),
                CriarItem(@"C:\Medio", Classificacao.LixoProvavel, 50 * 1024 * 1024)
            ],
            TotalPastasAnalisadas = 3,
            EspacoRecuperavelMb = 555
        };

        var candidatos = GeradorCandidatosExclusao.Gerar(relatorio);

        Assert.Equal([@"C:\Grande", @"C:\Medio", @"C:\Pequeno"], candidatos.Select(c => c.Caminho));
    }

    [Fact]
    public void Deve_ignorar_pastas_com_acesso_negado()
    {
        var relatorio = new RelatorioFinal
        {
            Itens = [new ItemRelatorio { Caminho = @"C:\SemAcesso", TamanhoBytes = 999, AcessoNegado = true }],
            TotalPastasAnalisadas = 0,
            EspacoRecuperavelMb = 0
        };

        var candidatos = GeradorCandidatosExclusao.Gerar(relatorio);

        Assert.Empty(candidatos);
    }
}
