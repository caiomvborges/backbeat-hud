namespace BackBeatHud;

/// <summary>
/// FPS médio e 1% low de uma sessão inteira. Agrupa os intervalos em faixas, porque guardar
/// cada quadro de horas de jogo gastaria dezenas de MB. Não é seguro para uso simultâneo.
/// </summary>
public sealed class FrameStats
{
    private const double BucketMs = 0.05;
    private const int BucketCount = 4001;   // Até 200 ms. A última faixa reúne os quadros mais lentos que isso.

    private readonly int[] _counts = new int[BucketCount];
    private readonly double[] _sums = new double[BucketCount];
    private double _totalMs;

    public int Count { get; private set; }

    public double AverageFps => Count == 0 ? 0 : Count * 1000 / _totalMs;

    /// <summary>FPS da média do 1% de quadros mais lentos.</summary>
    public double OnePercentLowFps
    {
        get
        {
            if (Count == 0) return 0;

            var wanted = (int)Math.Ceiling(Count * 0.01);
            var missing = wanted;
            double slowestMs = 0;
            for (var i = BucketCount - 1; missing > 0; i--)
            {
                if (_counts[i] == 0) continue;
                var taken = Math.Min(missing, _counts[i]);
                slowestMs += _sums[i] / _counts[i] * taken;
                missing -= taken;
            }

            return wanted * 1000 / slowestMs;
        }
    }

    public void Add(double intervalMs)
    {
        var bucket = (int)Math.Min(intervalMs / BucketMs, BucketCount - 1);
        _counts[bucket]++;
        _sums[bucket] += intervalMs;
        _totalMs += intervalMs;
        Count++;
    }
}
