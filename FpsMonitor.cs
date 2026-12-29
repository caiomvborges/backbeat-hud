using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace BackBeatHud;

/// <summary>Mede o FPS de um processo com o PresentMon de console, executado como processo filho.</summary>
public sealed class FpsMonitor : IDisposable
{
    private const string SessionName = "BackBeatHUD";
    private const double WindowMs = 1000;
    private static readonly TimeSpan StaleAfter = TimeSpan.FromSeconds(2);

    private readonly Lock _lock = new();
    private readonly Queue<double> _intervals = new();
    private readonly SafeFileHandle _job = CreateKillOnCloseJob();
    private double _intervalSum;
    private long _lastFrameAt;
    private Process? _process;
    private FrameStats? _stats;

    /// <summary>Por que o FPS está indisponível, para a tela de configuração (etapa 6).</summary>
    public string? Error { get; private set; }

    /// <summary>PID do PresentMon, ou null se não há captura.</summary>
    public int? ProcessId => _process?.Id;

    /// <summary>Se os quadros entram no histórico: só com o jogo em primeiro plano.</summary>
    public volatile bool IsRecording;

    /// <summary>FPS do último segundo, ou null se não chegam quadros.</summary>
    public double? Fps
    {
        get
        {
            lock (_lock)
            {
                if (_intervals.Count == 0 || Stopwatch.GetElapsedTime(_lastFrameAt) > StaleAfter) return null;
                return _intervals.Count * 1000 / _intervalSum;
            }
        }
    }

    public void Start(GameSession game)
    {
        Stop();
        _stats = game.Frames;
        Error = null;

        var path = Path.Combine(AppContext.BaseDirectory, "PresentMon.exe");
        if (!File.Exists(path))
        {
            Error = "PresentMon.exe não está na pasta do aplicativo.";
            return;
        }

        var start = new ProcessStartInfo(path)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        foreach (var argument in (string[])
        [
            "--process_id", game.ProcessId.ToString(CultureInfo.InvariantCulture),
            "--output_stdout",
            "--v2_metrics",
            "--session_name", SessionName,
            "--stop_existing_session",
            "--terminate_on_proc_exit",
        ])
        {
            start.ArgumentList.Add(argument);
        }

        try
        {
            var process = Process.Start(start)!;
            AssignProcessToJobObject(_job, process.SafeHandle);
            _process = process;
            _ = Task.Run(() => ReadFramesAsync(process));
        }
        catch (Win32Exception e)
        {
            Error = $"O PresentMon não pôde ser iniciado: {e.Message}";
        }
    }

    public void Stop()
    {
        var process = _process;
        _process = null;

        if (process is not null)
        {
            // Encerrar a sessão ETW faz o PresentMon terminar sozinho. Se ele fosse apenas
            // finalizado, a sessão de captura continuaria ativa no Windows.
            StopSession();
            if (!process.WaitForExit(2000)) process.Kill();
            process.Dispose();
        }

        lock (_lock) ClearFrames();
    }

    /// <summary>Encerra a sessão de captura, inclusive uma deixada por um travamento anterior.</summary>
    public static void StopSession()
    {
        const int propertiesSize = 120;   // EVENT_TRACE_PROPERTIES em x64
        const int nameBytes = 2048;
        const int size = propertiesSize + 2 * nameBytes;

        var properties = new byte[size];
        BitConverter.TryWriteBytes(properties.AsSpan(0), size);                          // Wnode.BufferSize
        BitConverter.TryWriteBytes(properties.AsSpan(112), propertiesSize + nameBytes);  // LogFileNameOffset
        BitConverter.TryWriteBytes(properties.AsSpan(116), propertiesSize);              // LoggerNameOffset
        ControlTrace(0, SessionName, properties, EVENT_TRACE_CONTROL_STOP);
    }

    public void Dispose()
    {
        Stop();
        _job.Dispose();
    }

