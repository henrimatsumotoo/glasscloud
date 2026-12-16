using GlassCloud.Services;

namespace GlassCloud.Tests;

public sealed class SpectrumAnalysisTests
{
    [Fact]
    public void LogBands_CoversWholeRangeWithMonotonicEdges()
    {
        var bands = SpectrumAnalysis.LogBands(sampleRate: 48000, fftSize: 2048, bandCount: 64);

        Assert.Equal(64, bands.Length);
        for (var index = 0; index < bands.Length; index++)
        {
            Assert.True(bands[index].StartBin <= bands[index].EndBin, $"banda {index} vazia");
            Assert.True(bands[index].EndBin < 1024, $"banda {index} passou de Nyquist");
            if (index > 0)
            {
                Assert.True(bands[index].StartBin > bands[index - 1].StartBin,
                    $"banda {index} começou antes da anterior");
            }
        }

        // 40 Hz em 48 kHz/2048 ≈ bin 1,7; 16 kHz ≈ bin 683.
        Assert.InRange(bands[0].StartBin, 1, 3);
        Assert.InRange(bands[^1].EndBin, 670, 690);
    }

    [Fact]
    public void LogBands_LowBandsAreNarrowerThanHighBands()
    {
        var bands = SpectrumAnalysis.LogBands(48000, 2048, 32);

        Assert.True(bands[^1].Count > bands[0].Count * 4,
            $"esperava bandas agudas mais largas: grave={bands[0].Count}, agudo={bands[^1].Count}");
    }

    [Fact]
    public void LogBands_InvalidArguments_ReturnEmpty()
    {
        Assert.Empty(SpectrumAnalysis.LogBands(0, 2048, 64));
        Assert.Empty(SpectrumAnalysis.LogBands(48000, 0, 64));
        Assert.Empty(SpectrumAnalysis.LogBands(48000, 2048, 0));
    }

    [Theory]
    [InlineData(-70, 0f)]
    [InlineData(-10, 1f)]
    [InlineData(-40, 0.5f)]
    public void NormalizeDecibels_MapsTheMeterRange(double decibels, float expected)
    {
        // NormalizeDecibels recebe magnitude, então converte-se o dB de volta.
        var magnitude = Math.Pow(10, decibels / 20);

        var normalized = SpectrumAnalysis.NormalizeDecibels(magnitude);

        Assert.Equal(expected, normalized, 3);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(double.NaN)]
    public void NormalizeDecibels_SilenceOrGarbageIsZero(double magnitude)
    {
        Assert.Equal(0, SpectrumAnalysis.NormalizeDecibels(magnitude));
    }

    [Fact]
    public void NormalizeDecibels_ClampsAboveCeiling()
    {
        Assert.Equal(1, SpectrumAnalysis.NormalizeDecibels(1000));
    }

    [Fact]
    public void Hann_WindowTapersBothEnds()
    {
        var samples = new float[64];
        Array.Fill(samples, 1f);
        var windowed = new float[64];

        SpectrumAnalysis.Hann(samples, windowed);

        Assert.Equal(0, windowed[0], 5);
        Assert.Equal(0, windowed[^1], 5);
        Assert.InRange(windowed[32], 0.99f, 1f);
        Assert.All(windowed, value => Assert.InRange(value, 0f, 1f));
    }

    [Fact]
    public void DominantColor_PicksTheSaturatedColour()
    {
        // 8x8: metade vermelha viva, metade cinza; o vermelho tem de ganhar.
        var bitmap = Solid(8, 8, (255, 40, 40));
        PaintRightHalf(bitmap, 8, 8, (128, 128, 128));

        var color = SpectrumAnalysis.DominantColor(bitmap, 8, 8, 8 * 4);

        Assert.True(color.R > color.G && color.R > color.B, $"esperava vermelho, veio {color}");
        Assert.InRange(color.R, 150, 255);
    }

    [Fact]
    public void DominantColor_GrayscaleImageIsTransparent()
    {
        var bitmap = Solid(8, 8, (120, 120, 120));

        var color = SpectrumAnalysis.DominantColor(bitmap, 8, 8, 8 * 4);

        Assert.Equal(0, color.A);
    }

    [Fact]
    public void DominantColor_InvalidBufferIsTransparent()
    {
        var color = SpectrumAnalysis.DominantColor(Array.Empty<byte>(), 8, 8, 32);

        Assert.Equal(0, color.A);
    }

    private static byte[] Solid(int width, int height, (byte R, byte G, byte B) color)
    {
        var bytes = new byte[width * height * 4];
        for (var index = 0; index < width * height; index++)
        {
            bytes[index * 4] = color.B;
            bytes[index * 4 + 1] = color.G;
            bytes[index * 4 + 2] = color.R;
            bytes[index * 4 + 3] = 255;
        }

        return bytes;
    }

    private static void PaintRightHalf(byte[] bytes, int width, int height, (byte R, byte G, byte B) color)
    {
        for (var y = 0; y < height; y++)
        {
            for (var x = width / 2; x < width; x++)
            {
                var offset = (y * width + x) * 4;
                bytes[offset] = color.B;
                bytes[offset + 1] = color.G;
                bytes[offset + 2] = color.R;
                bytes[offset + 3] = 255;
            }
        }
    }
}
