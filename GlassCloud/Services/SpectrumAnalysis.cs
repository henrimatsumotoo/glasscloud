using System;
using System.Windows.Media;
using NAudio.Dsp;

namespace GlassCloud.Services;

/// <summary>
/// Cálculo puro do analisador e da cor da capa. Fica aqui, longe do WPF e do NAudio, para poder
/// ser testado sem tocar em áudio nem em janelas.
/// </summary>
public static class SpectrumAnalysis
{
    /// <summary>Faixa audível que o espectro cobre.</summary>
    public const double MinFrequency = 40;
    public const double MaxFrequency = 16000;

    /// <summary>Janela do medidor: abaixo disso é silêncio, acima é "cheio".</summary>
    public const double FloorDb = -70;
    public const double CeilingDb = -10;

    /// <summary>Banda de frequência: primeiro e último bin do FFT que ela cobre.</summary>
    public readonly record struct Band(int StartBin, int EndBin)
    {
        public int Count => Math.Max(1, EndBin - StartBin + 1);
    }

    /// <summary>
    /// Divide 40 Hz–16 kHz em bandas logarítmicas, que é como o ouvido separa frequência.
    /// Cada banda cobre ao menos um bin e as bordas nunca voltam para trás.
    /// </summary>
    public static Band[] LogBands(int sampleRate, int fftSize, int bandCount,
        double minHz = MinFrequency, double maxHz = MaxFrequency)
    {
        if (sampleRate <= 0 || fftSize <= 0 || bandCount <= 0)
        {
            return Array.Empty<Band>();
        }

        var binHz = sampleRate / (double)fftSize;
        var nyquist = sampleRate / 2.0;
        minHz = Math.Clamp(minHz, binHz, nyquist);
        maxHz = Math.Clamp(maxHz, minHz, nyquist);

        var bands = new Band[bandCount];
        var ratio = Math.Log(maxHz / minHz);
        var previousEnd = -1;
        for (var index = 0; index < bandCount; index++)
        {
            var lowEdge = minHz * Math.Exp(ratio * index / bandCount);
            var highEdge = minHz * Math.Exp(ratio * (index + 1) / bandCount);
            var start = (int)Math.Floor(lowEdge / binHz);
            var end = (int)Math.Ceiling(highEdge / binHz) - 1;
            start = Math.Clamp(start, 1, fftSize / 2 - 1);
            end = Math.Clamp(end, start, fftSize / 2 - 1);

            // Bandas nunca se sobrepõem: a próxima começa depois de onde a anterior terminou.
            if (start <= previousEnd)
            {
                start = Math.Min(previousEnd + 1, fftSize / 2 - 1);
                end = Math.Max(end, start);
            }

            bands[index] = new Band(start, end);
            previousEnd = end;
        }

        return bands;
    }

    /// <summary>
    /// Magnitude em dB para 0..1 no intervalo de -70 dB a -10 dB. Abaixo do piso vira zero,
    /// acima do teto vira um.
    /// </summary>
    public static float NormalizeDecibels(double magnitude, double floorDb = FloorDb, double ceilingDb = CeilingDb)
    {
        if (double.IsNaN(magnitude) || magnitude <= 0 || floorDb >= ceilingDb)
        {
            return 0;
        }

        var decibels = 20 * Math.Log10(magnitude);
        var normalized = (decibels - floorDb) / (ceilingDb - floorDb);
        return (float)Math.Clamp(normalized, 0, 1);
    }

    /// <summary>Janela de Hann: some nas pontas do bloco, evitando o degrau que borra o espectro.</summary>
    public static void Hann(ReadOnlySpan<float> samples, Span<float> destination)
    {
        var count = Math.Min(samples.Length, destination.Length);
        for (var index = 0; index < count; index++)
        {
            var factor = 0.5 * (1 - Math.Cos(2 * Math.PI * index / Math.Max(1, count - 1)));
            destination[index] = (float)(samples[index] * factor);
        }
    }

