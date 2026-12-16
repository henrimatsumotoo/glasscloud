using System;
using System.Collections.Generic;
using System.Windows.Media;

namespace GlassCloud.Services;

/// <summary>
/// Um único relógio dirige todas as molas da janela. O valor de uma trilha no instante t é
/// a soma de uma resposta ao degrau por mudança de alvo, por isso continua sendo função pura do tempo.
/// </summary>
public sealed class SpringAnimator : IDisposable
{
    private readonly List<SpringTrack> _tracks = new();
    private Action<double>? _listeners;
    private readonly TimeProvider _time;
    private readonly long _origin;
    private bool _rendering;
    private TimeSpan _lastFrame = TimeSpan.MinValue;

    public SpringAnimator(TimeProvider? time = null)
    {
        _time = time ?? TimeProvider.System;
        _origin = _time.GetTimestamp();
    }

    private void OnRendering(object? sender, EventArgs e)
    {
        var frame = ((RenderingEventArgs)e).RenderingTime;
        if (frame == _lastFrame) return;
        _lastFrame = frame;
        Pulse();
    }

    public double Now => _time.GetElapsedTime(_origin).TotalSeconds;

    public SpringTrack Track(double durationSeconds = 0.34, double damping = Spring.DefaultDamping) =>
        new(this, 0, durationSeconds, damping);

    /// <summary>Chamado a cada quadro enquanto houver animação.</summary>
    public void Bind(Action<double> frame) => _listeners += frame;

    public void Unbind(Action<double> frame) => _listeners -= frame;

    public void Pulse()
    {
        var now = Now;
        for (int i = _tracks.Count - 1; i >= 0; --i)
            if (_tracks[i].IsSettled(now)) _tracks.RemoveAt(i);

        // Entrega o valor final antes de desligar a inscrição no compositor.
        _listeners?.Invoke(now);
        if (_tracks.Count == 0) StopRendering();
    }

    internal void Register(SpringTrack track)
    {
        if (!_tracks.Contains(track)) _tracks.Add(track);
        if (!_rendering && _time == TimeProvider.System)
        {
            _rendering = true;
            CompositionTarget.Rendering += OnRendering;
        }
    }

    private void StopRendering()
    {
        if (!_rendering) return;
        CompositionTarget.Rendering -= OnRendering;
        _rendering = false;
    }

    public void Dispose() => StopRendering();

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
            // Incorpora os degraus concluídos antes de descartar seu histórico.
            while (_changes.Count > 0 && now - _changes[0].Start >= _duration)
            {
                _anchor += _changes[0].To - _changes[0].From;
                _changes.RemoveAt(0);
            }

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
