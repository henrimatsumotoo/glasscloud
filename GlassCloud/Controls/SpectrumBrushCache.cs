using System;
using System.Windows;
using System.Windows.Media;
using GlassCloud.Services;

namespace GlassCloud.Controls;

/// <summary>
/// Guarda o pincel do gradiente por tamanho e paleta: em coordenadas absolutas, então o
/// gradiente atravessa o conjunto uma única vez e nunca se repete entre barras.
/// </summary>
internal static class SpectrumBrushCache
{
    private static double _width;
    private static SpectrumPalette? _palette;
    private static LinearGradientBrush? _brush;

    public static Brush Get(double width, SpectrumPalette palette)
    {
        if (palette == SpectrumPalette.White) return Brushes.White;
        width = Math.Max(1, width);
        if (_brush is not null && Math.Abs(_width - width) < 0.5 && _palette == palette)
        {
            return _brush;
        }

        _width = width;
        _palette = palette;
        _brush = palette.ToBrush(width);
        return _brush;
    }
}
