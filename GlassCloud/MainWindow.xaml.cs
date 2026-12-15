using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using GlassCloud.Models;
using GlassCloud.Services;

namespace GlassCloud;

public partial class MainWindow : Window
{
    private readonly DispatcherTimer _queueScrollTimer;
    private readonly DispatcherTimer _progressTimer;
    private readonly WidgetPlayer _player;
    private ScrollViewer? _queueScrollViewer;
    private double _scrollDestination;
    private double _latestPositionMs;
    private double _durationMs;
    private DateTimeOffset _lastProgressAt = DateTimeOffset.UtcNow;
    private bool _isPlaying;
    private bool _syncingProgress;
    private bool _entered;
    private bool _closingAnimation;
    private bool _allowClose;

    public ObservableCollection<Track> QueueItems { get; } = new();

    public MainWindow()
    {
        InitializeComponent();
        DataContext = this;

        QueueItems.Add(new Track { Id = "demo-1", Title = "Midnight Colors", Artist = "GlassCloud Demo" });
        QueueItems.Add(new Track { Id = "demo-2", Title = "Soft Focus", Artist = "Imaginary Skies" });
        QueueItems.Add(new Track { Id = "demo-3", Title = "After the Rain", Artist = "North Window" });
        QueueList.SelectedIndex = 0;

        _queueScrollTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(16) };
        _queueScrollTimer.Tick += QueueScrollTimer_Tick;
        _progressTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        _progressTimer.Tick += ProgressTimer_Tick;
        _progressTimer.Start();

