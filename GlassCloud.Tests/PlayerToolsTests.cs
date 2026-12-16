using GlassCloud.Services;
using GlassCloud.Models;

namespace GlassCloud.Tests;

public class PlayerToolsTests
{
    private sealed class Clock : TimeProvider
    {
        public long Seconds { get; set; }
        public override long TimestampFrequency => 1;
        public override long GetTimestamp() => Seconds;
    }

    [Theory]
    [InlineData(15)]
    [InlineData(30)]
    [InlineData(45)]
    [InlineData(60)]
    public void TimerExpiresOnce(int minutes)
    {
        var clock = new Clock();
        var timer = new SleepTimer(clock);
        timer.Start(TimeSpan.FromMinutes(minutes));
        clock.Seconds = minutes * 60 - 1;
        Assert.Equal(TimeSpan.FromSeconds(1), timer.Remaining);
        Assert.False(timer.TryExpire());
        clock.Seconds++;
        Assert.True(timer.TryExpire());
        Assert.False(timer.TryExpire());
        Assert.Null(timer.Remaining);
    }

    [Fact]
    public void TimerCanBeReplacedAndCanceled()
    {
        var clock = new Clock();
        var timer = new SleepTimer(clock);
        timer.Start(TimeSpan.FromMinutes(15));
        clock.Seconds = 890;
        timer.Start(TimeSpan.FromMinutes(30));
        clock.Seconds = 900;
        Assert.False(timer.TryExpire());
        Assert.Equal(TimeSpan.FromSeconds(1790), timer.Remaining);
        timer.Cancel();
        clock.Seconds = 4000;
        Assert.False(timer.TryExpire());
    }

    [Theory]
    [InlineData(0, "0:00")]
    [InlineData(59990, "1:00")]
    [InlineData(3662000, "1:01:02")]
    public void DurationIncludesHoursWhenNeeded(long ms, string label) =>
        Assert.Equal(label, Track.FormatDuration(ms));
}
