using System;
using System.Windows;
using System.Windows.Media;
using GlassCloud.Services;

namespace GlassCloud.Controls;

/// <summary>
/// Espectro de barras: um único <see cref="FrameworkElement"/> desenhado em <see cref="OnRender"/>.
/// Nada de um retângulo por barra, então 96 barras custam poucos traços por quadro.
/// A view só conhece <see cref="ISpectrumSource"/>.
/// </summary>
public sealed class SpectrumView : FrameworkElement
{
    /// <summary>Taxa de quadros do espectro; acima disso o ganho visual é nulo e o custo sobe.</summary>
    public const double FrameRate = 60;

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
    private long _lastTick;
    private bool _attached;

    public SpectrumView()
    {
        IsVisibleChanged += (_, _) => UpdateClock();
        Loaded += (_, _) => UpdateClock();
        Unloaded += (_, _) => Detach();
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

    /// <summary>Verdadeiro enquanto o relógio de quadros está inscrito no render.</summary>
    public bool IsAnimating => _attached;

    /// <summary>Muda quando o espectro começa ou para de animar (útil para medir custo).</summary>
    public event EventHandler? AnimatingChanged;

    protected override void OnRender(DrawingContext drawingContext)
    {
        var width = ActualWidth;
        var height = ActualHeight;
        if (width <= 0 || height <= 0)
        {
            return;
        }

        var count = BarCount;
        DrawBars(drawingContext, SpectrumLayout.Bars(count, width, _levels.AsSpan(0, count)), height);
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
            var radius = bar.Width / 2;
            var rect = new Rect(bar.X, centerY - barHeight, bar.Width, barHeight * 2);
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

    /// <summary>
    /// Inscrito só quando há motivo para animar: view ligada, carregada, visível e com fonte ativa.
    /// Minimizar a janela fecha a torneira sem mexer no desenho; tocar de novo chama <see cref="Wake"/>.
    /// </summary>
    private void UpdateClock()
    {
        var source = SpectrumSource;
        if (IsActive && IsLoaded && IsVisible && (source is null || source.IsActive))
        {
            if (!_attached)
            {
                _lastTick = Environment.TickCount64;
                _attached = true;
                CompositionTarget.Rendering += OnRendering;
                AnimatingChanged?.Invoke(this, EventArgs.Empty);
            }

            return;
        }

        Detach();
    }

    private void Detach()
    {
        if (!_attached)
        {
            return;
        }

        _attached = false;
        CompositionTarget.Rendering -= OnRendering;
        AnimatingChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// Um quadro de verdade. A view só acorda quando <see cref="UpdateClock"/> foi chamado e a
    /// fonte voltou a estar ativa; a fonte avisa por aqui.
    /// </summary>
    public void Wake() => UpdateClock();

    private void OnRendering(object? sender, EventArgs e)
    {
        var source = SpectrumSource;

        var now = Environment.TickCount64;
        var seconds = Math.Clamp((now - _lastTick) / 1000.0, 1e-3, 0.25);
        if (seconds < 1.0 / FrameRate - 1e-4)
        {
            return;
        }

        _lastTick = now;
        var levels = _levels.AsSpan(0, BarCount);

        if (source is not null && source.IsActive)
        {
            source.GetBands(levels);
            _smoother.Apply(levels, seconds);
            InvalidateVisual();
            return;
        }

        // Sem áudio: as barras descem ao mínimo e o desenho para de ser redesenhado.
        // A fonte nula é o modo estático: também desce e para.
        _smoother.Relax(levels, seconds);
        InvalidateVisual();
        if (_smoother.IsSilent(levels))
        {
            Detach();
        }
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
        view.UpdateClock();
        view.InvalidateVisual();
    }

    private static void OnActiveChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var view = (SpectrumView)d;
        view.UpdateClock();
        view.InvalidateVisual();
    }
}
