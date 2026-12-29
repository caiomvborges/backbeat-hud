using LibreHardwareMonitor.Hardware;

namespace BackBeatHud;

/// <summary>
/// Temperatura da CPU pelo LibreHardwareMonitor. Exige o driver PawnIO instalado e permissão para
/// usá-lo, e pode incomodar anti-cheats: por isso só é criada quando a opção está ligada.
/// </summary>
internal sealed class CpuTemperature : IDisposable
{
    private Computer? _computer;
    private IHardware? _cpu;
    private ISensor? _sensor;
    private bool _opened;
    private bool _failed;

    public int? Read()
    {
        if (_failed) return null;

        try
        {
            if (!_opened) Open();
            _cpu?.Update();
            return _sensor?.Value is { } celsius and > 0 ? (int)Math.Round(celsius) : null;
        }
        catch (Exception)
        {
            // A biblioteca acessa o hardware e pode falhar de muitas formas. Os demais sensores continuam.
            _failed = true;
            return null;
        }
    }

    public void Dispose()
    {
        try
        {
            _computer?.Close();
        }
        catch (Exception)
        {
            // Mesmo motivo de Read: falhar ao fechar não pode derrubar os demais sensores.
        }
    }

    private void Open()
    {
        _opened = true;
        _computer = new Computer { IsCpuEnabled = true };
        _computer.Open();

        _cpu = _computer.Hardware.FirstOrDefault(hardware => hardware.HardwareType == HardwareType.Cpu);
        _cpu?.Update();
        var temperatures = _cpu?.Sensors.Where(sensor => sensor.SensorType == SensorType.Temperature).ToArray() ?? [];
        _sensor = temperatures.FirstOrDefault(sensor => sensor.Name == "CPU Package") ?? temperatures.FirstOrDefault();
    }
}
