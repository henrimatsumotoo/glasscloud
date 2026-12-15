using System;

namespace GlassCloud.Services;

/// <summary>
/// Fonte simulada: soma de senoides com fase por barra, ruído suave e um pulso lento, tudo modulado
/// pelo estado do widget e pelo volume. Não ouve áudio nenhum — é só forma plausível de onda.
/// A lógica pura fica em <see cref="SpectrumSignal"/> para poder ser testada.
/// </summary>
public sealed class SimulatedSpectrumSource : ISpectrumSource
{
    public const string Label = "Espectro simulado (não reage ao áudio real)";

    private readonly float[] _noiseTargets = new float[SpectrumSmoother.MaxBars];
    private readonly float[] _noise = new float[SpectrumSmoother.MaxBars];
    private readonly Random _random = new(20261215);
    private long _lastTick;
    private double _time;
    private double _noiseTimer;

    public SimulatedSpectrumSource()
    {
        _lastTick = Environment.TickCount64;
    }

    /// <summary>False quando o widget não está tocando.</summary>
    public bool IsPlaying { get; set; }

    /// <summary>Volume atual do widget, 0 a 1.</summary>
    public double Volume { get; set; } = 0.7;

    /// <summary>A view não está visível: nem vale a pena calcular.</summary>
    public bool Suspend { get; set; }

    /// <summary>Balança um pouco mesmo calado, como um analisador sem sinal.</summary>
    public bool IdleWiggle { get; set; } = true;

    public bool IsActive => IsPlaying && !Suspend && Volume > 0.001;

    public string Description => Label;

    /// <summary>Fase pedida pela view; só entra nas amostras para manter o movimento contínuo.</summary>
    public double Phase { get; set; }

    public void GetBands(Span<float> dest)
    {
        var now = Environment.TickCount64;
        var seconds = Math.Clamp((now - _lastTick) / 1000.0, 0, 0.25);
        _lastTick = now;
        _time += seconds;
        Phase = _time;

        AdvanceNoise(seconds);
        SpectrumSignal.Simulate(dest, _time, _noise, IsActive ? Volume : 0,
            IdleWiggle && !IsPlaying);
    }

    private void AdvanceNoise(double seconds)
    {
        // Alvo novo a cada ~120 ms mantém a textura viva sem tremer demais.
        _noiseTimer += seconds;
        if (_noiseTimer >= 0.12)
        {
            _noiseTimer = 0;
            for (var index = 0; index < _noiseTargets.Length; index++)
            {
                _noiseTargets[index] = (float)_random.NextDouble();
            }
        }

        var blend = 1 - Math.Exp(-8 * seconds);
        for (var index = 0; index < _noise.Length; index++)
        {
            _noise[index] += (_noiseTargets[index] - _noise[index]) * (float)blend;
        }
    }
}

/// <summary>Cálculo puro das amostras simuladas.</summary>
public static class SpectrumSignal
{
    /// <summary>
    /// Envelope em sino, mínimo nas pontas; a metade esquerda fica um pouco mais alta.
    /// </summary>
    public static double Envelope(int index, int count, double exponent = 0.7, double rightScale = 0.92)
    {
        if (count <= 1)
        {
            return 1;
        }

        var position = index / (double)(count - 1);
        var distance = Math.Abs(position * 2 - 1);
        var bell = Math.Pow(Math.Max(0, 1 - distance * distance), exponent);
        return Math.Clamp(position < 0.5 ? bell : bell * rightScale, 0, 1);
    }

    /// <summary>
    /// Níveis simulados de 0 a 1. <paramref name="noise"/> traz um valor aleatório suave por barra.
    /// Com volume zero e <paramref name="idle"/> desligado, tudo cai para zero.
    /// </summary>
    public static void Simulate(Span<float> dest, double time, ReadOnlySpan<float> noise, double volume, bool idle)
    {
        var count = dest.Length;
        if (count == 0)
        {
            return;
        }

        var level = Math.Clamp(volume, 0, 1);
        var pulse = 0.86 + 0.14 * Math.Sin(time * 0.55);
        for (var index = 0; index < count; index++)
        {
            // Frequências baixas mais fortes, como num analisador de verdade.
            var weight = SpectrumSignal.BandWeight(index, count);
            var wave = 0.55
                + 0.34 * Math.Sin(time * 1.7 + index * 0.42)
                + 0.24 * Math.Sin(time * 2.9 + index * 0.17 + 1.3)
                + 0.15 * Math.Sin(time * 0.7 + index * 0.09);
            var jitter = 0.75 + 0.5 * (index < noise.Length ? noise[index] : 0.5);
            var value = Envelope(index, count) * weight * Math.Abs(wave) * jitter * pulse;
            if (idle)
            {
                value = Envelope(index, count) * (0.08 + 0.1 * Math.Abs(Math.Sin(time * 1.1 + index * 0.5)));
            }

            dest[index] = (float)Math.Clamp(value * level, 0, 1);
        }
    }

    /// <summary>Peso por banda: 1 nas frequências mais baixas, ~0.7 no topo.</summary>
    public static double BandWeight(int index, int count)
    {
        if (count <= 1)
        {
            return 1;
        }

        var position = index / (double)(count - 1);
        return 1 - 0.3 * position;
    }
}
