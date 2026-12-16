using System;
using System.Windows;
using System.Windows.Media;

namespace GlassCloud.Services;

/// <summary>
/// Paleta do espectro: a única lista de cores do projeto. O preset da referência e as paletas
/// derivadas da capa são calculadas aqui; o gradiente congelado sai de <see cref="ToBrush"/>.
/// Cálculo puro (sem WPF além de <see cref="Color"/> e do brush), então dá para testar.
/// </summary>
public sealed class SpectrumPalette
{
    public static SpectrumPalette White { get; } = new("Branco", new[] { System.Windows.Media.Colors.White, System.Windows.Media.Colors.White });

    /// <summary>Preset verde-água → azul → roxo → rosa → azul → verde-água.</summary>
    public static SpectrumPalette Glass { get; } = new("Preset", new[]
    {
        Color.FromRgb(0x2D, 0xE2, 0xB0),
        Color.FromRgb(0x3B, 0x6F, 0xE0),
        Color.FromRgb(0x9B, 0x3B, 0xE0),
        Color.FromRgb(0xE0, 0x3B, 0xC0),
        Color.FromRgb(0x9B, 0x3B, 0xE0),
        Color.FromRgb(0x3B, 0x6F, 0xE0),
        Color.FromRgb(0x2D, 0xE2, 0xB0)
    });

    /// <summary>Paleta neutra, usada enquanto a cor da capa não foi calculada.</summary>
    public static SpectrumPalette Neutral { get; } = new("Neutra", new[]
    {
        Color.FromRgb(0xB8, 0xA5, 0xFF),
        Color.FromRgb(0x9A, 0x8B, 0xE0),
        Color.FromRgb(0x7C, 0x6F, 0xC4),
        Color.FromRgb(0xB8, 0xA5, 0xFF)
    });

    private readonly Color[] _colors;

    public SpectrumPalette(string name, IReadOnlyList<Color> colors)
    {
        if (colors.Count == 0)
        {
            throw new ArgumentException("Uma paleta precisa de ao menos uma cor.", nameof(colors));
        }

        Name = name;
        _colors = new Color[colors.Count];
        for (var index = 0; index < colors.Count; index++)
        {
            _colors[index] = colors[index];
        }
    }

    public string Name { get; }

    public IReadOnlyList<Color> Colors => _colors;

    public bool IsEquivalentTo(SpectrumPalette other)
    {
        if (_colors.Length != other._colors.Length)
        {
            return false;
        }

        for (var index = 0; index < _colors.Length; index++)
        {
            if (_colors[index] != other._colors[index])
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Gradiente horizontal em coordenadas absolutas (do controle inteiro), congelado.
    /// É o mesmo brush para todas as barras: por isso a cor "atravessa" o espectro em vez de
    /// cada barra ter o seu tom.
    /// </summary>
    public LinearGradientBrush ToBrush(double width)
    {
        var span = width > 0 ? width : 1;
        var brush = new LinearGradientBrush
        {
            StartPoint = new Point(0, 0),
            EndPoint = new Point(span, 0),
            MappingMode = BrushMappingMode.Absolute
        };

        for (var index = 0; index < _colors.Length; index++)
        {
            var offset = _colors.Length == 1 ? 0 : index / (double)(_colors.Length - 1);
            brush.GradientStops.Add(new GradientStop(_colors[index], offset));
        }

        brush.Freeze();
        return brush;
    }

    /// <summary>
    /// Monta um gradiente de 3 a 4 tons a partir da cor dominante: a cor, um análogo mais frio,
    /// um complemento e a cor de novo nas pontas. Cores muito dessaturadas (cinza) caem
    /// para a paleta neutra em vez de virar uma barra sem graça.
    /// </summary>
    public static SpectrumPalette FromDominant(Color dominant)
    {
        var hsv = ToHsv(dominant);
        if (hsv.Saturation < 0.12 || hsv.Value < 0.08)
        {
            return Neutral;
        }

        // Mantém saturação e brilho legíveis sobre o vidro escuro.
        var saturation = Math.Clamp(hsv.Saturation, 0.5, 0.9);
        var value = Math.Clamp(hsv.Value, 0.65, 1.0);
        var baseColor = FromHsv(hsv.Hue, saturation, value);
        var cool = FromHsv((hsv.Hue + 38) % 360, saturation * 0.92, value * 0.93);
        var complement = FromHsv((hsv.Hue + 168) % 360, saturation * 0.95, value);
        return new SpectrumPalette("Capa", new[] { baseColor, cool, complement, cool, baseColor });
    }

    public static Color FromHsv(double hue, double saturation, double value)
    {
        hue = ((hue % 360) + 360) % 360;
        saturation = Math.Clamp(saturation, 0, 1);
        value = Math.Clamp(value, 0, 1);
        var chroma = value * saturation;
        var segment = hue / 60;
        var x = chroma * (1 - Math.Abs(segment % 2 - 1));
        var (r, g, b) = segment switch
        {
            < 1 => (chroma, x, 0.0),
            < 2 => (x, chroma, 0.0),
            < 3 => (0.0, chroma, x),
            < 4 => (0.0, x, chroma),
            < 5 => (x, 0.0, chroma),
            _ => (chroma, 0.0, x)
        };

        var m = value - chroma;
        return Color.FromRgb(ToByte(r + m), ToByte(g + m), ToByte(b + m));
    }

    public static (double Hue, double Saturation, double Value) ToHsv(Color color)
    {
        var r = color.R / 255.0;
        var g = color.G / 255.0;
        var b = color.B / 255.0;
        var max = Math.Max(r, Math.Max(g, b));
        var min = Math.Min(r, Math.Min(g, b));
        var delta = max - min;
        double hue = 0;
        if (delta > 0)
        {
            if (max == r)
            {
                hue = 60 * ((g - b) / delta % 6);
            }
            else if (max == g)
            {
                hue = 60 * ((b - r) / delta + 2);
            }
            else
            {
                hue = 60 * ((r - g) / delta + 4);
            }
        }

        var saturation = max <= 0 ? 0 : delta / max;
        return (((hue % 360) + 360) % 360, saturation, max);
    }

    private static byte ToByte(double channel) => (byte)Math.Round(Math.Clamp(channel, 0, 1) * 255);
}