    /// <summary>
    /// Uma FFT do bloco já com janela e as magnitudes médias por banda, em 0..1.
    /// Fica junto para ser testada com sinais conhecidos (seno puro cai numa banda só).
    /// </summary>
    public static void MagnitudeBands(Complex[] complex, ReadOnlySpan<float> samples, int fftBits,
        ReadOnlySpan<Band> bands, Span<float> destination, int bandCount)
    {
        var size = complex.Length;
        for (var index = 0; index < size && index < samples.Length; index++)
        {
            complex[index] = new Complex { X = samples[index], Y = 0 };
        }

        FastFourierTransform.FFT(true, fftBits, complex);

        var count = Math.Min(bandCount, Math.Min(bands.Length, destination.Length));
        for (var band = 0; band < count; band++)
        {
            var range = bands[band];
            var magnitude = 0.0;
            for (var bin = range.StartBin; bin <= range.EndBin; bin++)
            {
                var real = complex[bin].X;
                var imaginary = complex[bin].Y;
                magnitude += Math.Sqrt((real * real) + (imaginary * imaginary));
            }

            destination[band] = NormalizeDecibels(magnitude / Math.Max(1, range.Count));
        }

        for (var band = count; band < destination.Length; band++)
        {
            destination[band] = 0;
        }
    }

    /// <summary>
    /// Cor dominante de um bitmap BGRA (já decodificado). Agrupa os pixels em baldes de matiz e
    /// pesa pela saturação, ignorando quase-preto e quase-branco, que só dariam cinza.
    /// Nenhum pixel é guardado: passa tudo uma vez e devolve uma cor.
    /// </summary>
    public static Color DominantColor(ReadOnlySpan<byte> bgra, int width, int height, int stride)
    {
        if (width <= 0 || height <= 0 || stride < width * 4 || bgra.Length < stride * height)
        {
            return Colors.Transparent;
        }

        // 24 baldes de matiz; cada um guarda peso e uma soma ponderada de RGB.
        const int Buckets = 24;
        Span<double> weights = stackalloc double[Buckets];
        Span<double> reds = stackalloc double[Buckets];
        Span<double> greens = stackalloc double[Buckets];
        Span<double> blues = stackalloc double[Buckets];

        // Amostra no máximo ~64x64 pontos: suficiente para a cor média e barato.
        var stepX = Math.Max(1, width / 64);
        var stepY = Math.Max(1, height / 64);
        for (var y = 0; y < height; y += stepY)
        {
            var row = y * stride;
            for (var x = 0; x < width; x += stepX)
            {
                var offset = row + x * 4;
                if (offset + 2 >= bgra.Length)
                {
                    continue;
                }

                var b = bgra[offset];
                var g = bgra[offset + 1];
                var r = bgra[offset + 2];
                var (hue, saturation, value) = SpectrumPalette.ToHsv(Color.FromRgb(r, g, b));
                if (value < 0.15 || saturation < 0.18)
                {
                    continue;
                }

                // Pixels vivos e médios pesam mais que os quase-pretos.
                var weight = saturation * value;
                var bucket = (int)(hue / 360 * Buckets) % Buckets;
                weights[bucket] += weight;
                reds[bucket] += r * weight;
                greens[bucket] += g * weight;
                blues[bucket] += b * weight;
            }
        }

        var best = -1;
        for (var index = 0; index < Buckets; index++)
        {
            if (weights[index] > 0 && (best < 0 || weights[index] > weights[best]))
            {
                best = index;
            }
        }

        if (best < 0)
        {
            return Colors.Transparent;
        }

        var total = weights[best];
        return Color.FromRgb(
            (byte)Math.Clamp(reds[best] / total, 0, 255),
            (byte)Math.Clamp(greens[best] / total, 0, 255),
            (byte)Math.Clamp(blues[best] / total, 0, 255));
    }
}
