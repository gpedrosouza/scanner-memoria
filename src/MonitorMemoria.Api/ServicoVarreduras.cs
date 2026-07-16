using System.Collections.Concurrent;
using MonitorMemoria.Core.Scanner;
using MonitorMemoria.Dados;
using MonitorMemoria.Heuristica;
using MonitorMemoria.IA;
using MonitorMemoria.Orquestrador;
using MonitorMemoria.Orquestrador.Exclusao;

namespace MonitorMemoria.Api;

/// <summary>
/// Registro em memória de varreduras (o processo da API é single-user e de vida curta — não há
/// necessidade de persistir esse estado de acompanhamento em disco; o que importa persiste via
/// os repositórios do MonitorMemoria.Dados, como em qualquer outra execução do engine).
/// </summary>
public sealed class ServicoVarreduras
{
    private readonly ConcurrentDictionary<Guid, RegistroVarredura> _varreduras = new();
    private readonly ConexaoSqlite _conexao = new(ConexaoSqlite.CaminhoPadrao);
    private readonly string _caminhoConfigPadrao =
        Path.GetFullPath(Path.Combine(Environment.CurrentDirectory, "config", "heuristics.json"));

    public Guid Iniciar(string caminho, ModoExecucao modo, string? caminhoConfig)
    {
        var caminhoResolvido = Path.GetFullPath(caminho);
        var caminhoConfigResolvido = string.IsNullOrWhiteSpace(caminhoConfig)
            ? _caminhoConfigPadrao
            : Path.GetFullPath(caminhoConfig);

        if (!Directory.Exists(caminhoResolvido))
            throw new ArgumentException($"Caminho não encontrado: {caminhoResolvido}");
        if (!File.Exists(caminhoConfigResolvido))
            throw new ArgumentException($"Arquivo de heurísticas não encontrado: {caminhoConfigResolvido}");

        var heuristica = new PreFiltroHeuristico(LeitorHeuristicas.CarregarDeArquivo(caminhoConfigResolvido));
        var interlocutor = modo == ModoExecucao.Interativo ? new InterlocutorHttp() : null;

        var registro = new RegistroVarredura { Id = Guid.NewGuid(), Interlocutor = interlocutor };
        _varreduras[registro.Id] = registro;

        _ = ExecutarEmSegundoPlanoAsync(registro, caminhoResolvido, modo, heuristica, interlocutor);

        return registro.Id;
    }

    private async Task ExecutarEmSegundoPlanoAsync(
        RegistroVarredura registro, string caminho, ModoExecucao modo, PreFiltroHeuristico heuristica, InterlocutorHttp? interlocutor)
    {
        using var clienteOllama = new ClienteOllama();
        try
        {
            var motorIA = new MotorJulgamentoIA(clienteOllama, "mistral");
            var orquestrador = new MonitorMemoria.Orquestrador.Orquestrador(
                new VarredorDiretorios(),
                heuristica,
                new RepositorioPreferenciasUsuario(_conexao),
                new RepositorioPastasRevisadas(_conexao),
                new RepositorioExecucoes(_conexao),
                motorIA);

            registro.Relatorio = await orquestrador.ExecutarAsync(caminho, new OpcoesOrquestrador { Modo = modo }, interlocutor);
            registro.Estado = EstadoVarredura.Concluida;
        }
        catch (Exception ex)
        {
            registro.Erro = ex.Message;
            registro.Estado = EstadoVarredura.Erro;
        }
    }

    public RegistroVarredura? Consultar(Guid id) => _varreduras.GetValueOrDefault(id);

    public void Responder(Guid id, MonitorMemoria.Core.Models.Classificacao classificacao)
    {
        var registro = Consultar(id) ?? throw new KeyNotFoundException($"Varredura '{id}' não encontrada.");
        if (registro.Interlocutor is null)
            throw new InvalidOperationException("Esta varredura não está em modo interativo.");

        registro.Interlocutor.Responder(classificacao);
    }

    public async Task<IReadOnlyList<ResultadoExclusao>> ConfirmarExclusaoAsync(Guid id, IReadOnlySet<string> caminhosConfirmados)
    {
        var registro = Consultar(id) ?? throw new KeyNotFoundException($"Varredura '{id}' não encontrada.");
        if (registro.Relatorio is null)
            throw new InvalidOperationException("A varredura ainda não foi concluída.");

        var candidatos = GeradorCandidatosExclusao.Gerar(registro.Relatorio);
        var executor = new ExecutorExclusao(new RepositorioItensQuarentena(_conexao));
        return await executor.ExcluirAsync(candidatos, caminhosConfirmados);
    }
}
