using System.Diagnostics;
using NAudio.Wave;

namespace GlassCloud.Services;

public sealed class LocalPlayer : IDisposable
{
    private readonly AudioFileReader _audio;
    private WaveOutEvent? _output;
    private readonly Stopwatch _elapsed = new();
    private double _startMs;

    public LocalPlayer(string path) => _audio = new AudioFileReader(path);

    public event Action<Exception?>? Ended;
    public double DurationMs => _audio.TotalTime.TotalMilliseconds;
    public double PositionMs => Math.Min(DurationMs, _startMs + _elapsed.Elapsed.TotalMilliseconds);
    public double Volume { set => _audio.Volume = (float)Math.Clamp(value, 0, 1); }

    public void Play()
    {
        if (PositionMs >= DurationMs) Seek(0);
        if (_output is null)
        {
            _output = new WaveOutEvent { DesiredLatency = 100 };
            _output.Init(_audio);
            _output.PlaybackStopped += Stopped;
        }
        _output.Play();
        _elapsed.Start();
    }

    public void Pause()
    {
        _output?.Pause();
        _elapsed.Stop();
    }

    public void Seek(double positionMs)
    {
        var resume = _elapsed.IsRunning;
        // Descarta os buffers pendentes para não ouvir o trecho anterior após a busca.
        ReleaseOutput();
        _elapsed.Reset();
        _startMs = Math.Clamp(positionMs, 0, DurationMs);
        _audio.CurrentTime = TimeSpan.FromMilliseconds(_startMs);
        if (resume && _startMs < DurationMs) Play();
        else if (resume) Ended?.Invoke(null);
    }

    private void Stopped(object? sender, StoppedEventArgs e)
    {
        if (sender != _output) return;
        _elapsed.Stop();
        if (e.Exception is null) _startMs = DurationMs;
        _elapsed.Reset();
        Ended?.Invoke(e.Exception);
    }

    private void ReleaseOutput()
    {
        if (_output is null) return;
        _output.PlaybackStopped -= Stopped;
        _output.Dispose();
        _output = null;
    }

    public void Dispose()
    {
        ReleaseOutput();
        _audio.Dispose();
    }
}
