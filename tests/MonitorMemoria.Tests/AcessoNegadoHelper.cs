using System.Security.AccessControl;

namespace MonitorMemoria.Tests;

/// <summary>Nega/libera ACL real do Windows numa pasta de teste, para simular acesso negado (extraído da Fase 1, reusado na Fase 5).</summary>
internal static class AcessoNegadoHelper
{
    public static bool TentarNegarAcesso(string caminho)
    {
        try
        {
            var info = new DirectoryInfo(caminho);
            var seguranca = info.GetAccessControl();
            var usuarioAtual = System.Security.Principal.WindowsIdentity.GetCurrent().User!;
            seguranca.AddAccessRule(new FileSystemAccessRule(
                usuarioAtual,
                FileSystemRights.ListDirectory | FileSystemRights.Read,
                AccessControlType.Deny));
            info.SetAccessControl(seguranca);
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    public static void LiberarAcesso(string caminho)
    {
        try
        {
            var info = new DirectoryInfo(caminho);
            var seguranca = info.GetAccessControl();
            var usuarioAtual = System.Security.Principal.WindowsIdentity.GetCurrent().User!;
            seguranca.RemoveAccessRuleAll(new FileSystemAccessRule(
                usuarioAtual,
                FileSystemRights.ListDirectory | FileSystemRights.Read,
                AccessControlType.Deny));
            info.SetAccessControl(seguranca);
        }
        catch
        {
            // melhor esforço — se falhar, o Dispose() do teste já ignora falha de limpeza
        }
    }
}
