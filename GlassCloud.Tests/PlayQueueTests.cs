using GlassCloud.Models;

namespace GlassCloud.Tests;

public class PlayQueueTests
{
    private static PlayQueue CreateQueue(int count, int? seed = null)
    {
        var queue = new PlayQueue(random: seed is null ? null : new Random(seed.Value));
        for (var index = 0; index < count; index++)
        {
            queue.Add(new Track { Id = index.ToString(), Title = $"Faixa {index}" });
        }

        return queue;
    }

    [Fact]
    public void AdvancesAndStopsAtTheEndWithoutRepeat()
    {
        var queue = CreateQueue(3);
        queue.Select(0);

        Assert.Equal("Faixa 1", queue.Next()?.Title);
        Assert.Equal("Faixa 2", queue.Next()?.Title);
        Assert.Null(queue.Next());
        Assert.Equal(2, queue.CurrentIndex);
    }

    [Fact]
    public void WrapsAroundWithRepeatAll()
    {
        var queue = CreateQueue(3);
        queue.Repeat = RepeatMode.All;
        queue.Select(2);

        Assert.Equal("Faixa 0", queue.Next()?.Title);
        Assert.Equal(0, queue.CurrentIndex);
    }

    [Fact]
    public void RepeatOneOnlyRepeatsWhenTheTrackEnds()
    {
        var queue = CreateQueue(3);
        queue.Repeat = RepeatMode.One;
        queue.Select(1);
        var current = queue.Current;

        Assert.Same(current, queue.Next(fromFinish: true));
        Assert.Equal(1, queue.CurrentIndex);
        Assert.Equal("Faixa 2", queue.Next()?.Title);
    }

    [Fact]
    public void PreviousGoesBackAndHonoursRepeatAll()
    {
        var queue = CreateQueue(3);
        queue.Select(1);

        Assert.Equal("Faixa 0", queue.Previous()?.Title);
        Assert.Null(queue.Previous());

        queue.Repeat = RepeatMode.All;
        queue.Select(0);
        Assert.Equal("Faixa 2", queue.Previous()?.Title);
    }

    [Fact]
    public void ShuffleVisitsEveryTrackExactlyOnce()
    {
        var queue = CreateQueue(6, seed: 7);
        queue.Shuffle = true;
        queue.Select(0);

        var seen = new List<string> { queue.Current!.Id };
        while (queue.Next() is { } next)
        {
            seen.Add(next.Id);
        }

        Assert.Equal(6, seen.Count);
        Assert.Equal(6, seen.Distinct().Count());
    }

    [Fact]
    public void ShuffleKeepsPlayingWithRepeatAll()
    {
        var queue = CreateQueue(4, seed: 3);
        queue.Shuffle = true;
        queue.Repeat = RepeatMode.All;
        queue.Select(0);

        for (var index = 0; index < 12; index++)
        {
            Assert.NotNull(queue.Next());
        }
    }

    [Fact]
    public void RemoveShiftsTheCurrentTrack()
    {
        var queue = CreateQueue(3);
        var track = queue.Select(1);

        Assert.True(queue.RemoveAt(0));
        Assert.Equal(0, queue.CurrentIndex);
        Assert.Same(track, queue.Current);
    }

    [Fact]
    public void MoveKeepsTheCurrentTrack()
    {
        var queue = CreateQueue(3);
        var track = queue.Select(1);

        Assert.True(queue.Move(1, 2));
        Assert.Same(track, queue.Current);
        Assert.Equal(2, queue.CurrentIndex);
    }

    [Fact]
    public void ClearResetsEverything()
    {
        var queue = CreateQueue(2);
        queue.Select(1);

        queue.Clear();

        Assert.True(queue.IsEmpty);
        Assert.Null(queue.Current);
        Assert.Equal(-1, queue.CurrentIndex);
    }
}
