using System.Collections.Concurrent;
using MonitorMemoria.Core.Models;

namespace MonitorMemoria.Core.Scanner;

/// <summary>
/// Varre recursivamente uma raiz do sistema de arquivos coletando metadados por pasta
/// (seção 3.1 do VAULT.md). Pastas cujo tamanho total fique abaixo do threshold configurado
/// não entram na árvore de saída, exceto a raiz (sempre incluída, é o alvo explícito do usuário)
/// e pastas marcadas como acesso negado (tamanho desconhecido, precisam ser sinalizadas mesmo assim).
/// </summary>
public sealed class VarredorDiretorios
{
    public NodoPasta Varrer(string caminhoRaiz, OpcoesVarredura? opcoes = null)
    {
        opcoes ??= new OpcoesVarredura();
        var agregado = VarrerRecursivo(caminhoRaiz, opcoes);
        return ConstruirNodo(agregado, opcoes);
    }

    /// <summary>
    /// Estado interno completo de uma pasta durante a recursão — mantém as extensões
    /// não truncadas para que o agregado de um nível ainda reflita corretamente as
    /// extensões de descendentes que tenham sido podados da árvore de saída por threshold.
    /// </summary>
    private sealed class AgregadoPasta
    {
        public required string Caminho { get; init; }
        public long TamanhoTotalBytes { get; set; }
        public int QuantidadeArquivosTotal { get; set; }
        public Dictionary<string, (int Quantidade, long Bytes)> ExtensoesTotais { get; init; } = new();
        public DateTime? DataCriacao { get; set; }
        public DateTime? DataUltimaEscrita { get; set; }
        public DateTime? DataUltimoAcesso { get; set; }
        public List<string> Atributos { get; init; } = [];
        public bool AcessoNegado { get; set; }
        public List<AgregadoPasta> FilhosBrutos { get; init; } = [];
    }

    private AgregadoPasta VarrerRecursivo(string caminho, OpcoesVarredura opcoes)
    {
        var agregado = new AgregadoPasta { Caminho = caminho };

        try
        {
            var info = new DirectoryInfo(caminho);
            agregado.DataCriacao = info.CreationTimeUtc;
            agregado.DataUltimaEscrita = info.LastWriteTimeUtc;
            agregado.DataUltimoAcesso = info.LastAccessTimeUtc;

            var atributos = info.Attributes;
            if (atributos.HasFlag(FileAttributes.Hidden)) agregado.Atributos.Add("Oculto");
            if (atributos.HasFlag(FileAttributes.System)) agregado.Atributos.Add("Sistema");
            if (atributos.HasFlag(FileAttributes.ReadOnly)) agregado.Atributos.Add("SomenteLeitura");
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
        {
            agregado.AcessoNegado = true;
        }

        long tamanhoProprio = 0;
        int quantidadeProprio = 0;

        try
        {
            foreach (var caminhoArquivo in Directory.EnumerateFiles(caminho))
            {
                try
                {
                    var arquivoInfo = new FileInfo(caminhoArquivo);
                    tamanhoProprio += arquivoInfo.Length;
                    quantidadeProprio++;

                    var extensao = string.IsNullOrEmpty(arquivoInfo.Extension)
                        ? "(sem_extensao)"
                        : arquivoInfo.Extension.ToLowerInvariant();

                    if (agregado.ExtensoesTotais.TryGetValue(extensao, out var atual))
                        agregado.ExtensoesTotais[extensao] = (atual.Quantidade + 1, atual.Bytes + arquivoInfo.Length);
                    else
                        agregado.ExtensoesTotais[extensao] = (1, arquivoInfo.Length);
                }
                catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
                {
                    // arquivo individual inacessível (ex.: removido durante a varredura) — ignora e segue
                }
            }
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
        {
            agregado.AcessoNegado = true;
        }

        List<string> subDiretorios;
        try
        {
            subDiretorios = Directory.EnumerateDirectories(caminho).ToList();
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
        {
            agregado.AcessoNegado = true;
            subDiretorios = [];
        }

        var filhosBrutos = new ConcurrentBag<AgregadoPasta>();

        if (subDiretorios.Count > 1)
        {
            var opcoesParalelas = new ParallelOptions { MaxDegreeOfParallelism = opcoes.GrauParalelismo };
            Parallel.ForEach(subDiretorios, opcoesParalelas, sub =>
            {
                filhosBrutos.Add(VarrerRecursivo(sub, opcoes));
            });
        }
        else
        {
            foreach (var sub in subDiretorios)
                filhosBrutos.Add(VarrerRecursivo(sub, opcoes));
        }

        agregado.FilhosBrutos.AddRange(filhosBrutos);
        agregado.TamanhoTotalBytes = tamanhoProprio + agregado.FilhosBrutos.Sum(f => f.TamanhoTotalBytes);
        agregado.QuantidadeArquivosTotal = quantidadeProprio + agregado.FilhosBrutos.Sum(f => f.QuantidadeArquivosTotal);

        foreach (var filho in agregado.FilhosBrutos)
        foreach (var (extensao, contagem) in filho.ExtensoesTotais)
        {
            if (agregado.ExtensoesTotais.TryGetValue(extensao, out var atual))
                agregado.ExtensoesTotais[extensao] = (atual.Quantidade + contagem.Quantidade, atual.Bytes + contagem.Bytes);
            else
                agregado.ExtensoesTotais[extensao] = contagem;
        }

        return agregado;
    }

    private static NodoPasta ConstruirNodo(AgregadoPasta agregado, OpcoesVarredura opcoes)
    {
        var subpastasFiltradas = agregado.FilhosBrutos
            .Where(f => f.AcessoNegado || f.TamanhoTotalBytes >= opcoes.ThresholdBytes)
            .Select(f => ConstruirNodo(f, opcoes))
            .ToList();

        var extensoesPredominantes = agregado.ExtensoesTotais
            .OrderByDescending(par => par.Value.Bytes)
            .ThenByDescending(par => par.Value.Quantidade)
            .Take(opcoes.TopExtensoes)
            .Select(par => new ContagemExtensao
            {
                Extensao = par.Key,
                QuantidadeArquivos = par.Value.Quantidade,
                TamanhoBytes = par.Value.Bytes
            })
            .ToList();

        return new NodoPasta
        {
            Caminho = agregado.Caminho,
            TamanhoTotalBytes = agregado.TamanhoTotalBytes,
            QuantidadeArquivos = agregado.QuantidadeArquivosTotal,
            ExtensoesPredominantes = extensoesPredominantes,
            DataCriacao = agregado.DataCriacao,
            DataUltimaEscrita = agregado.DataUltimaEscrita,
            DataUltimoAcesso = agregado.DataUltimoAcesso,
            Atributos = agregado.Atributos,
            AcessoNegado = agregado.AcessoNegado,
            Subpastas = subpastasFiltradas
        };
    }
}
