using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;

namespace BackBeatHud;

public partial class SettingsWindow : BrandWindow
{
    private static readonly string[] ColorNames = ["Branco", "Vermelho", "Laranja", "Verde-limão", "Verde", "Azul"];

    private static readonly CultureInfo Portuguese = CultureInfo.GetCultureInfo("pt-BR");

    private readonly Settings _settings;
    private readonly FpsMonitor _fpsMonitor;
    private readonly Sensors _sensors;
    private readonly DispatcherTimer _refresh = new() { Interval = TimeSpan.FromSeconds(1) };
    private readonly Dictionary<string, AppArt> _art = new(StringComparer.OrdinalIgnoreCase);
    private TimeSpan _lastCpu;
    private long _lastCpuAt;

    public SettingsWindow(Settings settings, BarModel model, FpsMonitor fpsMonitor, Sensors sensors)
    {
        InitializeComponent();
        _settings = settings;
        _fpsMonitor = fpsMonitor;
        _sensors = sensors;
        MaxHeight = SystemParameters.WorkArea.Height;

        AddChoices(StyleChoices, settings.Style, value => settings.Style = value,
            ("Simples", BarStyle.Simple), ("Em camadas", BarStyle.Layered));
        SmallerFont.Click += (_, _) => ChangeFontSize(-1);
        LargerFont.Click += (_, _) => ChangeFontSize(1);
        ShowFontSize();
        AddPositions();
        AddColors();
        AddItems(model);

        ShowOutside.IsChecked = settings.ShowOutsideGames;
        OnToggled(ShowOutside, on => settings.ShowOutsideGames = on);
        StartWithWindows.IsChecked = WindowsStartup.IsEnabled;
        StartWithWindows.Checked += (_, _) => SetStartup(true);
        StartWithWindows.Unchecked += (_, _) => SetStartup(false);
        CpuTemperature.IsChecked = settings.ReadCpuTemperature;
        OnToggled(CpuTemperature, on => settings.ReadCpuTemperature = on);

        AddExcluded.Click += (_, _) => PickApp(isGame: false);
        OpenHistory.Click += (_, _) => ShowHistoryFile();
        GamesTab.Checked += (_, _) => ShowSection();
        BarTab.Checked += (_, _) => ShowSection();
        Activated += (_, _) => _ = RefreshLastGameAsync();   // Uma partida pode ter terminado com a janela aberta.
        _ = RefreshListsAsync();

        Preview.SetModel(model);
        Preview.SizeChanged += (_, _) => UpdatePreviewScale();
        PreviewArea.SizeChanged += (_, _) => UpdatePreviewScale();
        ApplyPreview();

        _refresh.Tick += (_, _) => RefreshStatus();
        _refresh.Start();
        RefreshStatus();
    }

    /// <summary>Uma preferência mudou e já está em <see cref="Settings"/>.</summary>
    public event Action? Changed;

    public void ShowSaveResult(bool saved) => SetNotice(SaveNotice, saved ? null :
        @"As mudanças valem só até fechar o app, porque não foi possível salvá-las. Verifique se a pasta %AppData%\BackBeatHUD permite gravação.");

    protected override void OnClosed(EventArgs e)
    {
        _refresh.Stop();
        base.OnClosed(e);
    }

    private void OnChanged()
    {
        ApplyPreview();
        RefreshStatus();
        Changed?.Invoke();
    }

    private void ApplyPreview()
    {
        Preview.Apply(_settings);
        PreviewBox.HorizontalAlignment = Preview.HorizontalAlignment;
        PreviewBox.VerticalAlignment = Preview.VerticalAlignment;
    }

    private void ChangeFontSize(int step)
    {
        _settings.FontSize = Math.Clamp(_settings.FontSize + step, Settings.MinFontSize, Settings.MaxFontSize);
        ShowFontSize();
        OnChanged();
    }

    private void ShowFontSize()
    {
        FontSizeText.Text = $"{_settings.FontSize} px";
        SmallerFont.IsEnabled = _settings.FontSize > Settings.MinFontSize;
        LargerFont.IsEnabled = _settings.FontSize < Settings.MaxFontSize;
    }

    private void AddChoices<T>(Panel panel, T current, Action<T> set, params (string Label, T Value)[] choices)
    {
        foreach (var (label, value) in choices)
        {
            var button = new RadioButton
            {
                Content = label,
                GroupName = typeof(T).Name,
                Style = (Style)FindResource("Choice"),
                IsChecked = EqualityComparer<T>.Default.Equals(value, current),
            };
            button.Checked += (_, _) => { set(value); OnChanged(); };
            panel.Children.Add(button);
        }
    }

