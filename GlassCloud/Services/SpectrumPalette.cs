using System;
using System.Windows.Media;

namespace GlassCloud.Services;

/// <summary>
/// Paleta do espectro. As cores ficam num único lugar: o preset da referência e as
/// paletas derivadas da capa passam todas por aqui.
/// </summary>
public sealed class SpectrumPalette
{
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
        Color.FromRgb(0x9A, 0x8B, 0xE0),
        Color.FromRgb(0xB8, 0xA5, 0xFF)
    });

    public SpectrumPalette(string name, IReadOnlyList<Color> colors) : this(name, Freeze(colors))
    {
    }

    private SpectrumPalette(string name, (Color[] colors, GradientStopCollection stops) stops)
    {
        Name = name;
        Colors = stops.colors;
        Stops = stops.stops;
    }

    public string Name { get; }

    public Color[] Colors { get; }

    /// <summary>Stops do gradiente, já com as posições e congelados.</summary>
    public GradientStopCollection Stops { get; }

    public bool IsEquivalentTo(SpectrumPalette other) =>
        Colors.Length == other.Colors.Length && Array.TrueForAll(Colors, color => other.Colors.Contains(color));

    /// <summary>
    /// Monta um gradiente de 3 a 4 tons a partir da cor dominante: a cor, seu análogo
    /// mais frio, um complemento e a cor de novo nas pontas.
    /// </summary>
    public static SpectrumPalette FromDominant(Color dominant)
    {
        var hsv = ToHsv(dominant);

        // Mantém saturação e brilho legíveis sobre o vidro escuro.
        var saturation = Math.Clamp(hsv.s, 0.45, 0.85);
        var value = Math.Clamp(hsv.v, 0.62, 1.0);
        var baseColor = FromHsv(hsv.h, saturation, value);
        var cool = FromHsv((hsv.h + 40) % 360, saturation * 0.9, value * 0.92);
        var complement = FromHsv((hsv.h + 168) % 360, saturation, value);
        return new SpectrumPalette("Capa", new[] { baseColor, cool, complement, cool, baseColor });
    }

    private static (Color[] colors, GradientStopCollection stops) Freeze(IReadOnlyList<Color> colors)
    {
        var copy = new Color[colors.Count];
        var stops = new GradientStopCollection();
        for (var index = 0; index < colors.Count; index++)
        {
            copy[index] = colors[index];
            var brush = new SolidColorBrush(colors[index]);
            brush.Freeze();
            var offset = colors.Count == 1 ? 0 : index / (double)(colors.Count - 1);
            stops.Add(new GradientStop(colors[index], offset));
        }

        stops.Freeze();
        return (copy, stops);
    }

    public static Color FromHsv(double hue, double saturation, double value)
    {
        hue = ((hue % 360) + 360) % 360;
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

    private static byte ToByte(double channel) => (byte)Math.Round(Math.Clamp(channel, 0, 1) * 255);

    private static readonly Color White = Color.FromRgb(255, 255, 255);

    private static (double h, double s, double v) ToHsv(Color color)
    {
        var max = Math.Max(color.R, Math.Max(color.G, color.B)) / 255.0;
        var min = Math.Min(color.R, Math.Min(color.G, color.B)) / 255.0;
        var delta = max - min;
        double hue = 0;
        if (delta > 0)
        {
            if (max == color.R / 255.0)
            {
                hue = 60 * (((color.G - color.B) / 255.0) / delta % 6);
            }
            else if (max == color.G / 255.0)
            {
                hue = 60 * ((color.B - color.R) / 255.0 / delta + 2);
            }
            else
            {
                hue = 60 * ((color.R - color.G) / 255.0 / delta + 4);
            }
        }

        var saturation = max <= 0 ? 0 : delta / max;
        return (((hue % 360) + 360) % 360, saturation, max);
    }
}
