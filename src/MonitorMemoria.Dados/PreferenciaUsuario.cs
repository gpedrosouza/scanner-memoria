using MonitorMemoria.Core.Models;
using MonitorMemoria.Core.Regras;

namespace MonitorMemoria.Dados;

/// <summary>
/// Linha de <c>preferencias_usuario</c> — uma classificação que o usuário forçou manualmente
/// (respostas do modo interativo, seção 3.4) e que passa a ter prioridade sobre a heurística
/// para qualquer pasta futura que combine com <see cref="Padrao"/>/<see cref="Tipo"/>.
/// </summary>
public sealed class PreferenciaUsuario
{
    public int Id { get; init; }
    public required string Padrao { get; init; }
    public required TipoRegra Tipo { get; init; }
    public required Classificacao ClassificacaoForcada { get; init; }
    public DateTime AtualizadoEm { get; init; }
}
