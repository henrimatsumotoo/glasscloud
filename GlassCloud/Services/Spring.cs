using System;

namespace GlassCloud.Services;

/// <summary>
/// Resposta ao degrau de uma mola sub-amortecida, em forma fechada:
/// f(t) = 1 - e^(-d w t) [cos(w t) + (d / sqrt(1 - d²)) sen(w t)],
/// com w = pi / (duração * sqrt(1 - d²)).
/// Para o amortecimento padrão (0.85) o primeiro pico fica ~7.7% acima do alvo; nunca há
/// segundo pico (sem bounce). É função pura do tempo: o mesmo instante dá sempre o mesmo valor.
/// </summary>
public static class Spring
{
    public const double MinDurationSeconds = 0.12;
    public const double MaxDurationSeconds = 1.2;
    public const double DefaultDamping = 0.85;

    public static double Step(double t, double durationSeconds, double damping = DefaultDamping)
    {
        if (t <= 0)
        {
            return 0;
        }

        var duration = Math.Clamp(durationSeconds, MinDurationSeconds, MaxDurationSeconds);
        if (t >= duration)
        {
            return 1;
        }

        var d = Math.Clamp(damping, 0.4, 0.95);
        var root = Math.Sqrt(1 - d * d);
        var angular = Math.PI / (duration * root);
        return 1 - Math.Exp(-d * angular * t) * (Math.Cos(angular * t) + d / root * Math.Sin(angular * t));
    }
}
