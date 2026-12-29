using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;

namespace BackBeatHud;

/// <summary>Uma linha do histórico, com os números já no formato do arquivo.</summary>
public sealed record GameRecord(string StartedAt, string Name, string Minutes, string AverageFps, string OnePercentLowFps);

/// <summary>Uma linha por jogo encerrado, em CSV pronto para o Excel em português.</summary>
public sealed class GameHistory(string filePath)
{
    private const int MinFrames = 100;
    private const string Header = "Início;Jogo;Minutos;FPS médio;1% low";
    private static readonly TimeSpan RetryInterval = TimeSpan.FromSeconds(30);
    private static readonly CultureInfo Portuguese = CultureInfo.GetCultureInfo("pt-BR");

    // O Excel bloqueia o arquivo enquanto está aberto: as linhas esperam aqui até ser possível gravar.
    private readonly List<string> _pending = [];
    private long _failedAt;

    public static string DefaultPath { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "BackBeatHUD", "historico.csv");

    public void Add(GameSession game)
    {
        if (game.Frames.Count < MinFrames) return;

        _pending.Add(string.Join(';',
            game.StartedAt.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture),
            Escape(game.Name),
            game.Playtime.TotalMinutes.ToString("F1", Portuguese),
            game.Frames.AverageFps.ToString("F1", Portuguese),
            game.Frames.OnePercentLowFps.ToString("F1", Portuguese)));
        Flush();
    }

    /// <summary>Tenta de novo, de tempos em tempos, gravar o que ficou esperando.</summary>
    public void RetryPending()
    {
        if (_pending.Count > 0 && Stopwatch.GetElapsedTime(_failedAt) >= RetryInterval) Flush();
    }

    /// <summary>As sessões gravadas, da mais antiga para a mais recente.</summary>
    public static List<GameRecord> Read(string filePath)
    {
        try
        {
            if (!File.Exists(filePath)) return [];
            using var reader = new StreamReader(new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite));
            var records = new List<GameRecord>();
            reader.ReadLine();   // Cabeçalho
            while (reader.ReadLine() is { } line)
            {
                // O nome vem do executável e pode ter ponto e vírgula: os números são contados a partir do fim.
                if (line.Split(';') is { Length: >= 5 } fields)
                {
                    records.Add(new GameRecord(fields[0], string.Join(';', fields[1..^3]).Trim('"'), fields[^3], fields[^2], fields[^1]));
                }
            }

            return records;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    private void Flush()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(filePath)!);

            // Com BOM, para o Excel reconhecer os acentos.
            using var stream = new FileStream(filePath, FileMode.Append, FileAccess.Write, FileShare.Read);
            var isNew = stream.Position == 0;
            using var writer = new StreamWriter(stream, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
            if (isNew) writer.WriteLine(Header);
            foreach (var line in _pending) writer.WriteLine(line);
            writer.Flush();
            _pending.Clear();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            _failedAt = Stopwatch.GetTimestamp();
        }
    }

    private static string Escape(string text) =>
        text.AsSpan().ContainsAny(';', '"') ? $"\"{text.Replace("\"", "\"\"")}\"" : text;
}
