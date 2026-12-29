using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace BackBeatHud;

public enum BarItemKind { Fps, Time, Playtime, Cpu, Gpu, Disk, Media }

public enum BarStyle { Simple, Layered }

public enum BarPosition { TopLeft, TopCenter, TopRight, BottomLeft, BottomCenter, BottomRight }

/// <summary>Preferências salvas em %AppData%\BackBeatHUD\settings.json. Sem o arquivo, valem os padrões.</summary>
public sealed class Settings
{
    public const string DefaultColor = "#32C5FF";
    public const int MinFontSize = 8, MaxFontSize = 32;

    public static readonly string[] Colors = ["#F2F2F2", "#E02020", "#FF6A00", "#6DD400", "#44D62C", DefaultColor];

    private static readonly string FilePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "BackBeatHUD", "settings.json");

    public BarStyle Style { get; set; }

    public int FontSize { get; set; } = 11;

    public string Color { get; set; } = DefaultColor;

    public BarPosition Position { get; set; }

    public BarItemKind[] HiddenItems { get; set; } = [];

    public bool ShowOutsideGames { get; set; }

    /// <summary>Desligada por padrão: usa um driver de baixo nível, que pode incomodar anti-cheats.</summary>
    public bool ReadCpuTemperature { get; set; }

    /// <summary>Executáveis tratados como jogo mesmo em janela comum. Tem prioridade sobre a exclusão.</summary>
    public string[] IncludedApps { get; set; } = [];

    /// <summary>Executáveis que nunca são jogo, somados à lista padrão de <see cref="GameDetector"/>.</summary>
    public string[] ExcludedApps { get; set; } = [];

    public static Settings Load()
    {
        try
        {
            if (!File.Exists(FilePath)) return new Settings();
            var settings = JsonSerializer.Deserialize(File.ReadAllText(FilePath), SettingsJson.Default.Settings) ?? new Settings();
            settings.HiddenItems ??= [];
            settings.IncludedApps ??= [];
            settings.ExcludedApps ??= [];
            settings.FontSize = Math.Clamp(settings.FontSize, MinFontSize, MaxFontSize);
            if (!Colors.Contains(settings.Color)) settings.Color = DefaultColor;
            return settings;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            // Arquivo ilegível não pode impedir a barra de abrir.
            return new Settings();
        }
    }

    /// <summary>Retorna false se o arquivo não pôde ser gravado.</summary>
    public bool Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);

            // Troca o arquivo de uma vez, para uma queda no meio da gravação não corromper o anterior.
            var temporary = FilePath + ".tmp";
            File.WriteAllText(temporary, JsonSerializer.Serialize(this, SettingsJson.Default.Settings));
            File.Move(temporary, FilePath, overwrite: true);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    PropertyNameCaseInsensitive = true,
    UseStringEnumConverter = true,
    WriteIndented = true,
    ReadCommentHandling = JsonCommentHandling.Skip,
    AllowTrailingCommas = true)]
[JsonSerializable(typeof(Settings))]
internal sealed partial class SettingsJson : JsonSerializerContext;