    private async Task ReadFramesAsync(Process process)
    {
        try
        {
            var errors = process.StandardError.ReadToEndAsync();
            var output = process.StandardOutput;
            var column = -1;

            while (await output.ReadLineAsync().ConfigureAwait(false) is { } line)
            {
                if (column < 0)
                {
                    column = FindIntervalColumn(line);
                }
                else if (TryGetField(line, column, out var field)
                    && double.TryParse(field, NumberStyles.Float, CultureInfo.InvariantCulture, out var interval)
                    && interval > 0)
                {
                    AddFrame(process, interval);
                }
            }

            var message = (await errors.ConfigureAwait(false)).Trim();
            await process.WaitForExitAsync().ConfigureAwait(false);
            if (_process == process && process.ExitCode != 0)
            {
                // O texto do PresentMon é longo e em inglês: na tela vai só o que a pessoa pode fazer.
                Error = message.Contains("access denied", StringComparison.OrdinalIgnoreCase)
                    ? "Falta permissão. Abra o app como administrador ou entre no grupo Usuários de Log de Desempenho do Windows."
                    : $"O PresentMon terminou com o código {process.ExitCode}.";
            }
        }
        catch (Exception e) when (e is IOException or InvalidOperationException)
        {
            // A captura foi encerrada por Stop durante a leitura.
        }
    }

    private void AddFrame(Process source, double interval)
    {
        lock (_lock)
        {
            if (_process != source) return;
            if (IsRecording) _stats?.Add(interval);

            // Depois de uma pausa longa, os quadros antigos não representam o último segundo.
            if (Stopwatch.GetElapsedTime(_lastFrameAt) > StaleAfter) ClearFrames();

            _lastFrameAt = Stopwatch.GetTimestamp();
            _intervals.Enqueue(interval);
            _intervalSum += interval;
            while (_intervals.Count > 1 && _intervalSum - _intervals.Peek() >= WindowMs)
            {
                _intervalSum -= _intervals.Dequeue();
            }
        }
    }

    private void ClearFrames()
    {
        _intervals.Clear();
        _intervalSum = 0;
    }

    private static int FindIntervalColumn(string header)
    {
        var columns = header.TrimStart('\uFEFF').Split(',');
        var index = Array.IndexOf(columns, "MsBetweenPresents");
        return index >= 0 ? index : Array.IndexOf(columns, "FrameTime");
    }

    private static bool TryGetField(ReadOnlySpan<char> line, int index, out ReadOnlySpan<char> field)
    {
        foreach (var range in line.Split(','))
        {
            if (index-- > 0) continue;
            field = line[range];
            return true;
        }

        field = default;
        return false;
    }

    /// <summary>O Windows finaliza o PresentMon junto com o app, mesmo se o app travar.</summary>
    private static SafeFileHandle CreateKillOnCloseJob()
    {
        var job = CreateJobObject(IntPtr.Zero, null);
        var limits = new byte[144];   // JOBOBJECT_EXTENDED_LIMIT_INFORMATION em x64
        BitConverter.TryWriteBytes(limits.AsSpan(16), JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE);
        SetInformationJobObject(job, JobObjectExtendedLimitInformation, limits, limits.Length);
        return job;
    }

    private const uint EVENT_TRACE_CONTROL_STOP = 1;
    private const int JobObjectExtendedLimitInformation = 9;
    private const uint JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE = 0x2000;

    [DllImport("advapi32.dll", EntryPoint = "ControlTraceW", CharSet = CharSet.Unicode)]
    private static extern uint ControlTrace(ulong session, string name, [In, Out] byte[] properties, uint control);

    [DllImport("kernel32.dll", EntryPoint = "CreateJobObjectW", CharSet = CharSet.Unicode)]
    private static extern SafeFileHandle CreateJobObject(IntPtr attributes, string? name);

    [DllImport("kernel32.dll")]
    private static extern bool SetInformationJobObject(SafeFileHandle job, int infoClass, byte[] info, int size);

    [DllImport("kernel32.dll")]
    private static extern bool AssignProcessToJobObject(SafeFileHandle job, SafeProcessHandle process);
}
