using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace BackBeatHud;

/// <summary>Leituras do momento. Null significa sensor indisponível.</summary>
public readonly record struct SensorReadings(int? CpuLoad, int? CpuTemp, int? GpuLoad, int? GpuTemp, int? DiskTemp);

/// <summary>
/// Lê CPU, GPU e disco. Uso da CPU, GPU e disco vêm do Windows e do driver da NVIDIA, sem driver
/// de baixo nível nem administrador. Só a temperatura da CPU depende do LibreHardwareMonitor.
/// </summary>
public sealed class Sensors(Settings settings)
{
    private static readonly TimeSpan DiskInterval = TimeSpan.FromSeconds(10);

    private readonly CpuLoad _cpuLoad = new();
    private readonly NvidiaGpu _gpu = new();
    private CpuTemperature? _cpuTemperature;
    private int? _diskTemp;
    private long _diskReadAt;

    /// <summary>Se a última leitura trouxe a temperatura da CPU.</summary>
    public bool HasCpuTemperature { get; private set; }

    /// <summary>Não é seguro para chamadas simultâneas. Pode demorar: chamar fora da thread da interface.</summary>
    public SensorReadings Read()
    {
        if (_diskReadAt == 0 || Stopwatch.GetElapsedTime(_diskReadAt) >= DiskInterval)
        {
            _diskTemp = DiskTemperature.Read();
            _diskReadAt = Stopwatch.GetTimestamp();
        }

        // A opção pode mudar com o app aberto.
        if (settings.ReadCpuTemperature)
        {
            _cpuTemperature ??= new CpuTemperature();
        }
        else
        {
            _cpuTemperature?.Dispose();
            _cpuTemperature = null;
        }

        var cpuTemp = _cpuTemperature?.Read();
        HasCpuTemperature = cpuTemp is not null;

        var (gpuLoad, gpuTemp) = _gpu.Read();
        return new SensorReadings(_cpuLoad.Read(), cpuTemp, gpuLoad, gpuTemp, _diskTemp);
    }
}

/// <summary>Uso da CPU entre duas leituras seguidas.</summary>
internal sealed class CpuLoad
{
    private static readonly TimeSpan MaxGap = TimeSpan.FromSeconds(3);

    private long _idle, _total, _readAt;

    public int? Read()
    {
        if (!GetSystemTimes(out var idle, out var kernel, out var user)) return null;

        var total = kernel + user;   // O tempo de kernel já inclui o ocioso.
        var idleDelta = idle - _idle;
        var totalDelta = total - _total;

        // Com a barra oculta não há leitura: a média do período inteiro não serviria como valor atual.
        var isRecent = _readAt != 0 && Stopwatch.GetElapsedTime(_readAt) <= MaxGap;

        (_idle, _total, _readAt) = (idle, total, Stopwatch.GetTimestamp());
        if (!isRecent || totalDelta <= 0) return null;
        return (int)Math.Round(Math.Clamp(100.0 * (totalDelta - idleDelta) / totalDelta, 0, 100));
    }

    [DllImport("kernel32.dll")]
    private static extern bool GetSystemTimes(out long idle, out long kernel, out long user);
}

/// <summary>Uso e temperatura da GPU NVIDIA pela NVML, instalada junto com o driver de vídeo.</summary>
internal sealed class NvidiaGpu
{
    private const int Success = 0;
    private const int TemperatureGpu = 0;
    private static readonly TimeSpan RetryInterval = TimeSpan.FromSeconds(10);

    private IntPtr _device;
    private long _failedAt;

    public (int? Load, int? Temp) Read()
    {
        if (_device == IntPtr.Zero && !TryOpen()) return (null, null);

        int? load = nvmlDeviceGetUtilizationRates(_device, out var use) == Success ? (int)use.Gpu : null;
        int? temp = nvmlDeviceGetTemperature(_device, TemperatureGpu, out var celsius) == Success ? (int)celsius : null;

        // Por exemplo, após o driver de vídeo reiniciar: abrir de novo mais tarde.
        if (load is null && temp is null)
        {
            _device = IntPtr.Zero;
            _failedAt = Stopwatch.GetTimestamp();
            nvmlShutdown();
        }

        return (load, temp);
    }

    private bool TryOpen()
    {
        if (_failedAt != 0 && Stopwatch.GetElapsedTime(_failedAt) < RetryInterval) return false;

        try
        {
            if (nvmlInit_v2() == Success)
            {
                if (nvmlDeviceGetHandleByIndex_v2(0, out _device) == Success) return true;
                _device = IntPtr.Zero;
                nvmlShutdown();
            }
        }
        catch (Exception e) when (e is DllNotFoundException or EntryPointNotFoundException)
        {
            // PC sem driver da NVIDIA.
        }

        _failedAt = Stopwatch.GetTimestamp();
        return false;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Utilization
    {
        public uint Gpu, Memory;
    }

    [DllImport("nvml.dll"), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern int nvmlInit_v2();

    [DllImport("nvml.dll"), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern int nvmlShutdown();

    [DllImport("nvml.dll"), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern int nvmlDeviceGetHandleByIndex_v2(uint index, out IntPtr device);

    [DllImport("nvml.dll"), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern int nvmlDeviceGetUtilizationRates(IntPtr device, out Utilization utilization);

    [DllImport("nvml.dll"), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern int nvmlDeviceGetTemperature(IntPtr device, int sensor, out uint celsius);
}

/// <summary>Temperatura do disco em que o Windows está instalado, informada pelo próprio Windows.</summary>
internal static class DiskTemperature
{
    private const uint IOCTL_STORAGE_QUERY_PROPERTY = 0x002D1400;
    private const int StorageDeviceTemperatureProperty = 52;
    private const uint FILE_SHARE_READ_WRITE = 3;
    private const uint OPEN_EXISTING = 3;

    // STORAGE_TEMPERATURE_DATA_DESCRIPTOR
    private const int InfoCountOffset = 12;
    private const int FirstTemperatureOffset = 26;
    private const short NotReported = unchecked((short)0x8000);

    public static int? Read()
    {
        var volume = @"\\.\" + Path.GetPathRoot(Environment.SystemDirectory)!.TrimEnd('\\');

        // Acesso 0: basta para consultar propriedades e dispensa administrador.
        using var handle = CreateFile(volume, 0, FILE_SHARE_READ_WRITE, IntPtr.Zero, OPEN_EXISTING, 0, IntPtr.Zero);
        if (handle.IsInvalid) return null;

        var query = new byte[12];
        BitConverter.TryWriteBytes(query, StorageDeviceTemperatureProperty);
        var result = new byte[512];
        if (!DeviceIoControl(handle, IOCTL_STORAGE_QUERY_PROPERTY, query, query.Length, result, result.Length, out var size, IntPtr.Zero)
            || size < FirstTemperatureOffset + sizeof(short)
            || BitConverter.ToUInt16(result, InfoCountOffset) == 0)
        {
            return null;
        }

        var celsius = BitConverter.ToInt16(result, FirstTemperatureOffset);
        return celsius == NotReported ? null : celsius;
    }

    [DllImport("kernel32.dll", EntryPoint = "CreateFileW", CharSet = CharSet.Unicode)]
    private static extern SafeFileHandle CreateFile(
        string name, uint access, uint share, IntPtr security, uint disposition, uint flags, IntPtr template);

    [DllImport("kernel32.dll")]
    private static extern bool DeviceIoControl(
        SafeFileHandle device, uint code, byte[] input, int inputSize, byte[] output, int outputSize, out int returned, IntPtr overlapped);
}
