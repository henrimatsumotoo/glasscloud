using GlassCloud.Services;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace GlassCloud;

public partial class MainWindow
{
    private bool _compact;
    private Rect _fullBounds;
    private bool _wasMaximized;
    private readonly SleepTimer _sleepTimer = new();

    private void PinButton_Click(object sender, RoutedEventArgs e)
    {
        Topmost = !Topmost;
        PinButton.Content = Topmost ? "\uE77A" : "\uE718";
        PinButton.Foreground = (Brush)FindResource(Topmost ? "AccentBrush" : "TextBrush");
        PinButton.ToolTip = Topmost ? "Desafixar janela" : "Manter sobre outras janelas";
    }

    private void CompactButton_Click(object sender, RoutedEventArgs e) => ToggleCompact();

    private void ToggleCompact()
    {
        SettingsPanel.Visibility = Visibility.Collapsed;
        SleepMenu.IsOpen = false;
        if (PopRail.IsMouseCaptured) PopRail.ReleaseMouseCapture();
        if (!_compact && !_layoutAnimating)
        {
            _wasMaximized = WindowState == WindowState.Maximized;
            _fullBounds = _wasMaximized ? RestoreBounds : new Rect(Left, Top, ActualWidth, ActualHeight);
        }

        _compact = !_compact;
        _island = _volumeMode = false;
        _fold.SetTarget(0);
        _stretch.Snap(0);
        _rail.Snap(0);
        _layoutAnimating = true;
        PlayerChrome.ResizeBorderThickness = new Thickness(0);
        AcrylicFallback.IsHitTestVisible = !_compact;
        PopSurface.IsHitTestVisible = _compact;
        PopSurface.Visibility = Visibility.Visible;

        if (_compact)
        {
            MinWidth = 300;
            MinHeight = 80;
            UpdateRail();
            Focus();
        }
        else
        {
            Left = _fullBounds.Left;
            Top = _fullBounds.Top;
            Width = _fullBounds.Width;
            Height = _fullBounds.Height;
            MinWidth = 960;
            MinHeight = 660;
            if (_wasMaximized) WindowState = WindowState.Maximized;
            AcrylicFallback.Visibility = Visibility.Visible;
            WindowSurface.UpdateLayout();
        }
        _entry.SetTarget(_compact ? 1 : 0);
        UpdatePopout(_motionClock.Animator.Now);
        ApplyShowWidget();
        RefreshSpectrum();
        UpdateProgressClock();
    }

    private void VolumeSlider_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        VolumeSlider.Value = Math.Clamp(VolumeSlider.Value + Math.Sign(e.Delta) * 5, 0, 100);
        e.Handled = true;
    }

    private void SleepButton_Click(object sender, RoutedEventArgs e)
    {
        SleepMenu.PlacementTarget = sender as UIElement ?? SleepButton;
        SleepMenu.IsOpen = true;
    }

    private void SleepOption_Click(object sender, RoutedEventArgs e)
    {
        SleepMenu.IsOpen = false;
        if (sender is Button { Tag: string tag } && int.TryParse(tag, out var minutes))
            _sleepTimer.Start(TimeSpan.FromMinutes(minutes));
        else
            _sleepTimer.Cancel();
        UpdateSleepTimer();
    }

    private void UpdateSleepTimer()
    {
        if (_sleepTimer.TryExpire()) PauseForSleep();
        if (_sleepTimer.Remaining is { } remaining)
        {
            _sleepDisplayTimer.Start();
            SleepRemaining.Text = FormatTime(Math.Ceiling(remaining.TotalSeconds) * 1000);
            CancelSleep.Visibility = SleepRemaining.Visibility = Visibility.Visible;
        }
        else
        {
            _sleepDisplayTimer.Stop();
            CancelSleep.Visibility = SleepRemaining.Visibility = Visibility.Collapsed;
        }
    }

    private async void PauseForSleep()
    {
        if (_loadedTrack is null) return;
        try
        {
            if (_local is null)
            {
                HoldNowPlaying(false);
                StartLoadingMonitor();
            }
            await PauseCurrentAsync();
            StatusText.Text = "Reprodução pausada pelo temporizador.";
        }
        catch (Exception exception)
        {
            _nowPlayingHold = null;
            ShowPlaybackError(exception);
        }
    }
}
