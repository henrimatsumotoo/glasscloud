using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using GlassCloud.Models;

namespace GlassCloud;

public partial class MainWindow : Window
{
    private readonly DispatcherTimer _queueScrollTimer;
    private ScrollViewer? _queueScrollViewer;
    private double _scrollDestination;
    private bool _previewPlaying;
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
        VolumeSlider.ValueChanged += (_, _) => VolumeText.Text = ((int)VolumeSlider.Value).ToString();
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

    private void Window_Loaded(object sender, RoutedEventArgs e)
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

    private void PlayButton_Click(object sender, RoutedEventArgs e)
    {
        _previewPlaying = !_previewPlaying;
        PlayButtonIcon.Text = _previewPlaying ? "\uE769" : "\uE768";
        PlayButtonIcon.Margin = new Thickness(_previewPlaying ? 0 : 3, 0, 0, 0);
        AnimateCover(_previewPlaying);
        StatusText.Text = "Prévia visual — nenhum áudio será reproduzido";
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

    private void PreviousButton_Click(object sender, RoutedEventArgs e) => SelectDemoTrack(QueueList.SelectedIndex - 1);

    private void NextButton_Click(object sender, RoutedEventArgs e) => SelectDemoTrack(QueueList.SelectedIndex + 1);

    private void SelectDemoTrack(int index)
    {
        if (QueueItems.Count == 0)
        {
            return;
        }

        QueueList.SelectedIndex = Math.Clamp(index, 0, QueueItems.Count - 1);
        if (QueueList.SelectedItem is Track track)
        {
            CurrentTitleText.Text = track.Title;
            CurrentArtistText.Text = track.Artist;
        }
    }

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
