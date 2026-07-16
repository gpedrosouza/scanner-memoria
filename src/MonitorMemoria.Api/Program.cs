using System.Text.Json;
using System.Text.Json.Serialization;
using MonitorMemoria.Api;
using MonitorMemoria.Api.Contratos;
using MonitorMemoria.Core.Models;
using MonitorMemoria.Orquestrador;
using MonitorMemoria.Orquestrador.Exclusao;

var builder = WebApplication.CreateBuilder(args);

// Enums sem conversor próprio (ex.: EstadoVarredura) caem aqui — snake_case pra combinar com o resto
// dos contratos do projeto (classificacao, tipo_regra, origem_decisao já usam esse estilo).
builder.Services.ConfigureHttpJsonOptions(opcoes =>
{
    opcoes.SerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower));
});

builder.Services.AddCors(opcoes => opcoes.AddDefaultPolicy(politica =>
    politica.AllowAnyOrigin().AllowAnyMethod().AllowAnyHeader()));

builder.Services.AddSingleton<ServicoVarreduras>();

// API local apenas — nunca expor além de loopback (a ação de exclusão move pastas de verdade).
builder.WebHost.UseUrls("http://127.0.0.1:5179");

var app = builder.Build();
app.UseCors();

app.MapPost("/varreduras", (IniciarVarreduraRequisicao requisicao, ServicoVarreduras servico) =>
{
    if (!ModoExecucaoTexto.TentarInterpretar(requisicao.Modo, out var modo))
        return Results.BadRequest(new { erro = $"Modo desconhecido: '{requisicao.Modo}'. Use 'relatorio' ou 'interativo'." });

    try
    {
        var id = servico.Iniciar(requisicao.Caminho, modo, requisicao.ConfigHeuristicas);
        return Results.Created($"/varreduras/{id}", new { id });
    }
    catch (ArgumentException ex)
    {
        return Results.BadRequest(new { erro = ex.Message });
    }
});

app.MapGet("/varreduras/{id:guid}", (Guid id, ServicoVarreduras servico) =>
{
    var registro = servico.Consultar(id);
    if (registro is null) return Results.NotFound();

    var resposta = new StatusVarreduraResposta
    {
        Id = registro.Id,
        Estado = registro.EstadoEfetivo,
        PerguntaPendente = registro.Interlocutor?.PastaPendente is { } pasta
            ? new PerguntaPendenteResposta
            {
                Caminho = pasta.Caminho,
                TamanhoBytes = pasta.TamanhoTotalBytes,
                Justificativa = registro.Interlocutor.JustificativaPendente ?? ""
            }
            : null,
        Relatorio = registro.Relatorio,
        Erro = registro.Erro
    };

    return Results.Ok(resposta);
});

app.MapGet("/varreduras/{id:guid}/candidatos", (Guid id, ServicoVarreduras servico) =>
{
    var registro = servico.Consultar(id);
    if (registro is null) return Results.NotFound();
    if (registro.Relatorio is null) return Results.Conflict(new { erro = "A varredura ainda não foi concluída." });

    return Results.Ok(GeradorCandidatosExclusao.Gerar(registro.Relatorio));
});

app.MapPost("/varreduras/{id:guid}/respostas", (Guid id, ResponderPerguntaRequisicao requisicao, ServicoVarreduras servico) =>
{
    Classificacao classificacao;
    try
    {
        classificacao = ClassificacaoTexto.DeTexto(requisicao.Classificacao);
    }
    catch (ArgumentOutOfRangeException)
    {
        return Results.BadRequest(new { erro = $"Classificação desconhecida: '{requisicao.Classificacao}'." });
    }

    try
    {
        servico.Responder(id, classificacao);
        return Results.NoContent();
    }
    catch (KeyNotFoundException)
    {
        return Results.NotFound();
    }
    catch (InvalidOperationException ex)
    {
        return Results.Conflict(new { erro = ex.Message });
    }
});

app.MapPost("/varreduras/{id:guid}/exclusoes", async (Guid id, ConfirmarExclusaoRequisicao requisicao, ServicoVarreduras servico) =>
{
    try
    {
        var resultados = await servico.ConfirmarExclusaoAsync(id, requisicao.Caminhos.ToHashSet());
        return Results.Ok(new { resultados });
    }
    catch (KeyNotFoundException)
    {
        return Results.NotFound();
    }
    catch (InvalidOperationException ex)
    {
        return Results.Conflict(new { erro = ex.Message });
    }
});

app.Run();
