using System.Diagnostics;
using MonitorMemoria.Cli;
using MonitorMemoria.Core;
using MonitorMemoria.Core.Scanner;
using MonitorMemoria.Dados;
using MonitorMemoria.Heuristica;
using MonitorMemoria.IA;
using MonitorMemoria.Orquestrador;
using MonitorMemoria.Orquestrador.Exclusao;

ArgumentosCli argumentos;
try
{
    argumentos = AnalisadorArgumentos.Analisar(args);
}
catch (ArgumentException ex)
{
    Console.Error.WriteLine(ex.Message);
    return 1;
}

if (!Directory.Exists(argumentos.Caminho))
{
    Console.Error.WriteLine($"Caminho não encontrado: {argumentos.Caminho}");
    return 1;
}

if (!File.Exists(argumentos.CaminhoConfig))
{
    Console.Error.WriteLine($"Arquivo de heurísticas não encontrado: {argumentos.CaminhoConfig}");
    return 1;
}

Console.WriteLine($"Varrendo: {argumentos.Caminho}");
Console.WriteLine($"Modo: {(argumentos.Modo == ModoExecucao.Interativo ? "interativo" : "relatório")}");
Console.WriteLine($"Config: {argumentos.CaminhoConfig}");
Console.WriteLine();

var heuristica = new PreFiltroHeuristico(LeitorHeuristicas.CarregarDeArquivo(argumentos.CaminhoConfig));
var conexao = new ConexaoSqlite(ConexaoSqlite.CaminhoPadrao);

using var clienteOllama = new ClienteOllama();
var motorIA = new MotorJulgamentoIA(clienteOllama, "mistral");

var orquestrador = new Orquestrador(
    new VarredorDiretorios(),
    heuristica,
    new RepositorioPreferenciasUsuario(conexao),
    new RepositorioPastasRevisadas(conexao),
    new RepositorioExecucoes(conexao),
    motorIA);

IInterlocutorUsuario? interlocutor = argumentos.Modo == ModoExecucao.Interativo ? new InterlocutorConsole() : null;

var cronometro = Stopwatch.StartNew();
var relatorio = await orquestrador.ExecutarAsync(argumentos.Caminho, new OpcoesOrquestrador { Modo = argumentos.Modo }, interlocutor);
cronometro.Stop();

Console.WriteLine();
ImpressorRelatorio.Exibir(relatorio, cronometro.Elapsed);

var candidatos = GeradorCandidatosExclusao.Gerar(relatorio);
if (candidatos.Count > 0)
{
    Console.WriteLine();
    Console.WriteLine($"{candidatos.Count} candidato(s) a exclusão (lixo provável), {FormatadorTamanho.Formatar(candidatos.Sum(c => c.TamanhoBytes))} no total:");
    for (var i = 0; i < candidatos.Count; i++)
        Console.WriteLine($"  [{i + 1}] {FormatadorTamanho.Formatar(candidatos[i].TamanhoBytes),10}  {candidatos[i].Caminho}  ({candidatos[i].Justificativa})");

    Console.WriteLine();
    Console.Write("Digite os números a mover para a quarentena (ex: 1,3), ou ENTER para pular: ");
    var entrada = Console.ReadLine();

    if (!string.IsNullOrWhiteSpace(entrada))
    {
        var caminhosConfirmados = entrada
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(parte => int.TryParse(parte, out var numero) ? numero : (int?)null)
            .Where(numero => numero is >= 1 && numero <= candidatos.Count)
            .Select(numero => candidatos[numero!.Value - 1].Caminho)
            .ToHashSet();

        if (caminhosConfirmados.Count > 0)
        {
            Console.WriteLine();
            Console.WriteLine($"Movendo {caminhosConfirmados.Count} pasta(s) para a quarentena...");

            var executor = new ExecutorExclusao(new RepositorioItensQuarentena(conexao));
            var resultados = await executor.ExcluirAsync(candidatos, caminhosConfirmados);

            foreach (var resultado in resultados)
            {
                Console.WriteLine(resultado.Sucesso
                    ? $"  [OK] {resultado.CaminhoOriginal} -> {resultado.CaminhoQuarentena}"
                    : $"  [FALHOU] {resultado.CaminhoOriginal}: {resultado.Erro}");
            }
        }
    }
}

return 0;
