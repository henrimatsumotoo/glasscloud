using System;
using System.Collections.Generic;
using System.Windows.Threading;

namespace GlassCloud.Services;

/// <summary>
/// Um único relógio dirige todas as molas da janela. O valor de uma trilha no instante t é
/// a soma de uma resposta ao degrau por mudança de alvo, por isso continua sendo função pura do tempo.
/// </summary>
public sealed class SpringAnimator : IDisposable
{
    private readonly List<SpringTrack> _tracks = new();
    private readonly List<Action<double>> _listeners = new();
    private readonly DispatcherTimer _clock;
    private readonly TimeProvider _time;
    private readonly long _origin;

    public SpringAnimator(DispatcherTimer? clock = null, TimeProvider? time = null)
    {
        _time = time ?? TimeProvider.System;
        _origin = _time.GetTimestamp();
        _clock = clock ?? new DispatcherTimer(DispatcherPriority.Render)
        {
            Interval = TimeSpan.FromMilliseconds(16)
        };
        _clock.Tick += (_, _) => Pulse();
    }

    public double Now => _time.GetElapsedTime(_origin).TotalSeconds;

    public SpringTrack Track(double durationSeconds = 0.34, double damping = Spring.DefaultDamping) =>
        new(this, Now, durationSeconds, damping);

    /// <summary>Chamado a cada quadro enquanto houver animação.</summary>
    public void Bind(Action<double> frame) => _listeners.Add(frame);

    public void Unbind(Action<double> frame) => _listeners.Remove(frame);

    /// <summary>Avança um quadro (o relógio chama isto a cada 16 ms).</summary>
    public void Pulse()
    {
        var now = Now;
        foreach (var track in _tracks.ToArray())
        {
            if (track.IsSettled(now))
            {
                _tracks.Remove(track);
            }
        }

        if (_tracks.Count == 0)
        {
            _clock.Stop();
            return;
        }

        foreach (var listener in _listeners.ToArray())
        {
            listener(now);
        }
    }

    internal void Register(SpringTrack track)
    {
        if (!_tracks.Contains(track))
        {
            _tracks.Add(track);
        }

        if (!_clock.IsEnabled)
        {
            _clock.Start();
        }
    }

    public void Dispose() => _clock.Stop();

    /// <summary>
    /// Uma trilha: alvo atual e as mudanças de alvo em curso. A base (valor fixado por Snap) e o
    /// alvo atingido em cada degrau são guardados separadamente, porque sobrescrever a base
    /// somaria as molas antigas com o valor errado.
    /// </summary>
    public sealed class SpringTrack
    {
        private readonly SpringAnimator _owner;
        private readonly double _duration;
        private readonly double _damping;
        private readonly List<Change> _changes = new();
        private double _anchor;

        internal SpringTrack(SpringAnimator owner, double start, double durationSeconds, double damping)
        {
            _owner = owner;
            _duration = durationSeconds;
            _damping = damping;
            _anchor = start;
            Target = start;
        }

        public double Target { get; private set; }

        public int PendingChanges => _changes.Count;

        public double Value => Evaluate(_owner.Now);

        /// <summary>Valor em t: base + soma de uma resposta ao degrau por mudança de alvo.</summary>
        public double Evaluate(double now)
        {
            var value = _anchor;
            foreach (var change in _changes)
            {
                value += (change.To - change.From) * Spring.Step(now - change.Start, _duration, _damping);
            }

            return value;
        }

        public bool IsSettled(double now)
        {
            foreach (var change in _changes)
            {
                if (now - change.Start < _duration)
                {
                    return false;
                }
            }

            return true;
        }

        public void SetTarget(double target)
        {
            if (Math.Abs(target - Target) < 0.0001)
            {
                return;
            }

            var now = _owner.Now;
            _changes.RemoveAll(change => now - change.Start >= _duration);

            // Continuidade: o novo degrau parte do valor atual, que já inclui os degraus anteriores.
            var from = Target;
            _changes.Add(new Change(from, target, now));
            Target = target;
            _owner.Register(this);
        }

        /// <summary>Define a base sem animar (inicialização).</summary>
        public void Snap(double value)
        {
            _anchor = value;
            _changes.Clear();
            Target = value;
        }

        private readonly record struct Change(double From, double To, double Start);
    }
}
