using System.Globalization;
using System.Windows.Threading;

namespace BackBeatHud;

/// <summary>Valores da barra, atualizados 1 vez por segundo. Usados pela barra e pela pré-visualização.</summary>
public sealed class BarModel
{
    private const string Unavailable = "--";

    private readonly FpsMonitor _fpsMonitor;
    private readonly Sensors _sensors;
    private readonly NowPlaying _nowPlaying;
    private readonly BarItem _fps = new(BarItemKind.Fps, "FPS");
    private readonly BarItem _time = new(BarItemKind.Time, "Time");
    private readonly BarItem _playtime = new(BarItemKind.Playtime, "Playtime");
    private readonly BarItem _cpu = new(BarItemKind.Cpu, "CPU") { Value = Unavailable };
    private readonly BarItem _gpu = new(BarItemKind.Gpu, "GPU 0") { Value = Unavailable };
    private readonly BarItem _disk = new(BarItemKind.Disk, "Hard Disk") { Value = Unavailable };
    private readonly BarItem _media = new(BarItemKind.Media, "Media");
    private readonly DispatcherTimer _clock = new();
    private GameSession? _game;
    private bool _readingSensors;
    private bool _readingMedia;

    public BarModel(FpsMonitor fpsMonitor, Sensors sensors, NowPlaying nowPlaying)
    {
        _fpsMonitor = fpsMonitor;
        _sensors = sensors;
        _nowPlaying = nowPlaying;
        Items = [_fps, _time, _playtime, _cpu, _gpu, _disk, _media];
        _clock.Tick += (_, _) => Update();
    }

    public BarItem[] Items { get; }

    public void Apply(Settings settings)
    {
        foreach (var item in Items) item.Enabled = !settings.HiddenItems.Contains(item.Kind);
    }

    /// <summary>Sem ninguém olhando os valores, nada é lido. Sem jogo, o Playtime fica em 00:00.</summary>
    public void SetState(bool active, GameSession? game)
    {
        var gameChanged = _game != game;
        _game = game;

        if (!active) _clock.Stop();
        else if (!_clock.IsEnabled || gameChanged) Update();
    }

    private void Update()
    {
        var now = DateTime.Now;
        _time.Value = now.ToString("HH:mm:ss", CultureInfo.InvariantCulture);

        _fps.Value = _fpsMonitor.Fps?.ToString("F0", CultureInfo.InvariantCulture) ?? Unavailable;

        var playtime = _game?.Playtime ?? TimeSpan.Zero;
        _playtime.Value = $"{(int)playtime.TotalHours:00}:{playtime.Minutes:00}";

        _ = UpdateSensorsAsync();
        _ = UpdateMediaAsync();

        // Reagenda para logo depois da virada do segundo, para não acumular atraso nem pular segundos.
        _clock.Interval = TimeSpan.FromMilliseconds(1010 - now.Millisecond);
        _clock.Start();
    }

    // Fora da thread da interface, para um disco lento não travar a barra.
    private async Task UpdateSensorsAsync()
    {
        if (_readingSensors) return;
        _readingSensors = true;
        try
        {
            var readings = await Task.Run(_sensors.Read);
            _cpu.Value = Format(readings.CpuLoad, "%") ?? Unavailable;
            _cpu.Detail = Format(readings.CpuTemp, "°C");
            _gpu.Value = Format(readings.GpuLoad, "%") ?? Unavailable;
            _gpu.Detail = Format(readings.GpuTemp, "°C");
            _disk.Value = Format(readings.DiskTemp, "°C") ?? Unavailable;
        }
        finally
        {
            _readingSensors = false;
        }
    }

    private async Task UpdateMediaAsync()
    {
        if (_readingMedia) return;
        _readingMedia = true;
        try
        {
            _media.Value = await Task.Run(_nowPlaying.ReadAsync) ?? "";
        }
        finally
        {
            _readingMedia = false;
        }
    }

    private static string? Format(int? value, string unit) => value is { } number ? $"{number}{unit}" : null;
}
