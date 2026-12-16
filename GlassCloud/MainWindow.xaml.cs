using System.Collections.Specialized;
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
    private const double PreviousRestartThresholdMs = 3000;

    private readonly PlayQueue _queue = new();
    private readonly DispatcherTimer _queueScrollTimer;
    private readonly DispatcherTimer _progressTimer;
    private readonly DispatcherTimer _settingsTimer;
    private readonly AppSettings _settings;
    private readonly WidgetPlayer _player;
    private ScrollViewer? _queueScrollViewer;
    private double _scrollDestination;
    private double _latestPositionMs;
    private double _durationMs;
    private DateTimeOffset _lastProgressAt = DateTimeOffset.UtcNow;
    private bool _isPlaying;
    private bool _syncingProgress;
    private bool _userSeeking;
    private bool _entered;
    private bool _closingAnimation;
    private bool _allowClose;
    private bool _importing;
    private int _playId;
    private int _activeRequestId = -1;
    private bool _playerReady;
    private bool _restoringSettings;
    private Track? _loadedTrack;
    private NowPlayingState? _nowPlaying;
    private NowPlayingState? _nowPlayingHold;
    private readonly SimulatedSpectrumSource _spectrumSource = new();
    private SpectrumPalette? _coverPalette;
    private DateTimeOffset _loadingSince;
    private readonly DispatcherTimer _loadingTimer = new() { Interval = TimeSpan.FromMilliseconds(550) };

    public MainWindow()
    {
        InitializeComponent();
        QueueList.ItemsSource = _queue.Items;
        _queue.Items.CollectionChanged += QueueItems_CollectionChanged;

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

        // O espectro só escuta; não manda nada para o widget.
        Spectrum.SpectrumSource = _spectrumSource;
        _spectrumSource.Volume = VolumeSlider.Value / 100;

        ProgressSlider.AddHandler(PreviewMouseLeftButtonDownEvent,
            new MouseButtonEventHandler(ProgressSlider_PreviewMouseLeftButtonDown), handledEventsToo: true);
        ProgressSlider.AddHandler(PreviewMouseMoveEvent,
            new MouseEventHandler(ProgressSlider_PreviewMouseMove), handledEventsToo: true);
        ProgressSlider.AddHandler(PreviewMouseLeftButtonUpEvent,
            new MouseButtonEventHandler(ProgressSlider_PreviewMouseLeftButtonUp), handledEventsToo: true);
        ProgressSlider.AddHandler(LostMouseCaptureEvent,
            new MouseEventHandler(ProgressSlider_LostMouseCapture), handledEventsToo: true);
        VolumeSlider.AddHandler(PreviewMouseLeftButtonDownEvent,
            new MouseButtonEventHandler(VolumeSlider_PreviewMouseLeftButtonDown), handledEventsToo: true);
        VolumeSlider.AddHandler(PreviewMouseMoveEvent,
            new MouseEventHandler(VolumeSlider_PreviewMouseMove), handledEventsToo: true);
        VolumeSlider.AddHandler(PreviewMouseLeftButtonUpEvent,
            new MouseButtonEventHandler(VolumeSlider_PreviewMouseLeftButtonUp), handledEventsToo: true);

        _loadingTimer.Tick += LoadingTimer_Tick;
        _settingsTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(450) };
        _settingsTimer.Tick += (_, _) =>
        {
            _settingsTimer.Stop();
            SaveSettingsNow();
        };
        _settings = new AppSettings();
        ShowWidgetCheck.Click += ShowWidgetCheck_Click;
        AmbientGlowCheck.Click += AmbientGlowCheck_Click;
        ShowSpectrumCheck.Click += ShowSpectrumCheck_Click;
        SpectrumBarCountSlider.ValueChanged += SpectrumBarCountSlider_ValueChanged;

        // Ligados aqui, e não no XAML: durante o parse o resto da árvore ainda não existe.
        SimulatedSourceRadio.Checked += SpectrumSourceRadio_Checked;
        LoopbackSourceRadio.Checked += SpectrumSourceRadio_Checked;
        PresetColorsRadio.Checked += SpectrumColorsRadio_Checked;
        CoverColorsRadio.Checked += SpectrumColorsRadio_Checked;

        ApplyRepeatVisual();
        ApplyShuffleVisual();
        UpdateQueueSummary();
        RestoreSettings();
        IsVisibleChanged += (_, _) => RefreshSpectrum();
        Closing += (_, _) => Spectrum.SpectrumSource = null;
        InitializeButtonMotion();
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
            _playerReady = true;
            await _player.SetVolumeAsync(VolumeSlider.Value);
            var restored = _queue.Current;
            if (restored is null)
            {
                StatusText.Text = "Pronto. Cole um link do SoundCloud para começar.";
            }
            else
            {
                await PlayTrackAsync(restored, autoPlay: false);
            }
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
    {        if (_allowClose)
        {
            _settingsTimer.Stop();
            SaveSettingsNow();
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
        RefreshSpectrum();
    }

    /// <summary>
    /// Maximizado/restaurado, minimizado ou oculto: a view liga e desliga o relógio de quadros
    /// sozinha, mas a fonte também precisa saber para não calcular nada à toa.
    /// </summary>
    private void RefreshSpectrum()
    {
        _spectrumSource.Suspend = WindowState == WindowState.Minimized || !IsVisible;
        _spectrumSource.IsPlaying = _isPlaying || _player.IsDocumentPlayingAudio;
        _spectrumSource.Volume = VolumeSlider.Value / 100;
        Spectrum.Wake();
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e) => Close();

    private void MinimizeButton_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void MaximizeButton_Click(object sender, RoutedEventArgs e) =>
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    private async void PlayButton_Click(object sender, RoutedEventArgs e)
    {
        if (_playRequested)
        {
            return;
        }

        SetPlayLoader(_isPlaying);
        ArmPlayLoader();
        try
        {
            if (_isPlaying)
            {
                // O widget continua um instante tocando: a interface já mostra a pausa pedida.
                HoldNowPlaying(false);
                StartLoadingMonitor(_loadedTrack ?? _queue.Current ?? new Track());
                await _player.PauseAsync();
                return;
            }

            var track = _loadedTrack ?? _queue.Current ?? _queue.Select(0);
            if (track is null)
            {
                StatusText.Text = "Cole um link do SoundCloud para começar.";
                return;
            }

            if (!ReferenceEquals(track, _loadedTrack))
            {
                await PlayTrackAsync(track, autoPlay: true);
                return;
            }

            HoldNowPlaying(true);
            StartLoadingMonitor(_loadedTrack!);
            await _player.PlayAsync();
        }
        catch (Exception exception)
        {
            _nowPlayingHold = null;
            ShowPlaybackError(exception);
        }
        finally
        {
            SetPlayLoader(false);
        }
    }

    /// <summary>Mostra imediatamente o estado pedido e mantém os eventos antigos do widget ignorados.</summary>
    private void HoldNowPlaying(bool playing)
    {
        if (_loadedTrack is null)
        {
            return;
        }

        _nowPlaying = (_nowPlaying ?? NowPlayingState.Loaded(_loadedTrack)).With(playing: playing);
        _nowPlayingHold = _nowPlaying;
        SetPlaying(playing);
    }
    private async Task PlayTrackAsync(Track track, bool autoPlay)
    {
        var playId = ++_playId;
        try
        {
            var requestId = await _player.LoadAsync(track.PermalinkUrl, autoPlay);
            if (playId != _playId)
            {
                return;
            }

            _activeRequestId = requestId;
            _loadedTrack = track;
            _nowPlaying = NowPlayingState.Loaded(track);
            _nowPlayingHold = autoPlay ? _nowPlaying : null;
            ShowTrack(track);
            _latestPositionMs = 0;
            _lastProgressAt = DateTimeOffset.UtcNow;
            _durationMs = track.DurationMs;
            UpdateProgress(0);
            SetPlaying(autoPlay);
            QueueList.SelectedItem = track;
            QueueList.ScrollIntoView(track);
            if (!autoPlay)
            {
                StatusText.Text = "Pronta para tocar. Pressione play.";
            }

            ScheduleSettingsSave();
            if (autoPlay)
            {
                StartLoadingMonitor(track);
            }
        }
        catch (Exception exception)
        {
            if (playId == _playId)
            {
                ShowPlaybackError(exception);
            }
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

    /// <summary>
    /// Depois de mandar tocar, o widget pode ficar em silêncio enquanto carrega a faixa e o
    /// SoundCloud agenda a reprodução para o próximo ciclo da batida. Enquanto nada acontece,
    /// Depois de mandar tocar ou pausar, o widget pode ficar um instante em silêncio (carregando
    /// a faixa, ou só reagindo no próximo ciclo da batida). Enquanto isso a interface mostra o que
    /// pedimos e a barra fica parada; o primeiro evento do widget desfaz essa pausa visual.
    /// </summary>
    private void StartLoadingMonitor(Track track)
    {
        _loadingSince = DateTimeOffset.UtcNow;
        _loadingTimer.Stop();
        _loadingTimer.Start();
    }

    private async void LoadingTimer_Tick(object? sender, EventArgs e)
    {
        var elapsed = DateTimeOffset.UtcNow - _loadingSince;
        if (_nowPlayingHold is null || elapsed > TimeSpan.FromSeconds(20))
        {
            _loadingTimer.Stop();
            return;
        }

        var expected = _nowPlayingHold.Playing;

        // Pergunta o estado ao próprio widget: não gera evento, só confirma o que queremos.
        try
        {
            var state = await _player.QueryStateAsync();
            if (_nowPlayingHold is null)
            {
                return;
            }

            var confirmed = expected ? state.Playing : !state.Playing;
            if (confirmed)
            {
                _nowPlayingHold = null;
                _loadingTimer.Stop();
                _latestPositionMs = expected ? state.PositionMs : _latestPositionMs;
                _lastProgressAt = DateTimeOffset.UtcNow;
                SetPlaying(expected);
                if (expected)
                {
                    UpdateProgress(state.PositionMs);
                }
            }
        }
        catch (Exception)
        {
            // Sem resposta, o próximo tick tenta de novo até os 20 s.
        }
    }

    private void Player_SoundChanged(object? sender, WidgetEventArgs<Track> e)
    {
        if (e.RequestId != _activeRequestId)
        {
            return;
        }

        // Durante a pausa visual (a carga do widget ainda não "andou") a faixa continua sendo a
        // que pedimos: trocar o título agora deixaria UI e widget em desacordo.
        if (_nowPlayingHold is not null && _loadedTrack is not null && e.Value.Id != _loadedTrack.Id)
        {
            return;
        }

        _loadedTrack = e.Value;
        ShowTrack(e.Value);
    }

    private void ShowTrack(Track track)
    {
        CurrentTitleText.Text = string.IsNullOrWhiteSpace(track.Title) ? "Faixa sem título" : track.Title;
        CurrentArtistText.Text = string.IsNullOrWhiteSpace(track.Artist) ? "Artista não informado" : track.Artist;
        _durationMs = track.DurationMs;
        DurationText.Text = FormatTime(_durationMs);
        AttributionLink.NavigateUri = Uri.TryCreate(track.PermalinkUrl, UriKind.Absolute, out var uri)
            ? uri
            : null;
        UpdateArtwork(track.ArtUrl);
    }

    private void Player_StateChanged(object? sender, WidgetEventArgs<WidgetState> e)
    {
        if (e.RequestId != _activeRequestId)
        {
            return;
        }

        // O widget fala por si: o estado dele passa a valer (fim do hold, que cobre só o silêncio da carga).
        _nowPlayingHold = null;
        _latestPositionMs = e.Value.PositionMs;
        if (e.Value.DurationMs > 0)
        {
            _durationMs = e.Value.DurationMs;
        }

        _lastProgressAt = DateTimeOffset.UtcNow;
        SetPlaying(e.Value.Playing);
        if (!_userSeeking)
        {
            UpdateProgress(_latestPositionMs);
        }
    }

    private async void Player_Finished(object? sender, int requestId)
    {
        if (requestId != _activeRequestId)
        {
            return;
        }

        await AdvanceAfterFinishAsync();
    }

    private async Task AdvanceAfterFinishAsync()
    {
        try
        {
            if (_queue.Repeat == RepeatMode.One)
            {
                _latestPositionMs = 0;
                _lastProgressAt = DateTimeOffset.UtcNow;
                UpdateProgress(0);
                await _player.SeekAsync(0);
                await _player.PlayAsync();
                return;
            }

            var next = _queue.Next(fromFinish: true);
            if (next is null)
            {
                SetPlaying(false);
                _latestPositionMs = _durationMs;
                UpdateProgress(_durationMs);
                StatusText.Text = "Fim da fila. Cole outro link ou ligue o repeat.";
                return;
            }

            await PlayTrackAsync(next, autoPlay: true);
        }
        catch (Exception exception)
        {
            ShowPlaybackError(exception);
        }
    }

    private void Player_ErrorOccurred(object? sender, string message)
    {
        _nowPlayingHold = null;
        _loadingTimer.Stop();
        SetPlaying(false);
        StatusText.Text = string.IsNullOrWhiteSpace(message)
            ? "Faixa privada, bloqueada ou indisponível no SoundCloud."
            : message;
        StatusText.ToolTip = null;
    }

    private void SetPlaying(bool playing)
    {
        _isPlaying = playing;

        // A fonte simulada segue o estado de reprodução do widget (e o próprio WebView2, quando diz).
        // A view só anima com fonte ativa, então cada mudança de estado a acorda.
        _spectrumSource.IsPlaying = playing || _player.IsDocumentPlayingAudio;
        Spectrum.Wake();
        _playGlyph = playing ? "\uE769" : "\uE768";
        ApplyPlayGlyph();
        AnimateCover(playing);
        if (playing)
        {
            StatusText.Text = "Tocando pelo widget oficial do SoundCloud.";
            StatusText.ToolTip = null;
        }
        else if (_loadedTrack is not null)
        {
            StatusText.Text = "Pausado.";
            StatusText.ToolTip = null;
        }
    }

    private void UpdateArtwork(string artworkUrl)
    {
        var candidate = ArtworkUrl.Upgrade(artworkUrl);
        if (string.IsNullOrWhiteSpace(candidate) || !Uri.TryCreate(candidate, UriKind.Absolute, out var uri))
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
            image.DecodePixelWidth = 512;
            image.EndInit();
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
        if (!_isPlaying || _userSeeking)
        {
            return;
        }

        // Carregando: a barra fica parada na posição pedida, sem inventar tempo.
        if (_nowPlayingHold is not null)
        {
            UpdateProgress(_nowPlayingHold.PositionMs);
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

    private void ProgressSlider_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (_durationMs <= 0)
        {
            return;
        }

        _userSeeking = true;
        ProgressSlider.CaptureMouse();
        ProgressSlider.Focus();
        UpdateSeekPreview(e.GetPosition(ProgressSlider));
        e.Handled = true;
    }

    private void ProgressSlider_PreviewMouseMove(object sender, MouseEventArgs e)
    {
        if (!_userSeeking || e.LeftButton != MouseButtonState.Pressed)
        {
            return;
        }

        UpdateSeekPreview(e.GetPosition(ProgressSlider));
        e.Handled = true;
    }

    private async void ProgressSlider_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (!_userSeeking)
        {
            return;
        }

        _userSeeking = false;
        ProgressSlider.ReleaseMouseCapture();
        e.Handled = true;
        await SeekFromSliderAsync();
    }

    private async void ProgressSlider_LostMouseCapture(object sender, MouseEventArgs e)
    {
        if (!_userSeeking)
        {
            return;
        }

        _userSeeking = false;
        await SeekFromSliderAsync();
    }

    private void UpdateSeekPreview(Point position)
    {
        SetSliderFromPoint(ProgressSlider, position);
        _latestPositionMs = ProgressSlider.Value;
        PositionText.Text = FormatTime(_latestPositionMs);
    }

    private async void ProgressSlider_KeyUp(object sender, KeyEventArgs e)
    {
        if (e.Key is Key.Left or Key.Right or Key.Home or Key.End or Key.PageUp or Key.PageDown)
        {
            _latestPositionMs = ProgressSlider.Value;
            PositionText.Text = FormatTime(_latestPositionMs);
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

    private void VolumeSlider_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        VolumeSlider.CaptureMouse();
        SetSliderFromPoint(VolumeSlider, e.GetPosition(VolumeSlider));
        e.Handled = true;
    }

    private void VolumeSlider_PreviewMouseMove(object sender, MouseEventArgs e)
    {
        if (!VolumeSlider.IsMouseCaptured || e.LeftButton != MouseButtonState.Pressed)
        {
            return;
        }

        SetSliderFromPoint(VolumeSlider, e.GetPosition(VolumeSlider));
        e.Handled = true;
    }

    private void VolumeSlider_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (!VolumeSlider.IsMouseCaptured)
        {
            return;
        }

        VolumeSlider.ReleaseMouseCapture();
        e.Handled = true;
    }

    private static void SetSliderFromPoint(Slider slider, Point position)
    {
        var width = slider.ActualWidth;
        if (width <= 0)
        {
            return;
        }

        const double thumbSize = 13;
        var usable = Math.Max(1, width - thumbSize);
        var ratio = Math.Clamp((position.X - thumbSize / 2) / usable, 0, 1);
        slider.Value = slider.Minimum + (slider.Maximum - slider.Minimum) * ratio;
    }

    private async void VolumeSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        VolumeText.Text = ((int)VolumeSlider.Value).ToString();
        ScheduleSettingsSave();
        _spectrumSource.Volume = VolumeSlider.Value / 100;
        Spectrum.Wake();
        if (!_playerReady)
        {
            return;
        }

        try
        {
            await _player.SetVolumeAsync(VolumeSlider.Value);
        }
        catch (Exception)
        {
            StatusText.Text = "Não foi possível ajustar o volume do widget.";
        }
    }

    private async void PreviousButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (_loadedTrack is not null && _latestPositionMs > PreviousRestartThresholdMs)
            {
                _latestPositionMs = 0;
                _lastProgressAt = DateTimeOffset.UtcNow;
                UpdateProgress(0);
                await _player.SeekAsync(0);
                return;
            }

            var previous = _queue.Previous();
            if (previous is null)
            {
                await _player.SeekAsync(0);
                return;
            }

            await PlayTrackAsync(previous, autoPlay: _isPlaying);
        }
        catch (Exception exception)
        {
            ShowPlaybackError(exception);
        }
    }

    private async void NextButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var next = _queue.Next();
            if (next is null)
            {
                StatusText.Text = "Fim da fila. Cole outro link ou ligue o repeat.";
                SetPlaying(false);
                return;
            }

            await PlayTrackAsync(next, autoPlay: _isPlaying);
        }
        catch (Exception exception)
        {
            ShowPlaybackError(exception);
        }
    }

    private async void QueueList_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (QueueList.SelectedItem is not Track track)
        {
            return;
        }

        var index = _queue.Items.IndexOf(track);
        var selected = _queue.Select(index);
        if (selected is null)
        {
            return;
        }

        await PlayTrackAsync(selected, autoPlay: true);
    }

    private void MoveUpButton_Click(object sender, RoutedEventArgs e) => MoveTrack(sender, -1);

    private void MoveDownButton_Click(object sender, RoutedEventArgs e) => MoveTrack(sender, 1);

    private void MoveTrack(object sender, int offset)
    {
        if (sender is not FrameworkElement { DataContext: Track track })
        {
            return;
        }

        var index = _queue.Items.IndexOf(track);
        if (index < 0)
        {
            return;
        }

        _queue.Move(index, index + offset);
    }

    private async void RemoveTrackButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { DataContext: Track track })
        {
            return;
        }

        var index = _queue.Items.IndexOf(track);
        if (index < 0)
        {
            return;
        }

        var wasCurrent = ReferenceEquals(_queue.Current, track);
        if (!_queue.RemoveAt(index))
        {
            return;
        }

        UpdateQueueSummary();
        if (!wasCurrent)
        {
            return;
        }

        try
        {
            _playId++;
            _activeRequestId = -1;
            await _player.PauseAsync();
            var next = _queue.Current;
            if (next is null)
            {
                ResetNowPlaying();
                StatusText.Text = "Fila vazia.";
            }
            else
            {
                await PlayTrackAsync(next, autoPlay: false);
            }
        }
        catch (Exception exception)
        {
            ShowPlaybackError(exception);
        }
    }

    private async void ClearQueueButton_Click(object sender, RoutedEventArgs e)
    {
        if (_queue.IsEmpty)
        {
            return;
        }

        _playId++;
        _queue.Clear();
        UpdateQueueSummary();
        try
        {
            await _player.PauseAsync();
        }
        catch (Exception)
        {
            // O widget pode não estar inicializado; limpar a fila continua válido.
        }

        ResetNowPlaying();
        StatusText.Text = "Fila limpa.";
    }

    private void ResetNowPlaying()
    {
        _loadedTrack = null;
        _activeRequestId = -1;
        _latestPositionMs = 0;
        _durationMs = 0;
        SetPlaying(false);
        UpdateProgress(0);
        CurrentTitleText.Text = "Nada tocando ainda";
        CurrentArtistText.Text = "Cole um link para começar";
        AttributionLink.NavigateUri = null;
        CurrentArtworkImage.Source = null;
        AmbientImage.Source = null;
        CoverFallbackIcon.Visibility = Visibility.Visible;
    }

    private void ShuffleButton_Click(object sender, RoutedEventArgs e)
    {
        _queue.Shuffle = !_queue.Shuffle;
        ApplyShuffleVisual();
        ScheduleSettingsSave();
    }

    private void ApplyShuffleVisual()
    {
        ShuffleButton.Foreground = (Brush)FindResource(_queue.Shuffle ? "AccentBrush" : "MutedTextBrush");
        ShuffleButton.Background = _queue.Shuffle
            ? new SolidColorBrush(Color.FromArgb(0x30, 0xB8, 0xA5, 0xFF))
            : Brushes.Transparent;
        ShuffleButton.ToolTip = _queue.Shuffle ? "Ordem aleatória: ligada" : "Ordem aleatória: desligada";
    }

    private void RepeatButton_Click(object sender, RoutedEventArgs e)
    {
        _queue.Repeat = _queue.Repeat switch
        {
            RepeatMode.Off => RepeatMode.All,
            RepeatMode.All => RepeatMode.One,
            _ => RepeatMode.Off
        };
        ApplyRepeatVisual();
        ScheduleSettingsSave();
    }

    private void ApplyRepeatVisual()
    {
        var enabled = _queue.Repeat != RepeatMode.Off;
        RepeatButton.Content = _queue.Repeat == RepeatMode.One ? "\uE8ED" : "\uE8EE";
        RepeatButton.Foreground = (Brush)FindResource(enabled ? "AccentBrush" : "MutedTextBrush");
        RepeatButton.Background = enabled
            ? new SolidColorBrush(Color.FromArgb(0x30, 0xB8, 0xA5, 0xFF))
            : Brushes.Transparent;
        RepeatButton.ToolTip = _queue.Repeat switch
        {
            RepeatMode.Off => "Repetir: desligado",
            RepeatMode.All => "Repetir: fila inteira",
            _ => "Repetir: faixa atual"
        };
    }

    private void QueueItems_CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        UpdateQueueSummary();
        ScheduleSettingsSave();
    }

    private void ShowWidgetCheck_Click(object sender, RoutedEventArgs e)
    {
        ApplyShowWidget();
        ScheduleSettingsSave();
    }

    private void AmbientGlowCheck_Click(object sender, RoutedEventArgs e)
    {
        ApplyAmbientGlow();
        ScheduleSettingsSave();
    }

    private void ShowSpectrumCheck_Click(object sender, RoutedEventArgs e)
    {
        ApplySpectrumVisibility();
        ScheduleSettingsSave();
    }

    private void SpectrumBarCountSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (Spectrum is null || SpectrumBarCountText is null)
        {
            return;
        }

        Spectrum.BarCount = (int)Math.Round(e.NewValue);
        SpectrumBarCountText.Text = Spectrum.BarCount.ToString();
        ScheduleSettingsSave();
    }

    private void SpectrumSourceRadio_Checked(object sender, RoutedEventArgs e)
    {
        if (SpectrumSourceNote is null)
        {
            return;
        }

        ApplySpectrumSource();
        ScheduleSettingsSave();
    }

    private void SpectrumColorsRadio_Checked(object sender, RoutedEventArgs e)
    {
        if (Spectrum is null)
        {
            return;
        }

        ApplySpectrumPalette();
        ScheduleSettingsSave();
    }

    /// <summary>
    /// Ligar a fonte real é a única ação que muda de dispositivo de captura, então o aviso
    /// aparece junto com a escolha — não depois.
    /// </summary>
    private void ApplySpectrumSource()
    {
        var loopback = LoopbackSourceRadio?.IsChecked == true;
        SpectrumWarningText.Visibility = loopback ? Visibility.Visible : Visibility.Collapsed;
        SpectrumSourceNote.Text = loopback
            ? "Analisa a saída do sistema em tempo real. Só as magnitudes ficam em memória."
            : SimulatedSpectrumSource.Label;
    }

    private void ApplySpectrumVisibility()
    {
        var visible = ShowSpectrumCheck.IsChecked == true;
        Spectrum.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
        SpectrumRowDefinition.Height = visible ? new GridLength(60) : new GridLength(0);
        Spectrum.SpectrumSource = visible ? _spectrumSource : null;
        Spectrum.Wake();
    }

    /// <summary>
    /// Preset da imagem ou os tons da capa atual. A cor da capa sai da imagem já decodificada;
    /// se ainda não houver uma, o preset segura a cena.
    /// </summary>
    private void ApplySpectrumPalette()
    {
        if (Spectrum is null || CoverColorsRadio is null)
        {
            return;
        }

        var useCover = CoverColorsRadio.IsChecked == true;
        Spectrum.Palette = useCover && _coverPalette is not null ? _coverPalette : SpectrumPalette.Glass;
    }

    private void ApplyShowWidget() =>
        WidgetArea.Visibility = ShowWidgetCheck.IsChecked == true ? Visibility.Visible : Visibility.Hidden;

    private void ApplyAmbientGlow() =>
        AmbientImage.Visibility = AmbientGlowCheck.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;

    private void RestoreSettings()
    {
        _restoringSettings = true;
        try
        {
            var saved = SettingsStore.Load(SettingsStore.DefaultPath);
            _settings.Queue = saved.Queue;
            _settings.CurrentIndex = saved.CurrentIndex;
            _settings.Volume = saved.Volume;
            _settings.ShowWidget = saved.ShowWidget;
            _settings.AmbientGlow = saved.AmbientGlow;
            _settings.Repeat = saved.Repeat;
            _settings.Shuffle = saved.Shuffle;
            _settings.ShowSpectrum = saved.ShowSpectrum;
            _settings.SpectrumSource = saved.SpectrumSource;
            _settings.SpectrumBarCount = saved.SpectrumBarCount;
            _settings.SpectrumColors = saved.SpectrumColors;

            foreach (var track in saved.Queue)
            {
                _queue.Add(track);
            }

            _queue.Repeat = saved.Repeat;
            _queue.Shuffle = saved.Shuffle;
            ApplyRepeatVisual();
            ApplyShuffleVisual();

            VolumeSlider.Value = saved.Volume;
            VolumeText.Text = ((int)VolumeSlider.Value).ToString();
            ShowWidgetCheck.IsChecked = saved.ShowWidget;
            AmbientGlowCheck.IsChecked = saved.AmbientGlow;
            ApplyShowWidget();
            ApplyAmbientGlow();

            ShowSpectrumCheck.IsChecked = saved.ShowSpectrum;
            SpectrumBarCountSlider.Value = saved.SpectrumBarCount;
            Spectrum.BarCount = saved.SpectrumBarCount;
            SpectrumBarCountText.Text = saved.SpectrumBarCount.ToString();
            SimulatedSourceRadio.IsChecked = saved.SpectrumSource == SpectrumSourceKind.Simulated;
            LoopbackSourceRadio.IsChecked = saved.SpectrumSource == SpectrumSourceKind.Loopback;
            PresetColorsRadio.IsChecked = saved.SpectrumColors == SpectrumColorMode.Preset;
            CoverColorsRadio.IsChecked = saved.SpectrumColors == SpectrumColorMode.Cover;
            ApplySpectrumSource();
            ApplySpectrumVisibility();
            ApplySpectrumPalette();
            RefreshSpectrum();

            if (_queue.Items.Count > 0)
            {
                var index = saved.CurrentIndex >= 0 && saved.CurrentIndex < _queue.Items.Count
                    ? saved.CurrentIndex
                    : 0;
                var current = _queue.Select(index);
                if (current is not null)
                {
                    QueueList.SelectedItem = current;
                    ShowTrack(current);
                    QueueList.ScrollIntoView(current);
                }
            }

            UpdateQueueSummary();
        }
        finally
        {
            _restoringSettings = false;
        }
    }

    private void ScheduleSettingsSave()
    {
        if (_restoringSettings || _settingsTimer is null)
        {
            return;
        }

        _settingsTimer.Stop();
        _settingsTimer.Start();
    }

    private void SaveSettingsNow()
    {
        try
        {
            _settings.Queue = _queue.Items.ToList();
            _settings.CurrentIndex = _queue.CurrentIndex;
            _settings.Volume = VolumeSlider.Value;
            _settings.ShowWidget = ShowWidgetCheck.IsChecked == true;
            _settings.AmbientGlow = AmbientGlowCheck.IsChecked == true;
            _settings.Repeat = _queue.Repeat;
            _settings.Shuffle = _queue.Shuffle;
            _settings.ShowSpectrum = ShowSpectrumCheck.IsChecked == true;
            _settings.SpectrumSource = LoopbackSourceRadio.IsChecked == true
                ? SpectrumSourceKind.Loopback
                : SpectrumSourceKind.Simulated;
            _settings.SpectrumBarCount = Spectrum.BarCount;
            _settings.SpectrumColors = CoverColorsRadio.IsChecked == true
                ? SpectrumColorMode.Cover
                : SpectrumColorMode.Preset;
            SettingsStore.Save(SettingsStore.DefaultPath, _settings);
        }
        catch (Exception)
        {
            // Falha ao gravar as preferências não pode derrubar o player.
        }
    }

    private void UpdateQueueSummary()
    {
        QueueCountText.Text = _queue.Items.Count == 1 ? "1 faixa" : $"{_queue.Items.Count} faixas";
        QueueEmptyText.Visibility = _queue.IsEmpty ? Visibility.Visible : Visibility.Collapsed;
    }

    private void LinkInput_TextChanged(object sender, TextChangedEventArgs e) =>
        LinkHint.Visibility = string.IsNullOrWhiteSpace(LinkInput.Text) ? Visibility.Visible : Visibility.Collapsed;

    private void LinkInput_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter)
        {
            return;
        }

        e.Handled = true;
        _ = ImportLinkAsync();
    }

    private async void AddLinkButton_Click(object sender, RoutedEventArgs e) => await ImportLinkAsync();

    private async Task ImportLinkAsync()
    {
        if (_importing)
        {
            return;
        }

        var validation = LinkValidator.Validate(LinkInput.Text);
        if (!validation.IsValid)
        {
            StatusText.Text = validation.Error ?? "Link inválido.";
            StatusText.ToolTip = null;
            return;
        }

        _importing = true;
        LinkInput.IsEnabled = false;
        StatusText.Text = validation.IsPlaylist
            ? "Lendo as faixas da playlist no SoundCloud…"
            : "Lendo o link no SoundCloud…";
        StatusText.ToolTip = null;

        try
        {
            var tracks = await _player.ProbeAsync(validation.NormalizedUrl);
            var firstIndex = _queue.Items.Count;
            var added = 0;
            foreach (var track in tracks)
            {
                if (string.IsNullOrWhiteSpace(track.PermalinkUrl))
                {
                    continue;
                }

                _queue.Add(track);
                added++;
            }

            if (added == 0)
            {
                StatusText.Text = "Nenhuma faixa tocável foi encontrada nesse link.";
                return;
            }

            LinkInput.Clear();
            StatusText.Text = added == 1
                ? "Faixa adicionada à fila."
                : $"{added} faixas adicionadas à fila.";

            if (_queue.Current is null)
            {
                var first = _queue.Select(firstIndex);
                if (first is not null)
                {
                    await PlayTrackAsync(first, autoPlay: false);
                }
            }
        }
        catch (Exception exception) when (exception is WidgetProbeException or TimeoutException)
        {
            StatusText.Text = exception.Message;
            StatusText.ToolTip = exception.Message;
        }
        catch (Exception exception)
        {
            StatusText.Text = "Não foi possível adicionar esse link agora. Tente novamente.";
            StatusText.ToolTip = exception.Message;
        }
        finally
        {
            _importing = false;
            LinkInput.IsEnabled = true;
            LinkInput.Focus();
        }
    }

    private void SettingsButton_Click(object sender, RoutedEventArgs e) =>
        SettingsPanel.Visibility = SettingsPanel.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;

    private void CloseSettingsButton_Click(object sender, RoutedEventArgs e) => SettingsPanel.Visibility = Visibility.Collapsed;

    private void AttributionLink_RequestNavigate(object sender, System.Windows.Navigation.RequestNavigateEventArgs e)
    {
        if (AttributionLink.NavigateUri is null)
        {
            StatusText.Text = "Toque uma faixa para abrir o link dela no SoundCloud.";
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo(AttributionLink.NavigateUri.AbsoluteUri) { UseShellExecute = true });
        }
        catch (Exception)
        {
            StatusText.Text = "Não foi possível abrir o link no navegador.";
        }

        e.Handled = true;
    }

    private void ShowPlaybackError(Exception exception)
    {
        SetPlaying(false);
        StatusText.Text = exception is WidgetProbeException or TimeoutException
            ? exception.Message
            : "Não foi possível falar com o SoundCloud agora. Tente novamente.";
        StatusText.ToolTip = exception.Message;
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

    private static string FormatTime(double milliseconds)
    {
        if (milliseconds <= 0 || double.IsNaN(milliseconds))
        {
            return "0:00";
        }

        var time = TimeSpan.FromSeconds(Math.Round(milliseconds / 1000));
        return time.TotalHours >= 1
            ? $"{(int)time.TotalHours}:{time.Minutes:00}:{time.Seconds:00}"
            : $"{time.Minutes}:{time.Seconds:00}";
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
