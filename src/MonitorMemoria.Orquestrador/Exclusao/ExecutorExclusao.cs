using MonitorMemoria.Dados;

namespace MonitorMemoria.Orquestrador.Exclusao;

/// <summary>
/// Move candidatos confirmados para uma pasta de quarentena (decisão da Fase 6, seção 9 do VAULT.md:
/// quarentena em vez de exclusão direta) e loga cada tentativa em <c>itens_quarentena</c>.
///
/// A confirmação explícita (item 2 da Fase 6) é estrutural, não um simples booleano: nada é movido a
/// menos que o caminho apareça em <paramref name="caminhosConfirmados"/> — não existe um "confirmar
/// tudo" implícito, o chamador precisa enumerar exatamente o que foi confirmado pelo usuário.
/// </summary>
public sealed class ExecutorExclusao
{
    private readonly RepositorioItensQuarentena _repositorioQuarentena;

    public ExecutorExclusao(RepositorioItensQuarentena repositorioQuarentena)
    {
        _repositorioQuarentena = repositorioQuarentena;
    }

    public async Task<IReadOnlyList<ResultadoExclusao>> ExcluirAsync(
        IReadOnlyList<CandidatoExclusao> candidatos,
        IReadOnlySet<string> caminhosConfirmados)
    {
        var resultados = new List<ResultadoExclusao>();

        foreach (var candidato in candidatos)
        {
            if (!caminhosConfirmados.Contains(candidato.Caminho))
                continue;

            var resultado = MoverParaQuarentena(candidato.Caminho);
            resultados.Add(resultado);

            await _repositorioQuarentena.RegistrarAsync(new ItemQuarentena
            {
                CaminhoOriginal = candidato.Caminho,
                CaminhoQuarentena = resultado.CaminhoQuarentena,
                TamanhoBytes = candidato.TamanhoBytes,
                Justificativa = candidato.Justificativa,
                DataMovimentacao = DateTime.UtcNow,
                Sucesso = resultado.Sucesso,
                Erro = resultado.Erro
            });
        }

        return resultados;
    }

    private static ResultadoExclusao MoverParaQuarentena(string caminhoOriginal)
    {
        try
        {
            var raizQuarentena = ObterOuCriarRaizQuarentena(caminhoOriginal);
            var nomeOriginal = Path.GetFileName(caminhoOriginal.TrimEnd(Path.DirectorySeparatorChar));
            var destino = Path.Combine(
                raizQuarentena,
                $"{DateTime.UtcNow:yyyyMMdd_HHmmssfff}_{Guid.NewGuid().ToString("N")[..8]}_{nomeOriginal}");

            Directory.Move(caminhoOriginal, destino);

            return new ResultadoExclusao { CaminhoOriginal = caminhoOriginal, Sucesso = true, CaminhoQuarentena = destino };
        }
        catch (Exception ex)
        {
            return new ResultadoExclusao { CaminhoOriginal = caminhoOriginal, Sucesso = false, Erro = ex.Message };
        }
    }

    /// <summary>
    /// A quarentena fica na raiz da MESMA unidade do item original — garante que <see cref="Directory.Move"/>
    /// seja uma renomeação atômica de metadados (rápida mesmo para pastas enormes), não uma cópia+exclusão
    /// entre volumes diferentes.
    /// </summary>
    private static string ObterOuCriarRaizQuarentena(string caminhoOriginal)
    {
        var raizUnidade = Path.GetPathRoot(caminhoOriginal);
        if (string.IsNullOrEmpty(raizUnidade))
            throw new InvalidOperationException($"Não foi possível determinar a unidade de '{caminhoOriginal}'");

        var raizQuarentena = Path.Combine(raizUnidade, "$MonitorMemoria.Quarentena");
        Directory.CreateDirectory(raizQuarentena);

        var info = new DirectoryInfo(raizQuarentena);
        if (!info.Attributes.HasFlag(FileAttributes.Hidden))
            info.Attributes |= FileAttributes.Hidden;

        return raizQuarentena;
    }
}
