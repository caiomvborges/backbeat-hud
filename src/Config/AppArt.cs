using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace BackBeatHud;

/// <summary>Nome e ícone de um app, lidos do próprio executável.</summary>
/// <param name="Backdrop">Fundo com as cores do ícone.</param>
/// <param name="IsSolid">O ícone já tem fundo e pode preencher o bloco inteiro.</param>
public sealed partial record AppArt(string FileName, string Name, ImageSource? Icon, ImageSource? Backdrop, bool IsSolid)
{
    // Na tela chegam a 112 px. Com 256 px, o app ficaria uns 10 MB mais pesado com a janela aberta.
    private const int IconSize = 128;

    public string Initial => Name[..1].ToUpperInvariant();

    /// <summary>Nome inteiro, que pode não caber no bloco, e o executável.</summary>
    public string Tip => $"{Name}\n{FileName}";

    /// <summary>Sem o executável no PC: só o nome.</summary>
    public static AppArt CreateEmpty(string fileName) => new(fileName, GameDetector.ToName(fileName), null, null, false);

    /// <summary>Lê disco e registro: chamar fora da thread da interface.</summary>
    public static List<AppArt> Load(IReadOnlyCollection<string> fileNames)
    {
        var paths = AppCatalog.FindPaths(fileNames);
        return fileNames.Select(file => paths.TryGetValue(GameDetector.ToName(file), out var path)
            ? Create(file, path)
            : CreateEmpty(file)).ToList();
    }

    private static AppArt Create(string fileName, string path)
    {
        var name = AppCatalog.GetDescription(path);
        if (LoadIcon(path, IconSize) is not { } icon) return new AppArt(fileName, name, null, null, false);

        var stride = icon.PixelWidth * 4;
        var pixels = new byte[stride * icon.PixelHeight];
        new FormatConvertedBitmap(icon, PixelFormats.Bgra32, null, 0).CopyPixels(pixels, stride, 0);

        // Dois cantos opacos bastam para saber que o ícone é um quadrado cheio.
        var isSolid = pixels[(4 * stride) + (4 * 4) + 3] == 255 && pixels[^((4 * stride) + (4 * 4) + 1)] == 255;
        return new AppArt(fileName, name, icon, CreateBackdrop(pixels, icon.PixelWidth, icon.PixelHeight), isSolid);
    }

    public static BitmapSource? LoadIcon(string path, int size)
    {
        var icons = new IntPtr[1];
        if (PrivateExtractIcons(path, 0, size, size, icons, null, 1, 0) is 0 or uint.MaxValue || icons[0] == IntPtr.Zero) return null;

        try
        {
            var icon = Imaging.CreateBitmapSourceFromHIcon(icons[0], Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
            icon.Freeze();
            return icon;
        }
        finally
        {
            DestroyIcon(icons[0]);
        }
    }

    /// <summary>Mistura as cores médias de 9 partes do ícone. Bem mais leve que desfocar a imagem.</summary>
    private static BitmapSource CreateBackdrop(byte[] pixels, int width, int height)
    {
        const int cells = 3, size = 48;
        const double softness = 5;
        double[] plate = [0x27, 0x1B, 0x17];   // Azul, verde e vermelho da cor Plate, atrás das partes transparentes.
        var averages = new double[cells * cells, 3];
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var pixel = ((y * width) + x) * 4;
                var cell = (y * cells / height * cells) + (x * cells / width);
                var alpha = pixels[pixel + 3] / 255.0;
                for (var c = 0; c < 3; c++) averages[cell, c] += (pixels[pixel + c] * alpha) + (plate[c] * (1 - alpha));
            }
        }

        var perCell = (double)width * height / (cells * cells);
        var result = new byte[size * size * 4];
        for (var y = 0; y < size; y++)
        {
            for (var x = 0; x < size; x++)
            {
                double total = 0, blue = 0, green = 0, red = 0;
                for (var cell = 0; cell < cells * cells; cell++)
                {
                    var dx = (x / (size - 1.0)) - (cell % cells / (cells - 1.0));
                    var dy = (y / (size - 1.0)) - (cell / cells / (cells - 1.0));
                    var weight = Math.Exp(-softness * ((dx * dx) + (dy * dy)));
                    total += weight;
                    blue += averages[cell, 0] * weight;
                    green += averages[cell, 1] * weight;
                    red += averages[cell, 2] * weight;
                }

                var pixel = ((y * size) + x) * 4;
                result[pixel] = (byte)Math.Min(255, blue / total / perCell);
                result[pixel + 1] = (byte)Math.Min(255, green / total / perCell);
                result[pixel + 2] = (byte)Math.Min(255, red / total / perCell);
            }
        }

        var backdrop = BitmapSource.Create(size, size, 96, 96, PixelFormats.Bgr32, null, result, size * 4);
        backdrop.Freeze();
        return backdrop;
    }

    // "League of Legends (TM) Client" vira "League of Legends", e "Icarus-Win64-Shipping", "Icarus".
    internal static string CleanName(string name)
    {
        var clean = NoisePattern().Replace(name, "").Trim();
        return clean.Length > 0 ? clean : name;
    }

    [GeneratedRegex(@"\s*(\(TM\)|\(R\)|™|®)(\s+Client$)?|-Win64-Shipping$", RegexOptions.IgnoreCase)]
    private static partial Regex NoisePattern();

    [DllImport("user32.dll", EntryPoint = "PrivateExtractIconsW", CharSet = CharSet.Unicode)]
    private static extern uint PrivateExtractIcons(string file, int index, int width, int height, [Out] IntPtr[] icons, uint[]? ids, uint count, uint flags);

    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr icon);
}
