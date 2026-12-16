namespace GlassCloud.Services;

public sealed class SleepTimer(TimeProvider? clock = null)
{
    private readonly TimeProvider _clock = clock ?? TimeProvider.System;
    private long _start;
    private TimeSpan? _duration;

    public TimeSpan? Remaining => _duration - _clock.GetElapsedTime(_start);

    public void Start(TimeSpan duration)
    {
        _start = _clock.GetTimestamp();
        _duration = duration;
    }

    public void Cancel() => _duration = null;

    public bool TryExpire()
    {
        if (Remaining is not { } remaining || remaining > TimeSpan.Zero) return false;
        Cancel();
        return true;
    }
}
