using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

using TrackMotion = GlassCloud.Services.SpringAnimator.SpringTrack;

namespace GlassCloud;

public partial class MainWindow
{
    private TrackMotion _fold = null!, _stretch = null!, _rail = null!, _pauseMorph = null!;
    private TrackMotion _tabFast = null!, _tabSlow = null!, _toolReveal = null!;
    private bool _island, _volumeMode;
    private TrackMotion _entry = null!;
    private double _previousMorph = -1;
    private bool _layoutAnimating;

    private void InitializePlayerMotion()
    {
        var clock = _motionClock;
        _entry = clock.Track(.38, .8);
        _fold = clock.Track(.38, .84);
        _stretch = clock.Track(.3);
        _rail = clock.Track(.28);
        _pauseMorph = clock.Track(.28);
        _tabFast = clock.Track(.26);
        _tabSlow = clock.Track(.43);
        _toolReveal = clock.Track(.25);
        PopSurface.MouseEnter += (_, _) => _toolReveal.SetTarget(1);
        PopSurface.MouseLeave += (_, _) => _toolReveal.SetTarget(0);
        PopSurface.IsKeyboardFocusWithinChanged += (_, _) =>
        {
            if (Keyboard.FocusedElement is Button button && button != PopPlay && !_island)
                _toolReveal.SetTarget(1);
        };
        DrawPlayShape(0);
        clock.Bind(now =>
        {
            DrawPlayShape(_pauseMorph.Evaluate(now));
            DrawTabs(now);
            if (_compact || PopSurface.IsVisible) UpdatePopout(now);
        });
    }

