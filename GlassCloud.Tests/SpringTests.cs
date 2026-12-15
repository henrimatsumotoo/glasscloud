using GlassCloud.Services;

namespace GlassCloud.Tests;

public sealed class SpringTests
{
    [Fact]
    public void Step_StartsAtZeroAndEndsAtOne()
    {
        Assert.Equal(0, Spring.Step(0, 0.4));
        Assert.Equal(0, Spring.Step(-1, 0.4));
        Assert.Equal(1, Spring.Step(0.4, 0.4));
        Assert.Equal(1, Spring.Step(5, 0.4));
    }

    [Fact]
    public void Step_OvershootsOnceThenDecaysWithoutRising()
    {
        const double duration = 0.4;
        var peak = 0.0;
        var peakAt = 0.0;
        for (var t = 0.0; t <= duration; t += 0.001)
        {
            var value = Spring.Step(t, duration);
            if (value > peak)
            {
                peak = value;
                peakAt = t;
            }
        }

        Assert.True(peak > 1.0, "a mola deve passar do alvo");
        Assert.True(peak < 1.10, $"overshoot exagerado: {peak}");

        // Depois do pico o valor só cai até chegar exatamente em 1.
        var previous = peak;
        for (var t = peakAt + 0.001; t <= duration; t += 0.001)
        {
            var value = Spring.Step(t, duration);
            Assert.True(value <= previous + 0.0001, "depois do pico não pode voltar a subir (sem bounce)");
            previous = value;
        }
    }

    [Fact]
    public void Step_IsPureInTime()
    {
        Assert.Equal(Spring.Step(0.13, 0.5, 0.7), Spring.Step(0.13, 0.5, 0.7));
        Assert.Equal(Spring.Step(0.31, 0.5, 0.8), Spring.Step(0.31, 0.5, 0.8));
    }

    [Fact]
    public void Step_ClampsDurations()
    {
        Assert.Equal(Spring.Step(0.5, Spring.MaxDurationSeconds), Spring.Step(0.5, 50));
        Assert.Equal(Spring.Step(0.5, Spring.MinDurationSeconds), Spring.Step(0.5, 0.0001));
    }
}