    private void AddPositions()
    {
        foreach (var (label, value) in ((string, BarPosition)[])
        [
            ("Em cima, esquerda", BarPosition.TopLeft), ("Em cima, centro", BarPosition.TopCenter), ("Em cima, direita", BarPosition.TopRight),
            ("Embaixo, esquerda", BarPosition.BottomLeft), ("Embaixo, centro", BarPosition.BottomCenter), ("Embaixo, direita", BarPosition.BottomRight),
        ])
        {
            var button = new RadioButton
            {
                Content = label,
                GroupName = nameof(BarPosition),
                Style = (Style)FindResource("Spot"),
                IsChecked = value == _settings.Position,
            };
            button.Checked += (_, _) => { _settings.Position = value; OnChanged(); };
            Positions.Children.Add(button);
        }
    }

    private void AddColors()
    {
        for (var i = 0; i < Settings.Colors.Length; i++)
        {
            var color = Settings.Colors[i];
            var button = new RadioButton
            {
                GroupName = ColorChoices.Name,
                Style = (Style)FindResource("Swatch"),
                Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color)),
                IsChecked = color == _settings.Color,
                ToolTip = ColorNames[i],
            };
            AutomationProperties.SetName(button, ColorNames[i]);
            button.Checked += (_, _) => { _settings.Color = color; OnChanged(); };
            ColorChoices.Children.Add(button);
        }
    }

    private void AddItems(BarModel model)
    {
        foreach (var item in model.Items)
        {
            var button = new CheckBox
            {
                Content = item.Label,
                Style = (Style)FindResource("Chip"),
                IsChecked = !_settings.HiddenItems.Contains(item.Kind),
            };
            OnToggled(button, on =>
            {
                var others = _settings.HiddenItems.Where(kind => kind != item.Kind);
                _settings.HiddenItems = on ? [.. others] : [.. others, item.Kind];
            });
            ItemChoices.Children.Add(button);
        }
    }

    // Checked e Unchecked, e não Click, para valer também com ferramentas de acessibilidade.
    private void OnToggled(ToggleButton button, Action<bool> set)
    {
        button.Checked += (_, _) => { set(true); OnChanged(); };
        button.Unchecked += (_, _) => { set(false); OnChanged(); };
    }

    private void SetStartup(bool enabled)
    {
        // Também é chamado ao desfazer a marcação abaixo, quando nada muda no Windows.
        if (enabled == WindowsStartup.IsEnabled) return;

        var saved = WindowsStartup.TrySet(enabled);
        SetNotice(StartupNotice, saved ? null : "O Windows não permitiu a mudança. Ajuste em Configurações, Aplicativos, Inicialização.");
        StartWithWindows.IsChecked = WindowsStartup.IsEnabled;
    }

    private void ShowSection()
    {
        // Hidden, e não Collapsed: a altura da janela continua a mesma nas duas seções.
        var games = GamesTab.IsChecked == true;
        GamesSection.Visibility = games ? Visibility.Visible : Visibility.Hidden;
        BarSection.Visibility = games ? Visibility.Hidden : Visibility.Visible;
    }

    private async Task RefreshLastGameAsync()
    {
        var records = await Task.Run(() => GameHistory.Read(GameHistory.DefaultPath));
        if (records.Count == 0) return;

        var last = records[^1];
        await LoadArtAsync([last.Name]);
        DataContext = new { Art = GetArt(last.Name), Record = last, Sessions = SessionBar.Create(records, last.Name) };
        LastGame.Visibility = Visibility.Visible;
    }

    private static void ShowHistoryFile()
    {
        try
        {
            Process.Start(new ProcessStartInfo(GameHistory.DefaultPath) { UseShellExecute = true })?.Dispose();
        }
        catch (Win32Exception)
        {
            // Nenhum programa abre CSV neste PC: mostra o arquivo na pasta.
            Process.Start("explorer.exe", $"/select,\"{GameHistory.DefaultPath}\"").Dispose();
        }
    }

    /// <summary>Mostra os nomes na hora e os ícones assim que forem lidos do disco.</summary>
    private async Task RefreshListsAsync()
    {
        ShowLists();
        if (await LoadArtAsync([.. _settings.IncludedApps, .. _settings.ExcludedApps])) ShowLists();
    }

    /// <summary>Retorna false se todos já estavam carregados.</summary>
    private async Task<bool> LoadArtAsync(string[] apps)
    {
        string[] missing = [.. apps.Where(app => !_art.ContainsKey(GameDetector.ToName(app)))];
        if (missing.Length == 0) return false;

        foreach (var art in await Task.Run(() => AppArt.Load(missing))) _art[GameDetector.ToName(art.FileName)] = art;
        return true;
    }

    private void ShowLists()
    {
        IncludedApps.ItemsSource = _settings.IncludedApps.Select(GetArt).Append<object>(new AddGameTile()).ToList();
        ExcludedApps.ItemsSource = _settings.ExcludedApps.Select(GetArt).ToList();
    }

    private AppArt GetArt(string app) => _art.GetValueOrDefault(GameDetector.ToName(app)) ?? AppArt.CreateEmpty(app);

    private void OnRemoveGame(object sender, RoutedEventArgs e)
    {
        var app = ((AppArt)((Button)sender).DataContext).FileName;
        _settings.IncludedApps = [.. _settings.IncludedApps.Where(other => !IsSameApp(other, app))];
        OnListsChanged();
    }

    private void OnRemoveExcluded(object sender, RoutedEventArgs e)
    {
        var app = ((AppArt)((Button)sender).DataContext).FileName;
        _settings.ExcludedApps = [.. _settings.ExcludedApps.Where(other => !IsSameApp(other, app))];
        OnListsChanged();
    }

    private void OnAddGame(object sender, RoutedEventArgs e) => PickApp(isGame: true);

    private void PickApp(bool isGame)
    {
        var listed = isGame ? _settings.IncludedApps : _settings.ExcludedApps;
        var picker = new AppPickerWindow(
            isGame ? "Adicionar jogo" : "Ignorar um app",
            file => listed.Any(app => IsSameApp(app, file))) { Owner = this };

        // Apaga a janela de trás, para a escolha se destacar.
        Page.Opacity = 0.4;
        picker.ShowDialog();
        Page.Opacity = 1;
        if (picker.SelectedFileName is { } fileName) AddApp(fileName, isGame);
    }

    // Um app fica em uma lista só: entrar em uma tira da outra.
    private void AddApp(string app, bool isGame)
    {
        string[] included = [.. _settings.IncludedApps.Where(other => !IsSameApp(other, app))];
        string[] excluded = [.. _settings.ExcludedApps.Where(other => !IsSameApp(other, app))];
        _settings.IncludedApps = isGame ? [.. included, app] : included;
        _settings.ExcludedApps = isGame ? excluded : [.. excluded, app];
        OnListsChanged();
    }

    private void OnListsChanged()
    {
        _ = RefreshListsAsync();
        OnChanged();
    }

    private static bool IsSameApp(string a, string b) =>
        string.Equals(GameDetector.ToName(a), GameDetector.ToName(b), StringComparison.OrdinalIgnoreCase);

    /// <summary>A barra larga é reduzida para caber na prévia. Sem aviso, os tamanhos pareceriam iguais.</summary>
    private void UpdatePreviewScale()
    {
        if (Preview.ActualWidth == 0 || Preview.ActualHeight == 0 || PreviewArea.ActualWidth == 0) return;

        var scale = Math.Min(PreviewArea.ActualWidth / Preview.ActualWidth, PreviewArea.ActualHeight / Preview.ActualHeight);
        PreviewNote.Text = "Clique na tela para escolher onde a barra fica."
            + (scale < 0.995 ? $" Prévia em {(scale * 100).ToString("F0", Portuguese)}% do tamanho real." : "");
    }

    private static void SetNotice(TextBlock notice, string? text)
    {
        notice.Text = text ?? "";
        notice.Visibility = text is null ? Visibility.Collapsed : Visibility.Visible;
    }

    private void RefreshStatus()
    {
        SetNotice(FpsNotice, _fpsMonitor.Error is { } error ? $"FPS indisponível. {error}" : null);

        CpuNotice.Text = _settings.ReadCpuTemperature && !_sensors.HasCpuTemperature
            ? "Sem leitura. Instale o driver PawnIO e abra o app como administrador."
            : "Exige o driver PawnIO e pode incomodar o anti-cheat de alguns jogos.";

        var (memory, cpu) = MeasureUsage();
        var elapsed = Stopwatch.GetElapsedTime(_lastCpuAt);
        var percent = _lastCpuAt == 0 || elapsed <= TimeSpan.FromMilliseconds(200)
            ? (double?)null
            : Math.Max(0, (cpu - _lastCpu) / elapsed / Environment.ProcessorCount * 100);
        if (percent is null && _lastCpuAt != 0) return;   // Chamada logo após a anterior: aguarda a próxima.

        (_lastCpu, _lastCpuAt) = (cpu, Stopwatch.GetTimestamp());
        Usage.Text = $"Consumo do app: {(memory / 1048576.0).ToString("F0", Portuguese)} MB de RAM"
            + (percent is { } value ? $", {value.ToString("F1", Portuguese)}% de CPU" : "");
    }

    // Soma o PresentMon, que só existe por causa do app.
    private (long Memory, TimeSpan Cpu) MeasureUsage()
    {
        using var self = Process.GetCurrentProcess();
        var memory = self.PrivateMemorySize64;
        var cpu = self.TotalProcessorTime;

        if (_fpsMonitor.ProcessId is { } id)
        {
            try
            {
                using var capture = Process.GetProcessById(id);
                memory += capture.PrivateMemorySize64;
                cpu += capture.TotalProcessorTime;
            }
            catch (Exception e) when (e is ArgumentException or InvalidOperationException)
            {
                // O PresentMon terminou agora.
            }
        }

        return (memory, cpu);
    }
}