    private void TabHost_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (_tabFast is not null) DrawTabs(_motionClock.Animator.Now);
    }

    private void DrawTabs(double now)
    {
        double a = Math.Clamp(_tabFast.Evaluate(now), 0, 1), b = Math.Clamp(_tabSlow.Evaluate(now), 0, 1);
        var half = TabHost.ActualWidth / 2;
        TabOffset.X = Math.Min(a, b) * half;
        TabPill.Width = (1 + Math.Abs(a - b)) * half;
    }

    private void Pop_Drag(object sender, MouseButtonEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed) return;
        if (e.ClickCount == 2) IslandButton_Click(sender, e);
        else if (!_layoutAnimating)
        {
            DragMove();
        }
        e.Handled = true;
    }

    private void IslandCover_Enter(object sender, MouseEventArgs e)
    {
        if (_island && _fold.IsSettled(_motionClock.Animator.Now))
            IslandButton_Click(sender, e);
    }

    private void IslandButton_Click(object sender, RoutedEventArgs e)
    {
        if (PopRail.IsMouseCaptured) PopRail.ReleaseMouseCapture();
        SleepMenu.IsOpen = false;
        _island = !_island;
        UpdateProgressClock();
        // Ao expandir, reserve a área antes do primeiro quadro.
        if (!_island && Width < 528)
        {
            SetPopoutBounds(528, 344);
            WindowSurface.UpdateLayout();
        }
        _layoutAnimating = true;
        _fold.SetTarget(_island ? 1 : 0);
    }

    private void ApplyPopoutLayout(double entry, double fold)
    {
        var width = Math.Max(1, WindowSurface.ActualWidth);
        var height = Math.Max(1, WindowSurface.ActualHeight);
        PopSurface.Width = width + (504 - 202 * fold - width) * entry;
        PopSurface.Height = height + (320 - 252 * fold - height) * entry;
        PopSurface.CornerRadius = new CornerRadius(28 + (13 - 7 * fold) * entry);

        // O fundo preto cobre a biblioteca antes que ela desapareça.
        LibraryScale.ScaleX = PopSurface.Width / width;
        LibraryScale.ScaleY = PopSurface.Height / height;
        PopSurface.Opacity = EaseRange(entry, .06, .53);
        AcrylicFallback.Opacity = 1 - EaseRange(entry, .53, .68);
        PopScale.ScaleX = PopScale.ScaleY = 1 + (1 - entry) * .42;
        var content = EaseRange(entry, .24, .84);
        var island = EaseRange(fold, .34, .66);
        PopFit.Opacity = content * (1 - island);
        IslandBody.Opacity = content * island;
        PopFit.IsHitTestVisible = island < .5;
        IslandBody.IsHitTestVisible = island >= .5;
        PopFit.Visibility = PopFit.Opacity > 0 ? Visibility.Visible : Visibility.Collapsed;
        IslandBody.Visibility = IslandBody.Opacity > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void UpdatePopout(double now)
    {
        if (_layoutAnimating)
        {
            var fold = Math.Clamp(_fold.Evaluate(now), 0, 1);
            var entry = Math.Clamp(_entry.Evaluate(now), 0, 1);
            ApplyPopoutLayout(entry, fold);
            if (_entry.IsSettled(now) && _fold.IsSettled(now))
            {
                _layoutAnimating = false;
                if (_compact)
                {
                    AcrylicFallback.Visibility = Visibility.Collapsed;
                    if (WindowState == WindowState.Maximized) WindowState = WindowState.Normal;
                    SetPopoutBounds(PopSurface.Width + 24, PopSurface.Height + 24);
                }
                else
                {
                    PopSurface.Visibility = Visibility.Collapsed;
                    PlayerChrome.ResizeBorderThickness = new Thickness(7);
                    if (Keyboard.FocusedElement == null) CompactButton.Focus();
                }
            }
        }

        var hover = Math.Clamp(_toolReveal.Evaluate(now), 0, 1);
        Reveal(PopTools, hover);
        Reveal(IslandButton, hover);
        Reveal(PopHeart, hover);
        Reveal(PopVolume, _volumeMode ? 1 : hover);
        var transition = Math.Clamp(_rail.Evaluate(now), 0, 1);
        RailScale.ScaleX = 1 + _stretch.Evaluate(now);
        RailTrack.Height = RailFill.Height = 6 + 4 * transition;
        RailThumb.Width = RailThumb.Height = PopRail.IsMouseCaptured ? 16 : 10 + 3 * transition;
        RailThumb.Margin = new Thickness(-RailThumb.Width / 2, 0, 0, 0);
    }

    private static void Reveal(UIElement element, double opacity)
    {
        element.Opacity = opacity;
        element.IsHitTestVisible = opacity > .05;
    }

    private static double EaseRange(double value, double start, double end)
    {
        var t = Math.Clamp((value - start) / (end - start), 0, 1);
        return t * t * (3 - 2 * t);
    }

    // A janela nativa permanece estável durante o movimento do conteúdo.
    private void SetPopoutBounds(double width, double height)
    {
        Width = width;
        Height = height;
    }

    private void DrawPlayShape(double t)
    {
        if (t == _previousMorph) return;
        _previousMorph = t;
        var shape = new StreamGeometry();
        using (var g = shape.Open())
        {
            var inner = 11.5 - 4.5 * t;
            g.BeginFigure(new Point(0,0), true, true);
            g.LineTo(new Point(inner, 6.5 * (1-t)), true, false);
            g.LineTo(new Point(inner, 26 - 6.5 * (1-t)), true, false);
            g.LineTo(new Point(0,26), true, false);
            g.BeginFigure(new Point(23-inner,6.5*(1-t)), true, true);
            g.LineTo(new Point(23,13*(1-t)), true, false);
            g.LineTo(new Point(23,13*(1+t)), true, false);
            g.LineTo(new Point(23-inner,26-6.5*(1-t)), true, false);
        }
        shape.Freeze();
        PopGlyph.Data = shape;
    }

    private void PopVolume_Click(object sender, RoutedEventArgs e)
    {
        if (PopRail.IsMouseCaptured) return;
        _volumeMode = !_volumeMode;
        _rail.SetTarget(_volumeMode ? 1 : 0);
        UpdateRail();
    }

    private void UpdateRail()
    {
        if (!_compact) return;
        var fraction = _volumeMode ? VolumeSlider.Value / 100 :
            _durationMs > 0 ? ProgressSlider.Value/_durationMs : 0;
        RailPosition.X = 444 * Math.Clamp(fraction, 0, 1);
        RailClip.Rect = new Rect(0, 0, RailPosition.X, 10);
        PopElapsed.Text = _volumeMode ? "Volume" : PositionText.Text;
        PopRemaining.Text = _volumeMode ? $"{VolumeSlider.Value:0}%" : DurationText.Text;
    }

    private void PopRail_Down(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        if (!_volumeMode && _durationMs <= 0) return;
        if (!PopRail.CaptureMouse()) return;
        _userSeeking = !_volumeMode;
        DragRail(e);
    }

    private void PopRail_Move(object sender, MouseEventArgs e)
    {
        if (PopRail.IsMouseCaptured) DragRail(e);
    }

    private void DragRail(MouseEventArgs e)
    {
        var raw = e.GetPosition(PopRail).X / PopRail.ActualWidth;
        var ratio = Math.Clamp(raw, 0, 1);
        if (_volumeMode)
        {
            _stretch.Snap(.085 * (1 - Math.Exp(-Math.Abs(raw - ratio)*8)));
            VolumeSlider.Value = ratio * 100;
        }
        else
        {
            _latestPositionMs = ratio * _durationMs;
            ProgressSlider.Value = _latestPositionMs;
            UpdateTimeLabels(_latestPositionMs);
        }
        UpdateRail();
        UpdatePopout(_motionClock.Animator.Now);
    }

    private void PopRail_Up(object sender, MouseButtonEventArgs e)
    {
        if (PopRail.IsMouseCaptured) PopRail.ReleaseMouseCapture();
    }

    private async void PopRail_Lost(object sender, MouseEventArgs e)
    {
        _stretch.SetTarget(0);
        UpdatePopout(_motionClock.Animator.Now);
        if (!_userSeeking) return;
        _userSeeking = false;
        await SeekFromSliderAsync();
    }
}
