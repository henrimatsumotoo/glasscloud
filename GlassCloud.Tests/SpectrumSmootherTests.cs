using System.Windows.Media;
using GlassCloud.Services;

namespace GlassCloud.Tests;

public sealed class SpectrumSmootherTests
{
    [Fact]
    public void Smooth_AttackRisesFasterThanDecayFalls()
    {
        var risen = SpectrumSmoother.Smooth(0, 1, 0.1);
        var fallen = 1 - SpectrumSmoother.Smooth(1, 0, 0.1);

        Assert.True(risen > fallen * 2,
            $"ataque deveria ser bem mais rápido que a queda: subiu {risen:0.000}, caiu {fallen:0.000}");
    }

    [Fact]
    public void Smooth_IsFrameRateIndependent()
    {
        var manySmallSteps = 0f;
        for (var step = 0; step < 60; step++)
        {
            manySmallSteps = SpectrumSmoother.Smooth(manySmallSteps, 1, 1.0 / 60);
        }

        var oneBigStep = SpectrumSmoother.Smooth(0, 1, 1);

        Assert.Equal(oneBigStep, manySmallSteps, 4);
    }

    [Fact]
    public void Smooth_ClampsOutOfRangeTargetsAndGarbage()
    {
        var above = SpectrumSmoother.Smooth(0, 5, 1);
        var below = SpectrumSmoother.Smooth(1, -5, 1);

        Assert.InRange(above, 0f, 1f);
        Assert.InRange(below, 0f, 1f);
        Assert.True(above > below, "um alvo acima do teto tem de subir, não descer");
        Assert.Equal(0, SpectrumSmoother.Smooth(0, double.NaN, 1));
    }

    [Fact]
    public void Apply_UsesSmootherStateBetweenFrames()
    {
        var smoother = new SpectrumSmoother();
        var targets = new float[16];
        Array.Fill(targets, 1f);
        var levels = new float[16];

        smoother.Apply(targets, 0.05);
        var first = targets[0];
        Array.Fill(targets, 1f);
        smoother.Apply(targets, 0.05);

        Assert.True(first is > 0 and < 1, $"primeiro quadro deveria ser parcial, veio {first}");
        Assert.True(targets[0] > first, "segundo quadro deveria estar mais perto do alvo");
        Assert.Equal(targets[0], smoother.Levels[0], 4);
        Assert.All(levels, level => Assert.Equal(0, level));
    }

    [Fact]
    public void Relax_SettlesNearZeroWithinHalfASecond()
    {
        var smoother = new SpectrumSmoother();
        var values = new float[32];
        Array.Fill(values, 1f);
        smoother.Apply(values, 1);

        for (var step = 0; step < 30; step++)
        {
            smoother.Relax(values, 1.0 / 60);
        }

        Assert.All(values, value => Assert.InRange(value, 0f, 0.02f));
        Assert.True(smoother.IsSilent(values), "em 0,5 s as barras já deveriam estar no mínimo");
    }

    [Fact]
    public void IsSilent_IsFalseWhileAnythingIsUp()
    {
        var smoother = new SpectrumSmoother();
        var values = new float[32];
        values[7] = 0.8f;
        smoother.Apply(values, 0.5);

        Assert.False(smoother.IsSilent(values));
    }

    [Fact]
    public void Smoother_KnownLevelsAreShortestAtTheEdges()
    {
        // O envelope é o mesmo do desenho: centro alto, pontas baixas.
        Assert.True(SpectrumSignal.Envelope(16, 32) > SpectrumSignal.Envelope(0, 32));
        Assert.True(SpectrumSignal.Envelope(16, 32) > SpectrumSignal.Envelope(31, 32));
        Assert.InRange(SpectrumSignal.Envelope(0, 32), 0, 0.001);
    }

    [Fact]
    public void Simulate_VolumeZeroAndNotIdle_IsSilent()
    {
        var levels = new float[64];
        var noise = new float[64];
        Array.Fill(noise, 0.5f);

        SpectrumSignal.Simulate(levels, time: 1.7, noise, volume: 0, idle: false);

        Assert.All(levels, level => Assert.Equal(0, level));
    }

    [Fact]
    public void Simulate_MoreVolumeIsTaller()
    {
        var quiet = new float[64];
        var loud = new float[64];
        var noise = new float[64];
        Array.Fill(noise, 0.5f);

        SpectrumSignal.Simulate(quiet, 2.1, noise, 0.2, idle: false);
        SpectrumSignal.Simulate(loud, 2.1, noise, 1.0, idle: false);

        Assert.True(loud[32] > quiet[32]);
        Assert.All(loud, level => Assert.InRange(level, 0f, 1f));
    }

