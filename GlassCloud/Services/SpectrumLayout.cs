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
    public static double Envelope(int index, int count) => SpectrumSignal.Envelope(index, count);

    /// <summary>
    /// Barras centradas na largura disponível. Se não couber o número pedido, o passo encolhe
    /// (a largura da barra cai junto) em vez de vazar para fora do controle.
    /// </summary>
    public static Span<SpectrumBar> Bars(int count, double width, ReadOnlySpan<float> levels) =>
        Fill(new SpectrumBar[count], count, width, levels);

    /// <summary>
    /// Mesma geometria de <see cref="Bars"/>, mas escrevendo num vetor reaproveitado: o desenho
    /// acontece 60 vezes por segundo, então não vale alocar um array por quadro.
    /// </summary>
    public static Span<SpectrumBar> Fill(Span<SpectrumBar> destination, int count, double width,
        ReadOnlySpan<float> levels)
    {
        count = Math.Min(count, destination.Length);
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

        // Centra pelo que é realmente pintado (a última barra não ocupa o espaço do gap).
        var painted = (count - 1) * pitch + barWidth;
        var start = (width - painted) / 2;
        for (var index = 0; index < count; index++)
        {
            // Cada par espelhado representa a mesma faixa, dos graves no centro aos agudos nas pontas.
            var distance = (count - 1) / 2 - Math.Min(index, count - 1 - index);
            destination[index] = new SpectrumBar(start + index * pitch, barWidth, Peak(levels, count, distance));
        }

        return destination.Slice(0, count);
    }

    internal static double Peak(ReadOnlySpan<float> levels, int count, int distance)
    {
        var first = 2 * distance - (count % 2);
        var a = first >= 0 && first < levels.Length ? Clamp01(levels[first]) : 0;
        var b = first + 1 < levels.Length ? Clamp01(levels[first + 1]) : 0;
        return Math.Max(a, b);
    }

    /// <summary>
    /// Amostras falsas, só para conferir o traço sem fonte: senoides com fase por barra e envelope
    /// em sino. Não é usada pelo app em uso normal.
    /// </summary>
    public static Span<SpectrumBar> Samples(int count, double width, double time)
    {
        var levels = new float[count];
        SpectrumSignal.Simulate(levels, time, ReadOnlySpan<float>.Empty, 1, idle: true);
        return Bars(count, width, levels);
    }

    public static double Clamp01(double value) => double.IsNaN(value) ? 0 : Math.Clamp(value, 0, 1);
}
