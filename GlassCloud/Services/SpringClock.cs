using System.Windows.Threading;
using GlassCloud.Services;

namespace GlassCloud.Services;

/// <summary>
/// Uma instância por janela: o relógio de quadro que anda todas as molas dos botões.
/// </summary>
public sealed class SpringClock : IDisposable
{
    private readonly SpringAnimator _animator;

    public SpringClock()
    {
        var timer = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(16) };
        _animator = new SpringAnimator(timer);
    }

    public SpringAnimator Animator => _animator;

    public SpringAnimator.SpringTrack Track(double durationSeconds = 0.34, double damping = Spring.DefaultDamping) =>
        _animator.Track(durationSeconds, damping);

    public void Bind(Action<double> frame) => _animator.Bind(frame);

    public void Unbind(Action<double> frame) => _animator.Unbind(frame);

    public void Dispose() => _animator.Dispose();
}
