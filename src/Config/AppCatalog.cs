using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;
using System.Windows.Media;
using Microsoft.Win32;
using static BackBeatHud.NativeMethods;

namespace BackBeatHud;

/// <summary>Um app do PC: nome para mostrar, executável para salvar e grupo em que aparece.</summary>
public sealed record AppEntry(string DisplayName, string FilePath, string Group)
{
    public string FileName { get; } = Path.GetFileName(FilePath);

    public ImageSource? Icon { get; init; }
}

/// <summary>Apps que o usuário pode querer marcar como jogo, ou como não jogo.</summary>
public static class AppCatalog
{
    private const int IconSize = 32;

    // O próprio app e janelas do Windows. O ApplicationFrameHost hospeda apps da loja e não identifica qual é.
    private static readonly string[] Ignored =
    [
        "BackBeatHUD.exe", "explorer.exe", "ApplicationFrameHost.exe", "TextInputHost.exe",
        "ShellExperienceHost.exe", "SearchHost.exe", "StartMenuExperienceHost.exe",
    ];

    /// <summary>Lê o registro e os atalhos do Menu Iniciar: chamar fora da thread da interface.</summary>
    public static List<AppEntry> FindAll()
    {
        // Cada app aparece uma vez, no primeiro grupo em que for encontrado.
        return FindOpen()
            .Concat(FindKnownGames())
            .Concat(FindInstalled())
            .Where(app => !Ignored.Contains(app.FileName, StringComparer.OrdinalIgnoreCase))
            .DistinctBy(app => app.FileName, StringComparer.OrdinalIgnoreCase)
            .Select(app => app with { Icon = AppArt.LoadIcon(app.FilePath, IconSize) })
            .ToList();
    }

    /// <summary>Caminho de cada executável encontrado no PC, pelo nome sem extensão.</summary>
    public static Dictionary<string, string> FindPaths(IEnumerable<string> fileNames)
    {
        var missing = fileNames.Select(GameDetector.ToName).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var paths = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        // Da busca mais rápida para a mais lenta, parando quando não falta nenhum.
        foreach (var find in (Func<IEnumerable<AppEntry>>[])[FindKnownGames, FindOpen, FindInstalled])
        {
            if (missing.Count == 0) break;
            foreach (var app in find())
            {
                var name = GameDetector.ToName(app.FileName);
                if (missing.Remove(name)) paths[name] = app.FilePath;
            }
        }

        return paths;
    }

    private static IEnumerable<AppEntry> FindOpen()
    {
        var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        EnumWindows((window, _) =>
        {
            if (IsAppWindow(window)
                && GetWindowThreadProcessId(window, out var processId) != 0
                && GetProcessPath(processId) is { } path)
            {
                paths.Add(path);
            }

            return true;
        }, IntPtr.Zero);

        return Sort(paths.Select(path => new AppEntry(GetDescription(path), path, "Abertos agora")));
    }

    /// <summary>Jogos que o Game Bar do Windows já reconheceu neste PC e que continuam instalados.</summary>
    private static IEnumerable<AppEntry> FindKnownGames()
    {
        var games = new List<AppEntry>();
        using var store = Registry.CurrentUser.OpenSubKey(@"System\GameConfigStore\Children");
        foreach (var id in store?.GetSubKeyNames() ?? [])
        {
            using var key = store!.OpenSubKey(id);
            if (key?.GetValue("MatchedExeFullPath") is string path && File.Exists(path))
            {
                games.Add(new AppEntry(GetDescription(path), path, "Jogos reconhecidos pelo Windows"));
            }
        }

        return Sort(games);
    }

    private static IEnumerable<AppEntry> FindInstalled()
    {
        var apps = new List<AppEntry>();
        var windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows) + Path.DirectorySeparatorChar;
        var options = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true };

        foreach (var folder in (Environment.SpecialFolder[])[Environment.SpecialFolder.CommonPrograms, Environment.SpecialFolder.Programs])
        {
            var root = Environment.GetFolderPath(folder);
            if (!Directory.Exists(root)) continue;

            foreach (var shortcut in Directory.EnumerateFiles(root, "*.lnk", options))
            {
                var name = Path.GetFileNameWithoutExtension(shortcut);
                if (GetShortcutTarget(shortcut) is { } path
                    && path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
                    && !path.StartsWith(windows, StringComparison.OrdinalIgnoreCase)
                    && !IsUninstaller(name) && !IsUninstaller(Path.GetFileName(path))
                    && File.Exists(path))
                {
                    apps.Add(new AppEntry(name, path, "Outros apps instalados"));
                }
            }
        }

        return Sort(apps);
    }

    private static IEnumerable<AppEntry> Sort(IEnumerable<AppEntry> apps) =>
        apps.OrderBy(app => app.DisplayName, StringComparer.CurrentCultureIgnoreCase);

    private static bool IsUninstaller(string name) =>
        name.Contains("unins", StringComparison.OrdinalIgnoreCase) || name.Contains("desinstal", StringComparison.OrdinalIgnoreCase);

    private static bool IsAppWindow(IntPtr window) =>
        IsWindowVisible(window)
        && GetWindowTextLength(window) > 0
        && (GetWindowLongPtr(window, GWL_EXSTYLE).ToInt64() & WS_EX_TOOLWINDOW) == 0
        && !IsCloaked(window);

    private static string? GetProcessPath(uint processId)
    {
        using var process = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, processId);
        return process.IsInvalid ? null : NativeMethods.GetProcessPath(process);
    }

    public static string GetDescription(string path)
    {
        try
        {
            if (FileVersionInfo.GetVersionInfo(path).FileDescription?.Trim() is { Length: > 0 } description) return AppArt.CleanName(description);
        }
        catch (IOException)
        {
            // Sem acesso ao arquivo: o nome do executável basta.
        }

        return AppArt.CleanName(Path.GetFileNameWithoutExtension(path));
    }

    /// <summary>
    /// Null para atalhos com argumentos: eles costumam abrir um launcher, como o do LoL, que aponta para o
    /// Riot Client. Salvar esse executável marcaria o launcher, e não o jogo.
    /// </summary>
    private static string? GetShortcutTarget(string shortcut)
    {
        object? link = null;
        try
        {
            link = Activator.CreateInstance(Type.GetTypeFromCLSID(ShellLinkClass)!)!;
            ((IPersistFile)link).Load(shortcut, 0);

            var text = new StringBuilder(1024);
            ((IShellLink)link).GetArguments(text, text.Capacity);
            if (text.Length > 0) return null;

            ((IShellLink)link).GetPath(text, text.Capacity, IntPtr.Zero, 0);
            return text.Length > 0 ? text.ToString() : null;
        }
        catch (Exception e) when (e is COMException or IOException or UnauthorizedAccessException)
        {
            return null;   // Atalho corrompido.
        }
        finally
        {
            if (link is not null) Marshal.ReleaseComObject(link);
        }
    }

    private static readonly Guid ShellLinkClass = new("00021401-0000-0000-C000-000000000046");

    // Só GetPath e GetArguments são usados. Os demais mantêm a ordem dos métodos da interface.
    [ComImport, Guid("000214F9-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellLink
    {
        void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder path, int size, IntPtr findData, uint flags);
        void GetIDList(out IntPtr list);
        void SetIDList(IntPtr list);
        void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder text, int size);
        void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string text);
        void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder path, int size);
        void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string path);
        void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder text, int size);
    }
}
