using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace BackBeatHud;

/// <summary>Uma sessão no gráfico: azul até o 1% low e, acima, a ponta rosa até o FPS médio.</summary>
public sealed record SessionBar(string Label, string Description, Geometry Average, Geometry Low)
{
    private const int MaxSessions = 4;
    private const double Width = 32, Height = 96, Gap = 4, Slope = 10;
    private static readonly CultureInfo Portuguese = CultureInfo.GetCultureInfo("pt-BR");

    /// <summary>As últimas sessões do mesmo jogo, da mais antiga para a mais recente.</summary>
    public static List<SessionBar> Create(IReadOnlyList<GameRecord> records, string game)
    {
        var sessions = records.Where(record => record.Name.Equals(game, StringComparison.OrdinalIgnoreCase))
            .Select(record => (Record: record, Average: Parse(record.AverageFps), Low: Parse(record.OnePercentLowFps)))
            .Where(session => session.Average > 0)
            .TakeLast(MaxSessions)
            .ToList();
        if (sessions.Count == 0) return [];

        // "28/12/2026 23:25": a data só serve de rótulo se não se repetir. A dica mostra as duas.
        var useTime = sessions.DistinctBy(session => session.Record.StartedAt.Split(' ')[0]).Count() < sessions.Count;
        var max = sessions.Max(session => session.Average);
        return sessions.ConvertAll(session =>
        {
            var parts = session.Record.StartedAt.Split(' ');
            var label = useTime ? parts[^1] : parts[0][..Math.Min(5, parts[0].Length)];
            var top = Height - (Height * session.Average / max);
            var split = Height - (Height * Math.Min(session.Low, session.Average) / max);
            return new SessionBar(label,
                $"{session.Record.StartedAt}: {session.Record.AverageFps} de FPS médio e {session.Record.OnePercentLowFps} de 1% low",
                CreateTip(top, split - Gap),
                CreateShape(new Point(0, split), new Point(Width, split), new Point(Width, Height), new Point(0, Height)));
        });
    }

    private static Geometry CreateTip(double top, double bottom)
    {
        if (bottom <= top) return Geometry.Empty;   // 1% low quase igual à média.
        return CreateShape(new Point(0, Math.Min(bottom, top + Slope)), new Point(Width, top), new Point(Width, bottom), new Point(0, bottom));
    }

    private static Geometry CreateShape(params Point[] points)
    {
        var shape = new StreamGeometry();
        using (var context = shape.Open())
        {
            context.BeginFigure(points[0], isFilled: true, isClosed: true);
            context.PolyLineTo(points[1..], isStroked: false, isSmoothJoin: false);
        }

        shape.Freeze();
        return shape;
    }

    private static double Parse(string text) => double.TryParse(text, NumberStyles.Float, Portuguese, out var value) ? value : 0;
}

/// <summary>Marca, no fim da lista de jogos, o bloco que adiciona outro.</summary>
public sealed record AddGameTile;
