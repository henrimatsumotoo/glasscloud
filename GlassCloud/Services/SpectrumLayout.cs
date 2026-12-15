using System;

namespace GlassCloud.Services;

/// <summary>Uma barra já em coordenadas locais do controle.</summary>
public readonly record struct SpectrumBar(double X, double Width, double Level);

/// <summary>
/// Geometria do espectro em função pura do número de barras, da largura, dos níveis e do tempo.
/// Separada da view para poder ser testada sem WPF.
/// </summary>
public static class SpectrumLayout
{
    public const double BarWidth = 3;
    public const double BarGap = 3;
    public const double MinimumBarHeight = 2;

    /// <summary>Envelope em sino, mínimo nas pontas; a metade superior fica um pouco mais alta.</summary>
    public static double Envelope(int index, int count)
    {
        if (count <= 1)
        {
            return 1;
        }

        var position = index / (double)(count - 1);
        var distance = Math.Abs(position * 2 - 1);
        var bell = Math.Pow(1 - distance * distance, 0.7);
        var halves = position < 0.5 ? 1.0 : 0.92;
        return Math.Clamp(bell * halves, 0, 1);
    }

    /// <summary>
    /// Barras centradas na largura disponível. Se não couber o número pedido, o passo encolhe
    /// (a largura da barra cai junto) em vez de vazar para fora do controle.
    /// </summary>
    public static Span<SpectrumBar> Bars(int count, double width, ReadOnlySpan<float> levels, double time)
    {
        if (count <= 0 || width <= 0)
        {
            return Span<SpectrumBar>.Empty;
        }

        var pitch = BarWidth + BarGap;
        if (count * pitch > width)
        {
            pitch = width / count;
        }

        var barWidth = Math.Min(BarWidth, pitch * 0.5);
        var total = count * pitch;
        var start = (width - total) / 2;
        var result = new SpectrumBar[count];
        for (var index = 0; index < count; index++)
        {
            var level = index < levels.Length ? levels[index] : 0f;
            result[index] = new SpectrumBar(start + index * pitch, barWidth, Clamp01(level));
        }

        return result;
    }

    /// <summary>
    /// Amostras falsas, estáticas no tempo além da pulsação lenta: senoides com fase por barra,
    /// envelope em sino e um pouco de variação entre as metades. Serve para a fase 1 e para a
    /// fonte simulada.
    /// </summary>
    public static Span<SpectrumBar> Samples(int count, double width, double time)
    {
        var result = new SpectrumBar[count];
        var pitch = count * (BarWidth + BarGap) > width ? width / count : BarWidth + BarGap;
        var barWidth = Math.Min(BarWidth, pitch * 0.5);
        var start = (width - count * pitch) / 2;
        for (var index = 0; index < count; index++)
        {
            var level = Envelope(index, count) * (0.3 + 0.45 * Math.Abs(Math.Sin(time * 1.6 + index * 0.31)));
            result[index] = new SpectrumBar(start + index * pitch, barWidth, Math.Clamp(level, 0.06, 1));
        }

        return result;
    }

    public static double Clamp01(double value) => double.IsNaN(value) ? 0 : Math.Clamp(value, 0, 1);
}
