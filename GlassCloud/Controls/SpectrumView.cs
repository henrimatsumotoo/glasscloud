using System;
using System.Windows;
using System.Windows.Media;
using GlassCloud.Services;

namespace GlassCloud.Controls;

/// <summary>
/// Espectro de barras: um único <see cref="FrameworkElement"/> desenhado em <see cref="OnRender"/>.
/// Nada de um retângulo por barra, então 96 barras custam poucos traços por quadro.
/// </summary>
public sealed class SpectrumView : FrameworkElement
{
    public static readonly DependencyProperty BarCountProperty = DependencyProperty.Register(
        nameof(BarCount), typeof(int), typeof(SpectrumView),
        new FrameworkPropertyMetadata(64, FrameworkPropertyMetadataOptions.AffectsRender, OnBarCountChanged));

    public static readonly DependencyProperty SpectrumSourceProperty = DependencyProperty.Register(
        nameof(SpectrumSource), typeof(ISpectrumSource), typeof(SpectrumView),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, OnSourceChanged));

    public static readonly DependencyProperty PaletteProperty = DependencyProperty.Register(
        nameof(Palette), typeof(SpectrumPalette), typeof(SpectrumView),
        new FrameworkPropertyMetadata(SpectrumPalette.Glass, FrameworkPropertyMetadataOptions.AffectsRender, OnPaletteChanged));

    public static readonly DependencyProperty IsActiveProperty = DependencyProperty.Register(
        nameof(IsActive), typeof(bool), typeof(SpectrumView),
        new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.AffectsRender, OnActiveChanged));

    private readonly float[] _levels = new float[SpectrumSmoother.MaxBars];
    private readonly SpectrumSmoother _smoother = new();
    private double _time;
    private bool _subscribed;

    public SpectrumView()
    {
        Loaded += (_, _) => RequestFramesIfActive();
        Unloaded += (_, _) => ReleaseFrames();
    }

    public int BarCount
    {
        get => (int)GetValue(BarCountProperty);
        set => SetValue(BarCountProperty, Math.Clamp(value, SpectrumSmoother.MinBars, SpectrumSmoother.MaxBars));
    }

    public ISpectrumSource? SpectrumSource
    {
        get => (ISpectrumSource?)GetValue(SpectrumSourceProperty);
        set => SetValue(SpectrumSourceProperty, value);
    }

    public SpectrumPalette Palette
    {
        get => (SpectrumPalette)GetValue(PaletteProperty);
        set => SetValue(PaletteProperty, value);
    }

    /// <summary>Desligado pelo Settings: sem quadro nenhum, só o desenho parado.</summary>
    public bool IsActive
    {
        get => (bool)GetValue(IsActiveProperty);
        set => SetValue(IsActiveProperty, value);
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        var width = ActualWidth;
        var height = ActualHeight;
        if (width <= 0 || height <= 0)
        {
            return;
        }

        var count = Math.Clamp(BarCount, SpectrumSmoother.MinBars, SpectrumSmoother.MaxBars);
        if (SpectrumSource is null)
        {
            // Fase 1: ainda sem fonte, desenha amostras falsas para conferir o traço.
            DrawBars(drawingContext, SpectrumLayout.Samples(count, width, _time), height);
            return;
        }

        var levels = _levels.AsSpan(0, count);
        DrawBars(drawingContext, SpectrumLayout.Bars(count, width, levels, _time), height);
    }

    private void DrawBars(DrawingContext drawingContext, Span<SpectrumBar> bars, double height)
    {
        if (bars.Length == 0)
        {
            return;
        }

        // Um único gradiente horizontal, congelado, reaproveitado enquanto o tamanho não mudar.
        var brush = SpectrumBrushCache.Get(ActualWidth, Palette);
        var centerY = Math.Floor(height / 2);
        var half = Math.Max(1.0, height / 2 - 3);
        for (var index = 0; index < bars.Length; index++)
        {
            var bar = bars[index];
            var barHeight = Math.Max(SpectrumLayout.MinimumBarHeight, bar.Level * half);
            var radius = bar.Width / 2;            var rect = new Rect(bar.X, centerY - barHeight, bar.Width, barHeight * 2);
            if (radius > 0.4)
            {
                drawingContext.DrawRoundedRectangle(brush, null, rect, radius, radius);
            }
            else
            {
                drawingContext.DrawRectangle(brush, null, rect);
            }
        }
    }

    private void RequestFramesIfActive()
    {
        if (!IsActive || !IsLoaded || _subscribed)
        {
            return;
        }

        _subscribed = true;
        CompositionTarget.Rendering += OnRendering;
    }

    private void ReleaseFrames()
    {
        if (!_subscribed)
        {
            return;
        }

        _subscribed = false;
        CompositionTarget.Rendering -= OnRendering;
    }

    private void OnRendering(object? sender, EventArgs e)
    {
        var source = SpectrumSource;
        var count = Math.Clamp(BarCount, SpectrumSmoother.MinBars, SpectrumSmoother.MaxBars);

        // Sem fonte (fase 1) usa amostras com fase por barra; nunca há quadro vazio.
        if (!IsActive || !IsLoaded || source is null)
        {
            _time += 1.0 / 60;
            InvalidateVisual();
            return;
        }

        _time += 1.0 / 60;
        if (!source.IsActive)
        {
            ReleaseFrames();
            _smoother.Relax(_levels.AsSpan(0, count), 1.0 / 60);
            InvalidateVisual();
            return;
        }

        source.GetBands(_levels.AsSpan(0, count));
        _smoother.Apply(_levels.AsSpan(0, count), 1.0 / 60);
        InvalidateVisual();
    }

    private static void OnBarCountChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) =>
        ((SpectrumView)d).InvalidateVisual();

    private static void OnPaletteChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) =>
        ((SpectrumView)d).InvalidateVisual();

    private static void OnSourceChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var view = (SpectrumView)d;
        view._smoother.Reset();
        Array.Clear(view._levels);
        view.RequestFramesIfActive();
        view.InvalidateVisual();
    }

    private static void OnActiveChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var view = (SpectrumView)d;
        if ((bool)e.NewValue)
        {
            view.RequestFramesIfActive();
        }
        else
        {
            view.ReleaseFrames();
        }

        view.InvalidateVisual();
    }
}
