using System.Diagnostics;
using System.IO;
using Microsoft.Win32.SafeHandles;
using static BackBeatHud.NativeMethods;

namespace BackBeatHud;

/// <summary>Um jogo em execução, desde a detecção até o processo terminar.</summary>
public sealed class GameSession(uint processId, string name, SafeProcessHandle process) : IDisposable
{
    private readonly long _detectedAt = Stopwatch.GetTimestamp();

    public uint ProcessId { get; } = processId;

    public string Name { get; } = name;

    public DateTime StartedAt { get; } = DateTime.Now;

    public FrameStats Frames { get; } = new();

    public TimeSpan Playtime => Stopwatch.GetElapsedTime(_detectedAt);

    // O handle aberto também impede o Windows de reutilizar o PID enquanto a sessão existe.
    public bool HasExited => WaitForSingleObject(process, 0) == WAIT_OBJECT_0;

    public void Dispose() => process.Dispose();
}

/// <summary>
/// Descobre o jogo olhando apenas a janela em primeiro plano. Não injeta código nem instala hooks.
/// </summary>
public sealed class GameDetector(Settings settings)
{
    private static readonly string[] DefaultExcludedApps =
    [
        // Windows
        "explorer", "ApplicationFrameHost", "ShellExperienceHost", "StartMenuExperienceHost", "SearchHost",
        "ShellHost", "LockApp", "LogonUI", "ScreenClippingHost", "SnippingTool", "Photos", "WindowsTerminal", "mstsc",
        // Navegadores
        "chrome", "msedge", "firefox", "brave", "opera", "vivaldi", "arc", "zen",
        // Office, leitura e reunião
        "winword", "excel", "powerpnt", "outlook", "olk", "onenote", "msaccess", "Acrobat", "AcroRd32",
        "ms-teams", "Zoom", "Discord", "slack", "WhatsApp",
        // Players e captura
        "vlc", "mpc-hc64", "mpc-be64", "mpv", "PotPlayerMini64", "wmplayer", "Microsoft.Media.Player", "Spotify", "obs64",
        // Launchers
        "steam", "steamwebhelper", "EpicGamesLauncher", "GalaxyClient", "EADesktop", "UbisoftConnect", "upc",
        "Battle.net", "RiotClientServices", "RiotClientUx", "Riot Client", "RockstarLauncher", "XboxPcApp",
        "PlayniteUI", "Playnite.DesktopApp", "Playnite.FullscreenApp", "RazerCortex",
        // Desenvolvimento
        "Code", "devenv", "claude",
    ];

    private HashSet<string> _included = ToNames(settings.IncludedApps);
    private HashSet<string> _excluded = ToNames([.. DefaultExcludedApps, .. settings.ExcludedApps]);

    // Cada jogo aberto guarda o próprio Playtime, mesmo que outro assuma o primeiro plano.
    private readonly List<GameSession> _sessions = [];

    /// <summary>Retorna o jogo em primeiro plano e a janela dele, ou null se não houver.</summary>
    public GameSession? Poll(out IntPtr window)
    {
        foreach (var ended in RemoveSessions(session => session.HasExited)) GameEnded?.Invoke(ended);

        window = GetForegroundWindow();
        if (window == IntPtr.Zero) return null;

        GetWindowThreadProcessId(window, out var processId);
        if (processId == 0 || processId == Environment.ProcessId) return null;

        foreach (var session in _sessions)
        {
            if (session.ProcessId == processId) return session;
        }

        var coversMonitor = CoversMonitor(window);
        if (!coversMonitor && _included.Count == 0) return null;

        var process = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION | SYNCHRONIZE, false, processId);
        var name = process.IsInvalid ? null : Path.GetFileNameWithoutExtension(GetProcessPath(process));
        if (name is null || !(_included.Contains(name) || (coversMonitor && !_excluded.Contains(name))))
        {
            process.Dispose();
            return null;
        }

        var game = new GameSession(processId, name, process);
        _sessions.Add(game);
        return game;
    }

    /// <summary>O processo do jogo terminou.</summary>
    public event Action<GameSession>? GameEnded;

    public IReadOnlyList<GameSession> Games => _sessions;

    public bool HasGames => _sessions.Count > 0;

    /// <summary>Aplica as listas editadas, esquecendo jogos que passaram a ser excluídos.</summary>
    public void ReloadLists()
    {
        _included = ToNames(settings.IncludedApps);
        _excluded = ToNames([.. DefaultExcludedApps, .. settings.ExcludedApps]);
        RemoveSessions(game => _excluded.Contains(game.Name) && !_included.Contains(game.Name));
    }

    public bool IsRunning(GameSession game) => _sessions.Contains(game);

    private List<GameSession> RemoveSessions(Predicate<GameSession> match)
    {
        var removed = _sessions.FindAll(match);
        foreach (var game in removed)
        {
            _sessions.Remove(game);
            game.Dispose();
        }

        return removed;
    }

    private static bool CoversMonitor(IntPtr window)
    {
        // Com a barra de tarefas oculta, uma janela comum maximizada também cobre o monitor.
        var hasCaption = (GetWindowLongPtr(window, GWL_STYLE).ToInt64() & WS_CAPTION) == WS_CAPTION;
        if (hasCaption && IsZoomed(window)) return false;

        return GetWindowRect(window, out var rect)
            && TryGetMonitorBounds(MonitorFromWindow(window, MONITOR_DEFAULTTONEAREST), out var monitor)
            && rect.Contains(monitor);
    }

    /// <summary>Nome do executável sem a extensão, como é comparado nas listas.</summary>
    public static string ToName(string app)
    {
        app = app.Trim();
        return app.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? app[..^4] : app;
    }

    private static HashSet<string> ToNames(IEnumerable<string> apps) =>
        apps.Where(app => !string.IsNullOrWhiteSpace(app))
            .Select(ToName)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
}
