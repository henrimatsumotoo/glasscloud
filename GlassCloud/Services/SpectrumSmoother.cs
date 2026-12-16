using System;

namespace GlassCloud.Services;

/// <summary>
/// Suavização por barra: ataque rápido, queda lenta. Em silêncio (fonte inativa)
/// as barras caem até o mínimo e o filtro avisa quando podem parar de redesenhar.
/// </summary>
public sealed class SpectrumSmoother
{
    public const int MinBars = 32;
    public const int MaxBars = 96;
    public const double DefaultAttackPerSecond = 2.2;
    public const double DefaultDecayPerSecond = 0.5;

    /// <summary>Queda ao mínimo quando a reprodução para: ~0,4 s até assentar, não 4 s.</summary>
    public const double SettlePerSecond = 9.0;
    public const double Floor = 0.02;

    public Span<float> Levels => _levels;

    private readonly float[] _levels = new float[MaxBars];

    public void Reset() => Array.Clear(_levels);

    /// <summary>
    /// Aproxima o nível filtrado do valor medido. As constantes são "quanto do caminho por segundo",
    /// então o resultado independe da taxa de quadros.
    /// </summary>
    public static float Smooth(double current, double target, double seconds,
        double attackPerSecond = DefaultAttackPerSecond, double decayPerSecond = DefaultDecayPerSecond)
    {
        current = double.IsNaN(current) ? 0 : Math.Clamp(current, 0, 1);
        target = double.IsNaN(target) ? 0 : Math.Clamp(target, 0, 1);
        var rate = target > current ? attackPerSecond : decayPerSecond;
        var blend = 1 - Math.Exp(-rate * Math.Max(0, seconds));
        var next = current + (target - current) * blend;
        return (float)Math.Clamp(next, 0, 1);
    }

    public void Apply(Span<float> values, double seconds,
        double attackPerSecond = DefaultAttackPerSecond, double decayPerSecond = DefaultDecayPerSecond)
    {
        var count = Math.Min(values.Length, _levels.Length);
        var attack = 1 - Math.Exp(-attackPerSecond * Math.Max(0, seconds));
        var decay = 1 - Math.Exp(-decayPerSecond * Math.Max(0, seconds));
        for (var index = 0; index < count; index++)
        {
            var target = float.IsNaN(values[index]) ? 0 : Math.Clamp((double)values[index], 0, 1);
            var blend = target > _levels[index] ? attack : decay;
            _levels[index] = (float)Math.Clamp(_levels[index] + (target - _levels[index]) * blend, 0, 1);
            values[index] = _levels[index];
        }
    }

    public void Relax(Span<float> values, double seconds, double decayPerSecond = SettlePerSecond)
    {
        var count = Math.Min(values.Length, _levels.Length);
        for (var index = 0; index < count; index++)
        {
            _levels[index] = Smooth(_levels[index], 0, seconds, decayPerSecond, decayPerSecond);
            values[index] = _levels[index];
        }
    }

    public bool IsSilent(ReadOnlySpan<float> values)
    {
        var count = Math.Min(values.Length, _levels.Length);
        for (var index = 0; index < count; index++)
        {
            if (_levels[index] > Floor)
            {
                return false;
            }
        }

        return true;
    }
}
