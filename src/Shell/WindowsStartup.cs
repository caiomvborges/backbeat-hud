using System.IO;
using System.Security;
using Microsoft.Win32;

namespace BackBeatHud;

/// <summary>
/// Início junto com o Windows, só para o usuário atual. A escolha fica no registro, e não em
/// <see cref="Settings"/>, para a tela mostrar sempre o que o Windows vai fazer.
/// </summary>
public static class WindowsStartup
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

    // Onde o Windows anota o que foi desligado no Gerenciador de Tarefas.
    private const string ApprovedKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
    private const string ValueName = "BackBeatHUD";

    private static string Command => $"\"{Environment.ProcessPath}\" {App.TrayArgument}";

    /// <summary>Falso também se a entrada aponta para outra cópia do app ou foi desligada no Gerenciador de Tarefas.</summary>
    public static bool IsEnabled
    {
        get
        {
            try
            {
                using var run = Registry.CurrentUser.OpenSubKey(RunKey);
                if (!string.Equals(run?.GetValue(ValueName) as string, Command, StringComparison.OrdinalIgnoreCase)) return false;

                // Primeiro byte ímpar: desligado.
                using var approved = Registry.CurrentUser.OpenSubKey(ApprovedKey);
                return approved?.GetValue(ValueName) is not byte[] { Length: > 0 } state || state[0] % 2 == 0;
            }
            catch (Exception e) when (IsAccessError(e))
            {
                return false;
            }
        }
    }

    /// <summary>Retorna false se o Windows não permitiu a mudança.</summary>
    public static bool TrySet(bool enabled)
    {
        try
        {
            using var run = Registry.CurrentUser.CreateSubKey(RunKey);
            if (enabled) run.SetValue(ValueName, Command);
            else run.DeleteValue(ValueName, throwOnMissingValue: false);

            // Sem a anotação antiga, vale o que foi escolhido agora.
            using var approved = Registry.CurrentUser.OpenSubKey(ApprovedKey, writable: true);
            approved?.DeleteValue(ValueName, throwOnMissingValue: false);
            return true;
        }
        catch (Exception e) when (IsAccessError(e))
        {
            return false;
        }
    }

    private static bool IsAccessError(Exception e) => e is IOException or UnauthorizedAccessException or SecurityException;
}
