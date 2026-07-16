using System.Diagnostics;
using MonitorMemoria.Core.Scanner;
using Xunit.Abstractions;

namespace MonitorMemoria.Tests;

public sealed class VarredorDiretoriosTests : IDisposable
{
    private readonly string _raiz;
    private readonly ITestOutputHelper _output;

    public VarredorDiretoriosTests(ITestOutputHelper output)
    {
        _output = output;
        _raiz = Path.Combine(Path.GetTempPath(), "MonitorMemoria_Testes_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_raiz);
    }

    public void Dispose()
    {
        try
        {
            // remove eventuais ACLs restritivas antes de apagar, senão a limpeza falha
            if (Directory.Exists(Path.Combine(_raiz, "SemAcesso")))
                AcessoNegadoHelper.LiberarAcesso(Path.Combine(_raiz, "SemAcesso"));

            Directory.Delete(_raiz, recursive: true);
        }
        catch
        {
            // ambiente de teste é descartável; falha na limpeza não deve derrubar a suíte
        }
    }

    private static void CriarArquivo(string caminho, int tamanhoBytes)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(caminho)!);
        File.WriteAllBytes(caminho, new byte[tamanhoBytes]);
    }

    [Fact]
    public void Deve_aplicar_threshold_de_5MB_podando_subpastas_pequenas()
    {
        // "Grande" fica acima do threshold, "Pequena" fica abaixo
        CriarArquivo(Path.Combine(_raiz, "Grande", "arquivo.bin"), 6 * 1024 * 1024);
        CriarArquivo(Path.Combine(_raiz, "Pequena", "arquivo.bin"), 1024);

        var resultado = new VarredorDiretorios().Varrer(_raiz);

        Assert.Contains(resultado.Subpastas, n => n.Caminho.EndsWith("Grande"));
        Assert.DoesNotContain(resultado.Subpastas, n => n.Caminho.EndsWith("Pequena"));
    }

    [Fact]
    public void Deve_agregar_tamanho_e_contagem_de_arquivos_recursivamente()
    {
        CriarArquivo(Path.Combine(_raiz, "Projeto", "a.txt"), 3 * 1024 * 1024);
        CriarArquivo(Path.Combine(_raiz, "Projeto", "sub", "b.txt"), 4 * 1024 * 1024);

        var resultado = new VarredorDiretorios().Varrer(_raiz);
        var projeto = resultado.Subpastas.Single(n => n.Caminho.EndsWith("Projeto"));

        Assert.Equal(7 * 1024 * 1024, projeto.TamanhoTotalBytes);
        Assert.Equal(2, projeto.QuantidadeArquivos);
    }

    [Fact]
    public void Deve_agregar_extensoes_predominantes_incluindo_de_subpastas_podadas()
    {
        // "sub" fica abaixo do threshold sozinha e não deve aparecer na árvore,
        // mas suas extensões devem contar no agregado do pai
        CriarArquivo(Path.Combine(_raiz, "Codigo", "a.cs"), 6 * 1024 * 1024);
        CriarArquivo(Path.Combine(_raiz, "Codigo", "sub", "b.cs"), 1024);

        var resultado = new VarredorDiretorios().Varrer(_raiz);
        var codigo = resultado.Subpastas.Single(n => n.Caminho.EndsWith("Codigo"));

        Assert.DoesNotContain(codigo.Subpastas, n => n.Caminho.EndsWith("sub"));
        var extensaoCs = codigo.ExtensoesPredominantes.Single(e => e.Extensao == ".cs");
        Assert.Equal(2, extensaoCs.QuantidadeArquivos);
        Assert.Equal(6 * 1024 * 1024 + 1024, extensaoCs.TamanhoBytes);
    }

    [Fact]
    public void Deve_marcar_atributo_oculto()
    {
        var caminhoPasta = Path.Combine(_raiz, "PastaOculta");
        CriarArquivo(Path.Combine(caminhoPasta, "arquivo.bin"), 6 * 1024 * 1024);
        new DirectoryInfo(caminhoPasta).Attributes |= FileAttributes.Hidden;

        var resultado = new VarredorDiretorios().Varrer(_raiz);
        var pastaOculta = resultado.Subpastas.Single(n => n.Caminho.EndsWith("PastaOculta"));

        Assert.Contains("Oculto", pastaOculta.Atributos);
    }

    [Fact]
    public void Deve_marcar_acesso_negado_em_vez_de_derrubar_a_varredura()
    {
        var caminhoSemAcesso = Path.Combine(_raiz, "SemAcesso");
        CriarArquivo(Path.Combine(caminhoSemAcesso, "arquivo.bin"), 6 * 1024 * 1024);
        // outra pasta normal ao lado, pra garantir que a varredura continua após o erro
        CriarArquivo(Path.Combine(_raiz, "Normal", "arquivo.bin"), 6 * 1024 * 1024);

        if (!AcessoNegadoHelper.TentarNegarAcesso(caminhoSemAcesso))
        {
            _output.WriteLine("Ambiente não permitiu manipular ACLs (ex.: usuário sem privilégio) — teste inconclusivo, pulando asserts de ACL.");
            return;
        }

        try
        {
            var resultado = new VarredorDiretorios().Varrer(_raiz);

            var semAcesso = resultado.Subpastas.Single(n => n.Caminho.EndsWith("SemAcesso"));
            Assert.True(semAcesso.AcessoNegado);

            // a pasta "Normal" precisa ter sido varrida normalmente — o erro não pode derrubar a execução inteira
            var normal = resultado.Subpastas.Single(n => n.Caminho.EndsWith("Normal"));
            Assert.False(normal.AcessoNegado);
            Assert.Equal(6 * 1024 * 1024, normal.TamanhoTotalBytes);
        }
        finally
        {
            AcessoNegadoHelper.LiberarAcesso(caminhoSemAcesso);
        }
    }

    [Fact]
    public void Deve_gerar_json_valido_da_arvore()
    {
        CriarArquivo(Path.Combine(_raiz, "Dados", "arquivo.bin"), 6 * 1024 * 1024);

        var resultado = new VarredorDiretorios().Varrer(_raiz);
        var json = SerializadorArvore.ParaJson(resultado);

        Assert.Contains("\"tamanhoTotalBytes\"", json);
        Assert.Contains("\"subpastas\"", json);
    }

    [Fact]
    public void Deve_varrer_diretorio_real_de_teste_e_reportar_tempo_de_execucao()
    {
        // árvore mais larga e mais profunda para exercitar paralelismo e medir tempo
        const int quantidadePastas = 40;
        for (var i = 0; i < quantidadePastas; i++)
        {
            CriarArquivo(Path.Combine(_raiz, $"Pasta{i}", "nivel1", "nivel2", $"arquivo{i}.dat"), 6 * 1024 * 1024);
        }

        var cronometro = Stopwatch.StartNew();
        var resultado = new VarredorDiretorios().Varrer(_raiz, new OpcoesVarredura { GrauParalelismo = Environment.ProcessorCount });
        cronometro.Stop();

        _output.WriteLine($"Varredura de {quantidadePastas} pastas (com subpastas aninhadas) levou {cronometro.ElapsedMilliseconds}ms");

        Assert.Equal(quantidadePastas, resultado.Subpastas.Count);
        Assert.Equal((long)quantidadePastas * 6 * 1024 * 1024, resultado.TamanhoTotalBytes);
    }
}