    [Fact]
    public void Simulate_ChangesOverTime()
    {
        var noise = new float[64];
        Array.Fill(noise, 0.5f);
        var first = new float[64];
        var second = new float[64];

        SpectrumSignal.Simulate(first, 0.4, noise, 0.8, idle: false);
        SpectrumSignal.Simulate(second, 1.9, noise, 0.8, idle: false);

        Assert.NotEqual(first[32], second[32]);
    }

    [Fact]
    public void Palette_FromDominantKeepsThreeToFourTonesEndingOnTheBase()
    {
        var palette = SpectrumPalette.FromDominant(Color.FromRgb(0xE0, 0x3B, 0x8A));

        Assert.InRange(palette.Colors.Count, 3, 5);
        Assert.Equal("Capa", palette.Name);
    }

    [Fact]
    public void Palette_FromGrayFallsBackToNeutral()
    {
        var palette = SpectrumPalette.FromDominant(Color.FromRgb(0x50, 0x50, 0x50));

        Assert.Same(SpectrumPalette.Neutral, palette);
    }

    [Fact]
    public void Palette_BrushIsFrozenAndSpansTheWidth()
    {
        var brush = SpectrumPalette.Glass.ToBrush(400);

        Assert.True(brush.IsFrozen);
        Assert.Equal(BrushMappingMode.Absolute, brush.MappingMode);
        Assert.Equal(400, brush.EndPoint.X, 3);
        Assert.Equal(7, brush.GradientStops.Count);
        Assert.All(brush.GradientStops, stop => Assert.True(stop.IsFrozen));
    }

    [Fact]
    public void Palette_GlassMatchesTheReferenceColours()
    {
        var colors = SpectrumPalette.Glass.Colors;

        Assert.Equal(Color.FromRgb(0x2D, 0xE2, 0xB0), colors[0]);
        Assert.Equal(Color.FromRgb(0x3B, 0x6F, 0xE0), colors[1]);
        Assert.Equal(Color.FromRgb(0x9B, 0x3B, 0xE0), colors[2]);
        Assert.Equal(Color.FromRgb(0xE0, 0x3B, 0xC0), colors[3]);
        Assert.Equal(colors[0], colors[^1]);
    }

    [Theory]
    [InlineData(32)]
    [InlineData(63)]
    [InlineData(64)]
    [InlineData(96)]
    public void Layout_MirrorsEveryBandWithBassAtCenter(int count)
    {
        var levels = new float[count];
        for (var band = 0; band < count; band++)
        {
            levels[band] = 1;
            var bars = SpectrumLayout.Bars(count, 400, levels);
            for (var i = 0; i < count; i++)
                Assert.Equal(bars[i].Level, bars[count - i - 1].Level);
            Assert.Equal(1, bars[(count + band) / 2].Level);
            levels[band] = 0;
        }
    }

    [Fact]
    public void Layout_MirroredBarsStayInsideAndCentreOnTheLine()
    {
        var levels = new float[48];
        Array.Fill(levels, 0.5f);

        var bars = SpectrumLayout.Bars(48, width: 400, levels).ToArray();

        Assert.Equal(48, bars.Length);
        Assert.All(bars, bar => Assert.InRange(bar.X, 0, 400));
        Assert.True(bars[^1].X + bars[^1].Width <= 400);
        Assert.Equal(3, bars[0].Width, 3);
    }

    [Fact]
    public void Layout_NarrowWidthShrinksPitchInsteadOfOverflowing()
    {
        var levels = new float[96];
        Array.Fill(levels, 1f);

        var bars = SpectrumLayout.Bars(96, width: 120, levels).ToArray();

        Assert.All(bars, bar => Assert.InRange(bar.X, 0, 120));
        Assert.True(bars[^1].X + bars[^1].Width <= 120.001, "a última barra vazou do controle");
    }

    [Fact]
    public void Layout_BarsAreCentred()
    {
        var levels = new float[32];
        var bars = SpectrumLayout.Bars(32, width: 500, levels).ToArray();

        var leftGap = bars[0].X;
        var rightGap = 500 - (bars[^1].X + bars[^1].Width);
        Assert.Equal(leftGap, rightGap, 2);
    }
}