        _player = new WidgetPlayer(PlayerWebView);
        _player.Ready += Player_Ready;
        _player.StateChanged += Player_StateChanged;
        _player.Finished += Player_Finished;
        _player.SoundChanged += Player_SoundChanged;
        _player.ErrorOccurred += Player_ErrorOccurred;
        VolumeSlider.ValueChanged += VolumeSlider_ValueChanged;
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        TryApplyWindowsBackdrop();
    }

    private void TryApplyWindowsBackdrop()
    {
        try
        {
            var handle = new System.Windows.Interop.WindowInteropHelper(this).Handle;
            var darkMode = 1;
            var roundedCorners = 2;
            var acrylicBackdrop = 3;
            DwmSetWindowAttribute(handle, 20, ref darkMode, sizeof(int));
            DwmSetWindowAttribute(handle, 33, ref roundedCorners, sizeof(int));
            var result = DwmSetWindowAttribute(handle, 38, ref acrylicBackdrop, sizeof(int));
            if (result != 0)
            {
                AcrylicFallback.Background = new SolidColorBrush(Color.FromRgb(23, 25, 34));
            }
        }
        catch (Exception exception) when (exception is DllNotFoundException or EntryPointNotFoundException or ExternalException)
        {
            AcrylicFallback.Background = new SolidColorBrush(Color.FromRgb(23, 25, 34));
        }
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int valueSize);

    private async void Window_Loaded(object sender, RoutedEventArgs e)
    {
        if (_entered)
        {
            return;
        }

        _entered = true;
        WindowSurface.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(420))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        });
        WindowScale.BeginAnimation(ScaleTransform.ScaleXProperty, EntranceScaleAnimation());
        WindowScale.BeginAnimation(ScaleTransform.ScaleYProperty, EntranceScaleAnimation());
        WindowTranslate.BeginAnimation(TranslateTransform.YProperty,
            new DoubleAnimation(14, 0, TimeSpan.FromMilliseconds(420))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            });

        try
        {
            await _player.InitializeAsync();
            await _player.SetVolumeAsync(VolumeSlider.Value);
            StatusText.Text = "Pronto — pressione play para ouvir o link fixo.";
        }
        catch (Exception exception)
        {
            StatusText.Text = "Não foi possível iniciar o SoundCloud. Verifique o WebView2 e sua conexão.";
            StatusText.ToolTip = exception.Message;
        }
    }

    private static DoubleAnimation EntranceScaleAnimation() => new(0.98, 1, TimeSpan.FromMilliseconds(420))
    {
        EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
    };

    private void Window_Closing(object? sender, CancelEventArgs e)
    {
        if (_allowClose)
        {
            _queueScrollTimer.Stop();
            _progressTimer.Stop();
            _player.Dispose();
            return;
        }

        e.Cancel = true;
        if (_closingAnimation)
        {
            return;
        }

        _closingAnimation = true;
        var animation = new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(180))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn }
        };
        animation.Completed += (_, _) =>
        {
            _allowClose = true;
            Close();
        };
        WindowSurface.BeginAnimation(OpacityProperty, animation);
    }

    private void Window_StateChanged(object sender, EventArgs e)
    {
        var maximized = WindowState == WindowState.Maximized;
        WindowSurface.Margin = new Thickness(maximized ? 0 : 12);
        AcrylicFallback.CornerRadius = new CornerRadius(maximized ? 0 : 28);
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e) => Close();

    private void MinimizeButton_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void MaximizeButton_Click(object sender, RoutedEventArgs e) =>
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    private async void PlayButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (_isPlaying)
            {
                await _player.PauseAsync();
            }
            else
            {
                await _player.PlayAsync();
            }
        }
        catch (Exception exception)
        {
            StatusText.Text = "O controle de reprodução não está disponível agora.";
            StatusText.ToolTip = exception.Message;
        }
    }

    private void AnimateCover(bool playing)
    {
        if (playing)
        {
            var breathing = new DoubleAnimation(1, 1.025, TimeSpan.FromSeconds(1.8))
            {
                AutoReverse = true,
                RepeatBehavior = RepeatBehavior.Forever,
                EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
            };
            CoverScale.BeginAnimation(ScaleTransform.ScaleXProperty, breathing);
            CoverScale.BeginAnimation(ScaleTransform.ScaleYProperty, breathing);
            return;
        }

        var settle = new DoubleAnimation(1, TimeSpan.FromMilliseconds(260));
        CoverScale.BeginAnimation(ScaleTransform.ScaleXProperty, settle);
        CoverScale.BeginAnimation(ScaleTransform.ScaleYProperty, settle);
    }

    private void Player_Ready(object? sender, int requestId)
    {
        WidgetPlaceholder.Visibility = Visibility.Collapsed;
    }

    private void Player_SoundChanged(object? sender, WidgetEventArgs<Track> e)
    {
        CurrentTitleText.Text = e.Value.Title;
        CurrentArtistText.Text = e.Value.Artist;
        _durationMs = e.Value.DurationMs;
        DurationText.Text = FormatTime(_durationMs);
        AttributionLink.NavigateUri = Uri.TryCreate(e.Value.PermalinkUrl, UriKind.Absolute, out var uri)
            ? uri
            : null;
        UpdateArtwork(e.Value.ArtUrl);
    }

    private void Player_StateChanged(object? sender, WidgetEventArgs<WidgetState> e)
    {
        _latestPositionMs = e.Value.PositionMs;
        if (e.Value.DurationMs > 0)
        {
            _durationMs = e.Value.DurationMs;
        }

        _lastProgressAt = DateTimeOffset.UtcNow;
        SetPlaying(e.Value.Playing);
        UpdateProgress(_latestPositionMs);
    }

    private void Player_Finished(object? sender, int requestId)
    {
        SetPlaying(false);
        StatusText.Text = "Faixa concluída.";
    }

    private void Player_ErrorOccurred(object? sender, string message)
    {
        SetPlaying(false);
        StatusText.Text = "Faixa privada, bloqueada ou indisponível no SoundCloud.";
        StatusText.ToolTip = message;
    }

    private void SetPlaying(bool playing)
    {
        if (_isPlaying == playing)
        {
            return;
        }

        _isPlaying = playing;
        PlayButtonIcon.Text = playing ? "\uE769" : "\uE768";
        PlayButtonIcon.Margin = new Thickness(playing ? 0 : 3, 0, 0, 0);
        AnimateCover(playing);
    }

    private void UpdateArtwork(string artworkUrl)
    {
        if (string.IsNullOrWhiteSpace(artworkUrl) || !Uri.TryCreate(artworkUrl, UriKind.Absolute, out var uri))
        {
            CurrentArtworkImage.Source = null;
            AmbientImage.Source = null;
            CoverFallbackIcon.Visibility = Visibility.Visible;
            return;
        }

        try
        {
            var image = new BitmapImage();
            image.BeginInit();
            image.UriSource = uri;
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.EndInit();
            image.Freeze();
            CurrentArtworkImage.Source = image;
            AmbientImage.Source = image;
            CoverFallbackIcon.Visibility = Visibility.Collapsed;
        }
        catch (Exception exception) when (exception is IOException or NotSupportedException or UriFormatException)
        {
            CurrentArtworkImage.Source = null;
            AmbientImage.Source = null;
            CoverFallbackIcon.Visibility = Visibility.Visible;
        }
    }

    private void ProgressTimer_Tick(object? sender, EventArgs e)
    {
        if (!_isPlaying)
        {
            return;
        }

        var interpolated = _latestPositionMs + (DateTimeOffset.UtcNow - _lastProgressAt).TotalMilliseconds;
        if (_durationMs > 0)
        {
            interpolated = Math.Min(interpolated, _durationMs);
        }

        UpdateProgress(interpolated);
    }

    private void UpdateProgress(double positionMs)
    {
        _syncingProgress = true;
        try
        {
            ProgressSlider.Maximum = _durationMs > 0 ? _durationMs : 100;
            ProgressSlider.Value = Math.Clamp(positionMs, 0, ProgressSlider.Maximum);
            ProgressSlider.IsEnabled = _durationMs > 0;
            PositionText.Text = FormatTime(positionMs);
            DurationText.Text = FormatTime(_durationMs);
        }
        finally
        {
            _syncingProgress = false;
        }
    }

    private async void ProgressSlider_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e) =>
        await SeekFromSliderAsync();

    private async void ProgressSlider_KeyUp(object sender, KeyEventArgs e)
    {
        if (e.Key is Key.Left or Key.Right or Key.Home or Key.End or Key.PageUp or Key.PageDown)
        {
            await SeekFromSliderAsync();
        }
    }

    private async Task SeekFromSliderAsync()
    {
        if (_syncingProgress || _durationMs <= 0)
        {
            return;
        }

        _latestPositionMs = ProgressSlider.Value;
        _lastProgressAt = DateTimeOffset.UtcNow;
        await _player.SeekAsync(_latestPositionMs);
    }

    private async void VolumeSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        VolumeText.Text = ((int)VolumeSlider.Value).ToString();
        try
        {
            await _player.SetVolumeAsync(VolumeSlider.Value);
        }
        catch (Exception exception)
        {
            StatusText.Text = "Não foi possível ajustar o volume do widget.";
            StatusText.ToolTip = exception.Message;
        }
    }

    private static string FormatTime(double milliseconds)
    {
        var time = TimeSpan.FromMilliseconds(Math.Max(0, milliseconds));
        return time.TotalHours >= 1
            ? $"{(int)time.TotalHours}:{time.Minutes:00}:{time.Seconds:00}"
            : $"{time.Minutes}:{time.Seconds:00}";
    }

    private void PreviousButton_Click(object sender, RoutedEventArgs e) =>
        StatusText.Text = "Os controles da fila serão conectados na fase 3.";

    private void NextButton_Click(object sender, RoutedEventArgs e) =>
        StatusText.Text = "Os controles da fila serão conectados na fase 3.";

    private void LinkInput_TextChanged(object sender, TextChangedEventArgs e) =>
        LinkHint.Visibility = string.IsNullOrWhiteSpace(LinkInput.Text) ? Visibility.Visible : Visibility.Collapsed;

    private void LinkInput_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            ShowPendingImportMessage();
        }
    }

    private void AddLinkButton_Click(object sender, RoutedEventArgs e) => ShowPendingImportMessage();

    private void ShowPendingImportMessage() => StatusText.Text = "A importação de links será conectada na fase 3.";

    private void SettingsButton_Click(object sender, RoutedEventArgs e) =>
        SettingsPanel.Visibility = SettingsPanel.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;

    private void CloseSettingsButton_Click(object sender, RoutedEventArgs e) => SettingsPanel.Visibility = Visibility.Collapsed;

    private void AttributionLink_RequestNavigate(object sender, System.Windows.Navigation.RequestNavigateEventArgs e)
    {
        if (AttributionLink.NavigateUri is null)
        {
            StatusText.Text = "O link da faixa aparecerá quando a reprodução estiver conectada.";
            return;
        }

        Process.Start(new ProcessStartInfo(AttributionLink.NavigateUri.AbsoluteUri) { UseShellExecute = true });
        e.Handled = true;
    }

    private void QueueList_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        _queueScrollViewer ??= FindVisualChild<ScrollViewer>(QueueList);
        if (_queueScrollViewer is null || _queueScrollViewer.ScrollableHeight <= 0)
        {
            return;
        }

        if (!_queueScrollTimer.IsEnabled)
        {
            _scrollDestination = _queueScrollViewer.VerticalOffset;
        }

        _scrollDestination = Math.Clamp(
            _scrollDestination - e.Delta * 0.7,
            0,
            _queueScrollViewer.ScrollableHeight);
        _queueScrollTimer.Start();
        e.Handled = true;
    }

    private void QueueScrollTimer_Tick(object? sender, EventArgs e)
    {
        if (_queueScrollViewer is null)
        {
            _queueScrollTimer.Stop();
            return;
        }

        var next = _queueScrollViewer.VerticalOffset + (_scrollDestination - _queueScrollViewer.VerticalOffset) * 0.24;
        _queueScrollViewer.ScrollToVerticalOffset(next);
        if (Math.Abs(next - _scrollDestination) < 0.5)
        {
            _queueScrollViewer.ScrollToVerticalOffset(_scrollDestination);
            _queueScrollTimer.Stop();
        }
    }

    private static T? FindVisualChild<T>(DependencyObject parent) where T : DependencyObject
    {
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(parent); index++)
        {
            var child = VisualTreeHelper.GetChild(parent, index);
            if (child is T result)
            {
                return result;
            }

            var descendant = FindVisualChild<T>(child);
            if (descendant is not null)
            {
                return descendant;
            }
        }

        return null;
    }
}
