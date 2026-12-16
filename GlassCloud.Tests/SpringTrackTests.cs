using GlassCloud.Services;

namespace GlassCloud.Tests;

public sealed class SpringTrackTests
{
    private sealed class ManualClock : TimeProvider
    {
        private long _ticks;

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override long GetTimestamp() => _ticks;

        public void Advance(double seconds) => _ticks += (long)(seconds * TimeSpan.TicksPerSecond);
    }

    [Fact]
    public void Pulse_AllowsOneListenerToUnsubscribeWithoutSkippingOtherFrames()
    {
        var clock = new ManualClock();
        using var animator = new SpringAnimator(clock);
        var track = animator.Track(.4);
        int calls = 0;
        double finalValue = -1;
        void Once(double now)
        {
            calls++;
            animator.Unbind(Once);
        }
        animator.Bind(Once);
        animator.Bind(now => finalValue = track.Evaluate(now));
        track.SetTarget(1);
        clock.Advance(.1);
        animator.Pulse();
        Assert.InRange(finalValue, .01, .99);
        clock.Advance(.4);
        animator.Pulse();
        Assert.Equal(1, calls);
        Assert.Equal(1, finalValue);
    }

    [Fact]
    public void Track_RetainsSettledPositionWhenReversing()
    {
        var clock = new ManualClock();
        using var animator = new SpringAnimator(time: clock);
        clock.Advance(1);
        var track = animator.Track(.32);
        Assert.Equal(0, track.Value);
        var lastFrame = -1d;
        animator.Bind(now => lastFrame = track.Evaluate(now));
        track.SetTarget(1);
        clock.Advance(.5);
        animator.Pulse();
        Assert.Equal(1, lastFrame);
        track.SetTarget(0);
        Assert.Equal(1, track.Value);
        clock.Advance(.5);
        animator.Pulse();
        Assert.Equal(0, lastFrame);
    }

    [Fact]
    public void Track_EvaluatesAsPureFunctionOfTime()
    {
        using var animator = new SpringAnimator(time: new ManualClock());
        var track = animator.Track(0.4);
        track.SetTarget(1);

        Assert.Equal(track.Evaluate(0.15), track.Evaluate(0.15));
        Assert.True(track.Evaluate(0.15) is > 0 and < 1.2);
    }

    [Fact]
    public void Track_ReachesTargetAndSettles()
    {
        using var animator = new SpringAnimator(time: new ManualClock());
        var track = animator.Track(0.4);
        track.SetTarget(1);

        Assert.Equal(1, track.Evaluate(0.4), 6);
        Assert.True(track.IsSettled(0.4));
        Assert.False(track.IsSettled(0.1));
    }

    [Fact]
    public void Track_InterruptingKeepsContinuity()
    {
        var clock = new ManualClock();
        using var animator = new SpringAnimator(time: clock);
        var track = animator.Track(0.4);
        track.SetTarget(1);

        clock.Advance(0.12);
        var beforeChange = track.Value;
        track.SetTarget(0);
        Assert.Equal(beforeChange, track.Value, 6);

        Assert.Equal(0, track.Evaluate(0.12 + 2.0), 6);
    }

    [Fact]
    public void Track_IsTheSumOfOneSpringPerChange()
    {
        var clock = new ManualClock();
        using var animator = new SpringAnimator(time: clock);
        var track = animator.Track(0.4);
        track.SetTarget(1);
        clock.Advance(0.12);
        track.SetTarget(3);

        Assert.Equal(2, track.PendingChanges);

        // O degrau de 1 continua correndo (de 0 para 1), somado ao degrau de 2 que começou em t = 0.12 (de 1 para 3).
        var expected = Spring.Step(0.3, 0.4) + 2 * Spring.Step(0.18, 0.4);
        Assert.Equal(expected, track.Evaluate(0.3), 6);
        Assert.Equal(3, track.Evaluate(2.0), 6);
    }

    [Fact]
    public void Track_SnapJumpsWithoutAnimation()
    {
        using var animator = new SpringAnimator(time: new ManualClock());
        var track = animator.Track(0.4);
        track.Snap(0.7);

        Assert.Equal(0.7, track.Value);
        track.SetTarget(1);
        Assert.Equal(0.7, track.Value);
    }
}
