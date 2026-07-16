using MonitorMemoria.Core.Models;
using MonitorMemoria.Core.Regras;
using MonitorMemoria.Core.Scanner;
using MonitorMemoria.Dados;
using MonitorMemoria.Heuristica;
using MonitorMemoria.IA;

namespace MonitorMemoria.Orquestrador;

/// <summary>
/// Pipeline completa (seção 3.4 do VAULT.md): scanner → preferências salvas → pré-filtro heurístico → IA → decisão.
///
/// A ordem preferências-antes-de-heurística é intencional: a Fase 4 do vault instrui explicitamente
/// "leitura e aplicação de preferencias_usuario ANTES do pré-filtro heurístico (preferências do usuário
/// têm prioridade)" — o texto solto da seção 3.4 lista "heurística → preferências", mas essa instrução
/// explícita da Fase 4 é a que vale.
///
/// Uma pasta resolvida por preferência ou heurística NÃO tem suas subpastas recursivamente reclassificadas
/// — a regra que bateu é entendida como caracterizando a subárvore inteira (ex.: tudo dentro de um
/// node_modules já resolvido como lixo_provável também é lixo, não precisa perguntar de novo pasta por
/// pasta). Isso resolve o achado da sessão 5: subpastas de node_modules (@prisma, @next/...) que antes
/// gerariam uma chamada de IA cada uma agora herdam o veredito do pai. Já um veredito vindo da IA NÃO
/// implica homogeneidade da subárvore (o julgamento é sobre os metadados agregados daquela pasta
/// especificamente) — por isso a recursão continua normalmente depois de um veredito de IA, exceto
/// quando o usuário resolve uma ambiguidade manualmente no modo interativo (decisão deliberada, mesma
/// lógica de "cobre a subárvore inteira" da preferência/heurística).
/// </summary>
public sealed class Orquestrador
{
    private readonly VarredorDiretorios _scanner;
    private readonly PreFiltroHeuristico _preFiltroHeuristico;
    private readonly RepositorioPreferenciasUsuario _repositorioPreferencias;
    private readonly RepositorioPastasRevisadas _repositorioPastas;
    private readonly RepositorioExecucoes _repositorioExecucoes;
    private readonly MotorJulgamentoIA _motorIA;

    public Orquestrador(
        VarredorDiretorios scanner,
        PreFiltroHeuristico preFiltroHeuristico,
        RepositorioPreferenciasUsuario repositorioPreferencias,
        RepositorioPastasRevisadas repositorioPastas,
        RepositorioExecucoes repositorioExecucoes,
        MotorJulgamentoIA motorIA)
    {
        _scanner = scanner;
        _preFiltroHeuristico = preFiltroHeuristico;
        _repositorioPreferencias = repositorioPreferencias;
        _repositorioPastas = repositorioPastas;
        _repositorioExecucoes = repositorioExecucoes;
        _motorIA = motorIA;
    }

    public async Task<RelatorioFinal> ExecutarAsync(
        string caminhoRaiz,
        OpcoesOrquestrador opcoes,
        IInterlocutorUsuario? interlocutor = null,
        CancellationToken cancellationToken = default)
    {
        if (opcoes.Modo == ModoExecucao.Interativo && interlocutor is null)
            throw new ArgumentException("Modo interativo exige um IInterlocutorUsuario.", nameof(interlocutor));

        var aplicadorPreferencias = new AplicadorPreferencias(await _repositorioPreferencias.ListarTodasAsync());
        var raiz = _scanner.Varrer(caminhoRaiz);

        var itens = new List<ItemRelatorio>();
        var pastasParaGravar = new List<PastaRevisada>();

        async Task ProcessarNodo(NodoPasta nodo)
        {
            if (nodo.AcessoNegado)
            {
                itens.Add(new ItemRelatorio { Caminho = nodo.Caminho, TamanhoBytes = nodo.TamanhoTotalBytes, AcessoNegado = true });
                return;
            }

            Classificacao classificacao;
            OrigemDecisao origem;
            string justificativa;
            bool resolvidoPorRegra;

            var resultadoPreferencia = aplicadorPreferencias.Classificar(nodo.Caminho);
            var resultadoHeuristica = resultadoPreferencia is null ? _preFiltroHeuristico.Classificar(nodo.Caminho) : null;

            if (resultadoPreferencia is not null)
            {
                classificacao = resultadoPreferencia.ClassificacaoForcada;
                origem = OrigemDecisao.Preferencia;
                justificativa = $"Preferência salva do usuário: {resultadoPreferencia.PadraoCorrespondente}";
                resolvidoPorRegra = true;
            }
            else if (resultadoHeuristica is not null)
            {
                classificacao = resultadoHeuristica.Classificacao;
                origem = OrigemDecisao.Heuristica;
                justificativa = resultadoHeuristica.Motivo;
                resolvidoPorRegra = true;
            }
            else
            {
                var veredito = await _motorIA.JulgarAsync(FichaPasta.DeNodoPasta(nodo), cancellationToken);
                classificacao = veredito.Categoria;
                origem = OrigemDecisao.Ia;
                justificativa = veredito.Justificativa;
                resolvidoPorRegra = false;
            }

            var naoRecorrer = resolvidoPorRegra;

            if (classificacao == Classificacao.Ambiguo && opcoes.Modo == ModoExecucao.Interativo)
            {
                var decisaoUsuario = await interlocutor!.PerguntarAsync(nodo, justificativa, cancellationToken);

                classificacao = decisaoUsuario;
                origem = OrigemDecisao.Usuario;
                justificativa = "Decisão manual do usuário (modo interativo)";
                naoRecorrer = true;

                var novaPreferencia = new PreferenciaUsuario
                {
                    Padrao = nodo.Caminho,
                    Tipo = TipoRegra.Caminho,
                    ClassificacaoForcada = decisaoUsuario,
                    AtualizadoEm = DateTime.UtcNow
                };
                await _repositorioPreferencias.SalvarAsync(novaPreferencia);
                aplicadorPreferencias.Adicionar(novaPreferencia);
            }

            itens.Add(new ItemRelatorio
            {
                Caminho = nodo.Caminho,
                TamanhoBytes = nodo.TamanhoTotalBytes,
                Classificacao = classificacao,
                Justificativa = justificativa,
                Origem = origem
            });

            pastasParaGravar.Add(new PastaRevisada
            {
                Caminho = nodo.Caminho,
                ClassificacaoFinal = classificacao,
                DataRevisao = DateTime.UtcNow,
                OrigemDecisao = origem
            });

            if (!naoRecorrer)
                foreach (var filho in nodo.Subpastas)
                    await ProcessarNodo(filho);
        }

        await ProcessarNodo(raiz);

        var espacoRecuperavelMb = itens
            .Where(i => i.Classificacao == Classificacao.LixoProvavel)
            .Sum(i => i.TamanhoBytes) / 1024.0 / 1024.0;

        var relatorio = new RelatorioFinal
        {
            Itens = itens.OrderByDescending(i => i.TamanhoBytes).ToList(),
            TotalPastasAnalisadas = itens.Count(i => !i.AcessoNegado),
            EspacoRecuperavelMb = espacoRecuperavelMb
        };

        await _repositorioPastas.RegistrarLoteAsync(pastasParaGravar);
        await _repositorioExecucoes.RegistrarAsync(new Execucao
        {
            Data = DateTime.UtcNow,
            TotalPastasAnalisadas = relatorio.TotalPastasAnalisadas,
            EspacoRecuperavelMb = relatorio.EspacoRecuperavelMb
        });

        return relatorio;
    }
}
