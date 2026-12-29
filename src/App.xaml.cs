using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using static BackBeatHud.NativeMethods;

namespace BackBeatHud;

public partial class App : Application
{
    /// <summary>Abre direto na bandeja, sem mostrar a configuração.</summary>
    internal const string TrayArgument = "--tray";

    private Mutex? _singleInstance;
    private Settings _settings = null!;
    private GameDetector _detector = null!;
    private GameHistory _history = null!;
    private FpsMonitor? _fpsMonitor;
    private Sensors _sensors = null!;
    private BarModel _model = null!;
    private BarWindow _bar = null!;
    private TrayIcon? _tray;
    private DispatcherTimer? _detection;
    private SettingsWindow? _settingsWindow;
    private GameSession? _captured;

    // Escolha em Mostrar/Ocultar na bandeja. Null segue a detecção do jogo.
    private bool? _manualVisibility;

    // Ao sair, a barra fecha antes da configuração e não pode mais ser mostrada.
    private bool _isClosing;

    private bool IsBarOnByDefault => _settings.ShowOutsideGames || _detector.HasGames;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _singleInstance = new Mutex(initiallyOwned: true, @"Local\BackBeatHUD", out var isFirst);
        if (!isFirst)
        {
            TrayIcon.ActivateRunningInstance();
            Shutdown();
            return;
        }

        // A barra é pequena e muda 1 vez por segundo: desenhar por software dispensa
        // a GPU. O WPF ainda carrega o d3d9 para enumerar os monitores.
        RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly;

        FpsMonitor.StopSession();
        _settings = Settings.Load();
        _detector = new GameDetector(_settings);
        _detector.GameEnded += OnGameEnded;
        _history = new GameHistory(GameHistory.DefaultPath);
        _fpsMonitor = new FpsMonitor();
        _sensors = new Sensors(_settings);
        _model = new BarModel(_fpsMonitor, _sensors, new NowPlaying());
        _model.Apply(_settings);
        _bar = new BarWindow(_model);
        _bar.Apply(_settings);
        _bar.Closed += (_, _) =>
        {
            _isClosing = true;
            Shutdown();
        };

        _tray = new TrayIcon { IsBarOn = () => _manualVisibility ?? IsBarOnByDefault };
        _tray.ConfigureRequested += OpenSettings;
        _tray.ToggleRequested += ToggleBar;
        _tray.ExitRequested += Shutdown;

        _detection = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
        _detection.Tick += (_, _) => Detect();
        _detection.Start();
        Detect();

        if (!e.Args.Contains(TrayArgument)) OpenSettings();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _detection?.Stop();
        _tray?.Dispose();
        _fpsMonitor?.Dispose();

        // Sair com o jogo aberto encerra a medição: grava o que foi medido até aqui.
        if (_detector is not null)
        {
            foreach (var game in _detector.Games) _history.Add(game);
        }

        base.OnExit(e);
    }

    private void Detect()
    {
        var game = _detector.Poll(out var window);

        // A captura segue durante o Alt+Tab e só muda quando outro jogo assume ou este termina.
        if (game is not null && game != _captured)
        {
            _captured = game;
            _fpsMonitor!.Start(game);
        }
        else if (_captured is not null && !_detector.IsRunning(_captured))
        {
            StopCapture();   // O jogo foi para a lista de exclusão.
        }

        _fpsMonitor!.IsRecording = game is not null;
        _history.RetryPending();

        var show = _manualVisibility ?? (game is not null || _settings.ShowOutsideGames);
        _model.SetState(show || _settingsWindow is not null, game);

        if (!show) _bar.HideBar();
        else if (game is not null) _bar.ShowOn(MonitorFromWindow(window, MONITOR_DEFAULTTONEAREST));
        else _bar.ShowOn(MonitorFromWindow(IntPtr.Zero, MONITOR_DEFAULTTOPRIMARY));
    }

    private void OnGameEnded(GameSession game)
    {
        // Para antes de gravar, para nenhum quadro chegar durante o cálculo.
        if (game == _captured) StopCapture();
        _history.Add(game);
    }

    private void StopCapture()
    {
        _captured = null;
        _fpsMonitor!.Stop();
    }

    private void ToggleBar()
    {
        var turnOn = !(_manualVisibility ?? IsBarOnByDefault);

        // Se a detecção já faria o mesmo, volta ao automático em vez de fixar a escolha.
        _manualVisibility = turnOn == IsBarOnByDefault ? null : turnOn;
        Detect();
    }

    private void OpenSettings()
    {
        if (_settingsWindow is null)
        {
            _settingsWindow = new SettingsWindow(_settings, _model, _fpsMonitor!, _sensors);
            _settingsWindow.Changed += ApplySettings;
            _settingsWindow.Closed += (_, _) => ReleaseSettingsWindow();
            Detect();
            _settingsWindow.Show();
        }

        if (_settingsWindow.WindowState == WindowState.Minimized) _settingsWindow.WindowState = WindowState.Normal;
        _settingsWindow.Activate();
    }

    private void ApplySettings()
    {
        _model.Apply(_settings);
        _bar.Apply(_settings);
        _detector.ReloadLists();
        Detect();
        _settingsWindow?.ShowSaveResult(_settings.Save());
    }

    private void ReleaseSettingsWindow()
    {
        _settingsWindow = null;
        if (_isClosing) return;

        Detect();

        // O app aloca tão pouco que o GC demoraria a devolver sozinho a memória da janela.
        Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, () =>
            GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, blocking: true, compacting: true));
    }
}
