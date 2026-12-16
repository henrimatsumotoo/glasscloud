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
using Microsoft.Web.WebView2.Wpf;

namespace GlassCloud;

public partial class MainWindow : Window
{
    private const double PreviousRestartThresholdMs = 3000;

    private readonly PlayQueue _queue = new();
    private readonly SpringAnimator.SpringTrack _scroll;
    private readonly DispatcherTimer _sleepDisplayTimer;
    private readonly DispatcherTimer _settingsTimer;
    private readonly AppSettings _settings;
    private WidgetPlayer _player;
    private WebView2 _webView = new();
    private readonly DispatcherTimer _releaseWidgetTimer = new() { Interval = TimeSpan.FromSeconds(30) };
    private ScrollViewer? _queueScrollViewer;
    private bool _scrolling;
    private double _latestPositionMs;
    private double _durationMs;
    private long _lastProgressAt = Stopwatch.GetTimestamp();
    private long _lastProgressFrame;
    private double _shownElapsed = -1, _shownRemaining = -1;
    private bool _isPlaying;
    private bool _syncingProgress;
    private bool _userSeeking;
    private bool _entered;
    private bool _closingAnimation;
    private bool _allowClose;
    private bool _importing;
    private bool _summaryPending;
    private int _playId;
    private int _activeRequestId = -1;
    private bool _playerReady;
    private readonly DispatcherTimer _progressTimer = new(DispatcherPriority.Background);
    private bool _restoringSettings;
    private Track? _loadedTrack;
    private NowPlayingState? _nowPlaying;
    private NowPlayingState? _nowPlayingHold;
    private readonly SimulatedSpectrumSource _spectrumSource = new();
    private readonly LoopbackSpectrumSource _loopbackSource = new();
    private SpectrumPalette? _coverPalette;
    private DateTimeOffset _loadingSince;
    private readonly DispatcherTimer _loadingTimer = new() { Interval = TimeSpan.FromMilliseconds(550) };

    public MainWindow()
    {
        InitializeComponent();
        QueueList.ItemsSource = _queue.Items;
        QueueTab.Checked += LibraryTab_Checked;
        FavoritesTab.Checked += LibraryTab_Checked;
        _queue.Items.CollectionChanged += QueueItems_CollectionChanged;

        _scroll = _motionClock.Track(.31, .9);
        _motionClock.Bind(now =>
        {
            if (!_scrolling || _queueScrollViewer is null) return;
            _queueScrollViewer.ScrollToVerticalOffset(_scroll.Evaluate(now));
            _scrolling = !_scroll.IsSettled(now);
        });
        _sleepDisplayTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(.5) };
        _sleepDisplayTimer.Tick += (_, _) => UpdateSleepTimer();
        _progressTimer.Tick += ProgressFrame;

        _player = CreateWidgetPlayer();
        _releaseWidgetTimer.Tick += ReleaseIdleWidget;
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
        Closing += (_, _) =>
        {
            Spectrum.SpectrumSource = null;
            _loopbackSource.Stop();
        };
        InitializeButtonMotion();
        InitializePlayerMotion();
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
                AcrylicFallback.Background = new SolidColorBrush(Color.FromRgb(11, 11, 12));
            }
        }
        catch (Exception exception) when (exception is DllNotFoundException or EntryPointNotFoundException or ExternalException)
        {
            AcrylicFallback.Background = new SolidColorBrush(Color.FromRgb(11, 11, 12));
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

        var restored = _queue.Current;
        if (restored is null)
        {
            StatusText.Text = "Adicione músicas do computador ou do SoundCloud.";
            return;
        }
        if (!restored.IsLocal && ShowWidgetCheck.IsChecked != true)
        {
            // A fila salva já tem os dados para mostrar a faixa antes do primeiro play.
            UpdateProgress(0);
            StatusText.Text = "Pronta para tocar.";
            return;
        }
        await PlayTrackAsync(restored, autoPlay: false);
    }

    private WidgetPlayer CreateWidgetPlayer()
    {
        WidgetHost.Children.Insert(0, _webView);
        var player = new WidgetPlayer(_webView);
        player.Ready += Player_Ready;
        player.StateChanged += Player_StateChanged;
        player.Finished += Player_Finished;
        player.SoundChanged += Player_SoundChanged;
        player.ErrorOccurred += Player_ErrorOccurred;
        return player;
    }

    private void ScheduleWidgetRelease()
    {
        _releaseWidgetTimer.Stop();
        if (_playerReady && !_importing && !_closingAnimation && _activeRequestId < 0)
            _releaseWidgetTimer.Start();
    }

    private void ReleaseIdleWidget(object? sender, EventArgs e)
    {
        _releaseWidgetTimer.Stop();
        if (_activeRequestId >= 0 || _importing || _closingAnimation) return;
        _playerReady = false;
        WidgetHost.Children.Remove(_webView);
        _player.Dispose();
        _webView = new WebView2();
        WidgetPlaceholder.Visibility = Visibility.Visible;
        _player = CreateWidgetPlayer();
    }

    private async Task EnsurePlayerAsync()
    {
        _releaseWidgetTimer.Stop();
        if (_playerReady) return;
        await _player.InitializeAsync();
        await _player.SetVolumeAsync(VolumeSlider.Value);
        _playerReady = true;
    }

    private static DoubleAnimation EntranceScaleAnimation() => new(0.98, 1, TimeSpan.FromMilliseconds(420))
    {
        EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
    };

    private void Window_Closing(object? sender, CancelEventArgs e)
    {
        if (_allowClose)
        {
            _settingsTimer.Stop();
            SaveSettingsNow();
            _sleepDisplayTimer.Stop();
            _releaseWidgetTimer.Stop();
            _playLoaderDelay.Stop();
            _progressTimer.Stop();
            _motionClock.Dispose();
            CloseLocal();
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
        UpdateProgressClock();
    }

    /// <summary>
    /// Maximizado/restaurado, minimizado ou oculto: a view liga e desliga o relógio de quadros
    /// sozinha, mas a fonte também precisa saber para não calcular nada à toa.
    /// </summary>
    private void RefreshSpectrum()
    {
        var hidden = _compact || WindowState == WindowState.Minimized || !IsVisible || ShowSpectrumCheck.IsChecked != true;
        _spectrumSource.Suspend = hidden;
        _spectrumSource.IsPlaying = _isPlaying;
        _spectrumSource.Volume = VolumeSlider.Value / 100;
        _loopbackSource.Suspend = hidden;
        _loopbackSource.IsPlaying = _spectrumSource.IsPlaying;

        if (!hidden && _isPlaying && LoopbackSourceRadio.IsChecked == true && !_closingAnimation)
        {
            _loopbackSource.Start();
            ShowSpectrumFallbackNote();
        }
        else _loopbackSource.Stop();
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

        ArmPlayLoader();
        try
        {
            if (_local is not null)
            {
                if (_isPlaying) await PauseCurrentAsync();
                else
                {
                    _local.Play();
                    SetPlaying(true);
                }
                return;
            }
            if (_isPlaying)
            {
                // O widget continua um instante tocando: a interface já mostra a pausa pedida.
                HoldNowPlaying(false);
                StartLoadingMonitor();
                await _player.PauseAsync();
                return;
            }

            var track = _loadedTrack ?? _queue.Current ?? _queue.Select(0);
            if (track is null)
            {
                StatusText.Text = "Adicione uma música para começar.";
                return;
            }

            if (!ReferenceEquals(track, _loadedTrack))
            {
                await PlayTrackAsync(track, autoPlay: true, startMs: _latestPositionMs);
                return;
            }

            HoldNowPlaying(true);
            StartLoadingMonitor();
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

        _nowPlaying = (_nowPlaying ?? NowPlayingState.Loaded(_loadedTrack)).With(playing: playing, positionMs: _latestPositionMs);
        _nowPlayingHold = _nowPlaying;
        SetPlaying(playing);
    }
    private async Task PlayTrackAsync(Track track, bool autoPlay, double startMs = 0)
    {
        var playId = ++_playId;
        try
        {
            _loadingTimer.Stop();
            _nowPlayingHold = null;
            CloseLocal();
            var wasOnline = _activeRequestId >= 0;
            _activeRequestId = -1;
            _loadedTrack = null;
            int requestId = -1;
            if (track.IsLocal)
            {
                if (wasOnline) await _player.PauseAsync();
                if (playId != _playId) return;
                OpenLocal(track);
                ScheduleWidgetRelease();
            }
            else
            {
                await EnsurePlayerAsync();
                if (playId != _playId || _closingAnimation) return;
                requestId = await _player.LoadAsync(track.PermalinkUrl, autoPlay, startMs);
                if (playId != _playId && _queue.Current?.IsLocal == true) await _player.PauseAsync();
            }
            if (playId != _playId)
            {
                return;
            }

            _activeRequestId = requestId;
            _loadedTrack = track;
            _nowPlaying = NowPlayingState.Loaded(track).With(playing: autoPlay);
            _nowPlayingHold = autoPlay && !track.IsLocal ? _nowPlaying : null;
            ShowTrack(track);
            _latestPositionMs = startMs;
            _lastProgressAt = Stopwatch.GetTimestamp();
            _durationMs = track.DurationMs;
            UpdateProgress(startMs);
            if (autoPlay) _local?.Play();
            SetPlaying(autoPlay);
            SelectCurrentInLibrary(scroll: true);
            if (!autoPlay)
            {
                StatusText.Text = "Pronta para tocar.";
            }

            ScheduleSettingsSave();
            if (autoPlay && !track.IsLocal)
            {
                StartLoadingMonitor();
            }
        }
        catch (Exception exception)
        {
            if (playId == _playId)
            {
                if (track.IsLocal)
                {
                    CloseLocal();
                    _loadedTrack = null;
                    ShowTrack(track);
                    UpdateProgress(0);
                }
                ShowPlaybackError(exception);
            }
        }
    }

    private void AnimateCover(bool playing)
    {
        var scale = new DoubleAnimation(playing ? 1.0 : .965, TimeSpan.FromMilliseconds(260))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };
        CoverScale.BeginAnimation(ScaleTransform.ScaleXProperty, scale);
        CoverScale.BeginAnimation(ScaleTransform.ScaleYProperty, scale);
    }

    private void Player_Ready(object? sender, int requestId)
    {
        WidgetPlaceholder.Visibility = Visibility.Collapsed;
    }

    /// <summary>
    /// Confirma o estado solicitado enquanto o SoundCloud carrega a faixa.
    /// </summary>
    private void StartLoadingMonitor()
    {
        _loadingSince = DateTimeOffset.UtcNow;
        _loadingTimer.Stop();
        _loadingTimer.Start();
    }

    private async void LoadingTimer_Tick(object? sender, EventArgs e)
    {
        var elapsed = DateTimeOffset.UtcNow - _loadingSince;
        var pending = _nowPlayingHold;
        if (pending is null || elapsed > TimeSpan.FromSeconds(20))
        {
            _loadingTimer.Stop();
            if (pending is not null)
            {
                _nowPlayingHold = null;
                SetPlaying(_player.IsDocumentPlayingAudio);
                StatusText.Text = "O SoundCloud demorou para responder. Tente novamente.";
            }
            return;
        }

        var expected = pending.Playing;

        // Pergunta o estado ao próprio widget: não gera evento, só confirma o que queremos.
        try
        {
            var state = await _player.QueryStateAsync();
            if (!ReferenceEquals(_nowPlayingHold, pending))
            {
                return;
            }

            var confirmed = expected ? state.Playing : !state.Playing;
            if (confirmed)
            {
                _nowPlayingHold = null;
                _loadingTimer.Stop();
                _latestPositionMs = expected ? state.PositionMs : _latestPositionMs;
                _lastProgressAt = Stopwatch.GetTimestamp();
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
        AttributionText.Visibility = track.IsLocal ? Visibility.Collapsed : Visibility.Visible;
        EditCurrent.Visibility = track.IsLocal ? Visibility.Visible : Visibility.Collapsed;
        ApplyShowWidget();
        CurrentTitleText.Text = string.IsNullOrWhiteSpace(track.Title) ? "Faixa sem título" : track.Title;
        CurrentArtistText.Text = string.IsNullOrWhiteSpace(track.Artist) ? "Artista não informado" : track.Artist;
        _durationMs = track.DurationMs;
        DurationText.ToolTip = FormatTime(_durationMs);
        UpdateTimeLabels(ProgressSlider.Value);
        AttributionLink.NavigateUri = Uri.TryCreate(track.PermalinkUrl, UriKind.Absolute, out var uri)
            ? uri
            : null;
        UpdateArtwork(track.ArtUrl);
        RefreshFavorite();
    }

    private void Player_StateChanged(object? sender, WidgetEventArgs<WidgetState> e)
    {
        if (e.RequestId != _activeRequestId)
        {
            return;
        }

        // O último progresso pode chegar depois do clique em pausar.
        if (_nowPlayingHold is { Playing: false } && e.Value.Playing) return;
        _nowPlayingHold = null;
        _latestPositionMs = e.Value.PositionMs;
        if (e.Value.DurationMs > 0)
        {
            _durationMs = e.Value.DurationMs;
        }

        _lastProgressAt = Stopwatch.GetTimestamp();
        if (_isPlaying != e.Value.Playing) SetPlaying(e.Value.Playing);
        if (!_userSeeking)
        {
            if (!_isPlaying || Math.Abs(ProgressSlider.Value - _latestPositionMs) > 500)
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
                _lastProgressAt = Stopwatch.GetTimestamp();
                UpdateProgress(0);
                await SeekCurrentAsync(0);
                if (_local is not null) _local.Play();
                else await _player.PlayAsync();
                return;
            }

            var next = _queue.Next(fromFinish: true);
            if (next is null)
            {
                SetPlaying(false);
                _latestPositionMs = _durationMs;
                UpdateProgress(_durationMs);
                StatusText.Text = "Fim da fila.";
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
        if (_queue.Current?.IsLocal == true) return;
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
        var changed = _isPlaying != playing;
        _isPlaying = playing;
        PlaybackLabel.Text = playing ? "Agora tocando" : _loadedTrack is null ? "Player" : "Em pausa";

        RefreshSpectrum();
        UpdateProgressClock();
        if (changed)
        {
            _pauseMorph.SetTarget(playing ? 1 : 0);
            AnimateCover(playing);
        }
        if (playing)
        {
            StatusText.Text = _local is null ? "Tocando no SoundCloud." : "Tocando do computador.";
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
        if (CurrentArtworkImage.Source is BitmapImage existing && existing.UriSource?.AbsoluteUri == candidate)
            return;
        _coverPalette = null;
        ApplySpectrumPalette();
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
            image.DownloadCompleted += (_, _) => UpdateCoverPalette(image);
            image.DownloadFailed += (_, _) =>
            {
                if (CurrentArtworkImage.Source == image) UpdateArtwork(string.Empty);
            };
            image.BeginInit();
            image.UriSource = uri;
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.DecodePixelWidth = 512;
            image.EndInit();
            CurrentArtworkImage.Source = image;
            AmbientImage.Source = image;
            CoverFallbackIcon.Visibility = Visibility.Collapsed;
            if (!image.IsDownloading) UpdateCoverPalette(image);
        }
        catch (Exception exception) when (exception is IOException or NotSupportedException or UriFormatException)
        {
            CurrentArtworkImage.Source = null;
            AmbientImage.Source = null;
            CoverFallbackIcon.Visibility = Visibility.Visible;
        }
    }

    private void UpdateCoverPalette(BitmapImage image)
    {
        if (CoverColorsRadio.IsChecked != true || CurrentArtworkImage.Source != image ||
            image.PixelWidth == 0 || image.PixelHeight == 0) return;
        try
        {
            // Reduz a capa a uma amostra de cor sem percorrer todos os pixels em C#.
            var sample = new TransformedBitmap(image,
                new ScaleTransform(1d / image.PixelWidth, 1d / image.PixelHeight));
            var rgb = new FormatConvertedBitmap(sample, PixelFormats.Bgr32, null, 0);
            var pixel = new byte[4];
            rgb.CopyPixels(new Int32Rect(0, 0, 1, 1), pixel, 4, 0);
            _coverPalette = SpectrumPalette.FromDominant(Color.FromRgb(pixel[2], pixel[1], pixel[0]));
            ApplySpectrumPalette();
        }
        catch (Exception ex) when (ex is NotSupportedException or InvalidOperationException or ArgumentException or IOException or COMException)
        {
            // A capa pode continuar visível mesmo quando a conversão de cores falha.
            _coverPalette = null;
            ApplySpectrumPalette();
        }
    }

    private void UpdateProgressClock()
    {
        _progressTimer.Stop();
        if (!_isPlaying || _island || WindowState == WindowState.Minimized) return;
        _lastProgressFrame = Stopwatch.GetTimestamp();
        // Um quarto de pixel por atualização já mantém o avanço suave em faixas longas.
        var width = _compact ? 444 : Math.Max(1, ProgressSlider.ActualWidth);
        _progressTimer.Interval = TimeSpan.FromMilliseconds(Math.Clamp(_durationMs / (4 * width), 16, 100));
        _progressTimer.Start();
        ProgressFrame(this, EventArgs.Empty);
    }

    private void ProgressFrame(object? sender, EventArgs e)
    {
        if (_userSeeking || _nowPlayingHold is not null || WindowState == WindowState.Minimized) return;
        if (_local is not null)
        {
            _latestPositionMs = _local.PositionMs;
            UpdateProgress(_latestPositionMs);
            return;
        }
        var now = Stopwatch.GetTimestamp();
        var target = _latestPositionMs + Stopwatch.GetElapsedTime(_lastProgressAt, now).TotalMilliseconds;
        var dt = Stopwatch.GetElapsedTime(_lastProgressFrame, now).TotalMilliseconds;
        _lastProgressFrame = now;
        // Amortece pequenas variações na entrega dos eventos de áudio sem atrasar saltos de faixa.
        var predicted = ProgressSlider.Value + dt;
        if (dt < 100 && Math.Abs(predicted - target) < 150)
            target += (predicted - target) * Math.Exp(-dt / 150);
        UpdateProgress(_durationMs > 0 ? Math.Min(target, _durationMs) : 0);
    }

    private void UpdateTimeLabels(double positionMs)
    {
        var elapsed = Math.Round(positionMs / 1000);
        var remaining = Math.Round(Math.Max(0, _durationMs - positionMs) / 1000);
        if (_shownElapsed != elapsed) PositionText.Text = FormatTime(positionMs);
        if (_shownRemaining != remaining) DurationText.Text = "−" + FormatTime(Math.Max(0, _durationMs - positionMs));
        _shownElapsed = elapsed;
        _shownRemaining = remaining;
    }

    private void UpdateProgress(double positionMs)
    {
        _syncingProgress = true;
        try
        {
            ProgressSlider.Maximum = _durationMs > 0 ? _durationMs : 100;
            ProgressSlider.Value = Math.Clamp(positionMs, 0, ProgressSlider.Maximum);
            ProgressSlider.IsEnabled = _durationMs > 0;
            UpdateTimeLabels(positionMs);
        }
        finally
        {
            _syncingProgress = false;
            UpdateRail();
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
        UpdateTimeLabels(_latestPositionMs);
    }

    private async void ProgressSlider_KeyUp(object sender, KeyEventArgs e)
    {
        if (e.Key is Key.Left or Key.Right or Key.Home or Key.End or Key.PageUp or Key.PageDown)
        {
            _latestPositionMs = ProgressSlider.Value;
            UpdateTimeLabels(_latestPositionMs);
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
        _lastProgressAt = Stopwatch.GetTimestamp();
        try
        {
            await SeekCurrentAsync(_latestPositionMs);
        }
        catch (Exception exception)
        {
            ShowPlaybackError(exception);
        }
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
        if (VolumeSlider.Value > 0) _lastVolume = VolumeSlider.Value;
        MuteButton.Content = VolumeSlider.Value > 0 ? "\uE767" : "\uE74F";
        MuteButton.ToolTip = VolumeSlider.Value > 0 ? "Silenciar (M)" : "Restaurar volume (M)";
        VolumeText.Text = ((int)VolumeSlider.Value).ToString();
        if (_compact) UpdateRail();
        ScheduleSettingsSave();
        _spectrumSource.Volume = VolumeSlider.Value / 100;
        if (_local is not null) _local.Volume = VolumeSlider.Value / 100;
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
                _lastProgressAt = Stopwatch.GetTimestamp();
                UpdateProgress(0);
                await SeekCurrentAsync(0);
                return;
            }

            var previous = _queue.Previous();
            if (previous is null)
            {
                await SeekCurrentAsync(0);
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
                StatusText.Text = "Esta é a última faixa da fila.";
                return;
            }

            await PlayTrackAsync(next, autoPlay: _isPlaying);
        }
        catch (Exception exception)
        {
            ShowPlaybackError(exception);
        }
    }

    private void QueueList_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is DependencyObject source &&
            ItemsControl.ContainerFromElement(QueueList, source) is ListBoxItem)
            PlaySelection();
    }

    private async void PlaySelection()
    {
        if (QueueList.SelectedItem is not Track track)
        {
            return;
        }

        var index = ShowingFavorites ? QueueFavorite(track) : _queue.Items.IndexOf(track);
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
            await PauseCurrentAsync();
            _activeRequestId = -1;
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
            await PauseCurrentAsync();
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
        CloseLocal();
        EditCurrent.Visibility = Visibility.Collapsed;
        AttributionText.Visibility = Visibility.Collapsed;
        ApplyShowWidget();
        _loadingTimer.Stop();
        _nowPlayingHold = null;
        _nowPlaying = null;
        _loadedTrack = null;
        RefreshFavorite();
        _activeRequestId = -1;
        ScheduleWidgetRelease();
        _latestPositionMs = 0;
        _durationMs = 0;
        SetPlaying(false);
        UpdateProgress(0);
        CurrentTitleText.Text = "Nada tocando ainda";
        CurrentArtistText.Text = "Adicione uma música para começar";
        AttributionLink.NavigateUri = null;
        _coverPalette = null;
        ApplySpectrumPalette();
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
            ? new SolidColorBrush(Color.FromArgb(0x36, 255, 255, 255))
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
            ? new SolidColorBrush(Color.FromArgb(0x36, 255, 255, 255))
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
        if (_restoringSettings) return;
        if (!_summaryPending)
        {
            _summaryPending = true;
            Dispatcher.InvokeAsync(() =>
            {
                _summaryPending = false;
                UpdateQueueSummary();
            });
        }
        ScheduleSettingsSave();
    }

    private async void ShowWidgetCheck_Click(object sender, RoutedEventArgs e)
    {
        ApplyShowWidget();
        ScheduleSettingsSave();
        if (ShowWidgetCheck.IsChecked == true && _loadedTrack is null && _queue.Current is { IsLocal: false } track)
            await PlayTrackAsync(track, autoPlay: false, startMs: _latestPositionMs);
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
        _loopbackSource.SetBandCount(Spectrum.BarCount);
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

        if (_coverPalette is null && CurrentArtworkImage.Source is BitmapImage { IsDownloading: false } image)
            UpdateCoverPalette(image);
        ApplySpectrumPalette();
        ScheduleSettingsSave();
    }

    /// <summary>
    /// Ligar a fonte real é a única ação que abre o dispositivo de captura, então o aviso
    /// aparece junto com a escolha — não depois.
    /// </summary>
    private void ApplySpectrumSource()
    {
        var loopback = LoopbackSourceRadio?.IsChecked == true;
        SpectrumWarningText.Visibility = loopback ? Visibility.Visible : Visibility.Collapsed;
        SpectrumSourceNote.Text = loopback
            ? "Analisa a saída do sistema em tempo real. Só as magnitudes ficam em memória."
            : SimulatedSpectrumSource.Label;

        _loopbackSource.SetBandCount(Spectrum.BarCount);
        ApplySpectrumVisibility();
    }

    private void ApplySpectrumVisibility()
    {
        var visible = ShowSpectrumCheck.IsChecked == true;
        Spectrum.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
        SpectrumRowDefinition.Height = visible ? new GridLength(60) : new GridLength(0);
        Spectrum.SpectrumSource = visible ? ActiveSpectrumSource : null;
        RefreshSpectrum();
    }

    /// <summary>
    /// Dispositivo sumiu ou driver falhou enquanto a fonte real estava ligada: avisa baixinho
    /// no painel e volta para a simulada, sem caixa de diálogo no meio da música.
    /// </summary>
    private void ShowSpectrumFallbackNote()
    {
        if (LoopbackSourceRadio?.IsChecked == true && !_loopbackSource.IsAvailable)
        {
            SpectrumSourceNote.Text = _loopbackSource.Status
                ?? "Usando o espectro simulado.";
            Spectrum.SpectrumSource = _spectrumSource;
        }
    }

    /// <summary>A fonte escolhida no painel, já com o fallback aplicado.</summary>
    private ISpectrumSource ActiveSpectrumSource =>
        LoopbackSourceRadio?.IsChecked == true && _loopbackSource.IsAvailable ? _loopbackSource : _spectrumSource;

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
        Spectrum.Palette = useCover && _coverPalette is not null ? _coverPalette : SpectrumPalette.White;
    }

    private void ApplyShowWidget() =>
        WidgetArea.Visibility = !_compact && _queue.Current?.IsLocal != true && ShowWidgetCheck.IsChecked == true
            ? Visibility.Visible : Visibility.Collapsed;

    private void AmbientLayer_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        var radius = Math.Max(0, PlayerPanel.CornerRadius.TopLeft - PlayerPanel.BorderThickness.Left);
        AmbientLayer.Clip = new RectangleGeometry(new Rect(e.NewSize), radius, radius);
    }

    private void ApplyAmbientGlow() =>
        AmbientLayer.Visibility = AmbientGlowCheck.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;

    private void RestoreSettings()
    {
        _restoringSettings = true;
        try
        {
            var saved = SettingsStore.Load(SettingsStore.DefaultPath);
            _settings.Queue = saved.Queue;
            foreach (var favorite in saved.Favorites) _favorites.Add(favorite);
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
            ApplySpectrumPalette();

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
                    StatusText.Text = "Carregando faixa…";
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
            _settings.Favorites = _favorites.ToList();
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

    private void ClearFilter_Click(object sender, RoutedEventArgs e)
    {
        FilterInput.Clear();
        FilterInput.Focus();
    }

    private void FilterInput_TextChanged(object sender, TextChangedEventArgs e)
    {
        ApplyLibraryFilter();
    }

    private void ApplyLibraryFilter()
    {
        var term = FilterInput.Text.Trim();
        FilterHint.Visibility = term.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        ClearFilter.Visibility = term.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        QueueList.Items.Filter = term.Length == 0 ? null : item => item is Track track &&
            (track.Title?.Contains(term, StringComparison.CurrentCultureIgnoreCase) == true ||
             track.Artist?.Contains(term, StringComparison.CurrentCultureIgnoreCase) == true);
        SelectCurrentInLibrary(scroll: false);
        _scrolling = false;
        _queueScrollViewer?.ScrollToTop();
        UpdateQueueSummary();
    }

    private double _lastVolume = 70;

    private void MuteButton_Click(object sender, RoutedEventArgs e) =>
        VolumeSlider.Value = VolumeSlider.Value > 0 ? 0 : _lastVolume;

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (HandleCommandKey(e)) return;
        if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.O)
        {
            if (!e.IsRepeat) OpenLocal_Click(sender, e);
        }
        else if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.I && _compact)
        {
            if (!e.IsRepeat) IslandButton_Click(sender, e);
        }
        else if (_compact && e.Key == Key.V && !e.IsRepeat && Keyboard.Modifiers == ModifierKeys.None)
        {
            if (_island) IslandButton_Click(sender, e);
            PopVolume_Click(sender, e);
        }
        else if (e.Key == Key.Escape && _compact)
        {
            if (_volumeMode) PopVolume_Click(sender, e);
            else ToggleCompact();
        }
        else if (e.Key == Key.Escape && SettingsPanel.IsVisible)
        {
            SettingsPanel.Visibility = Visibility.Collapsed;
        }
        else if (Keyboard.Modifiers == ModifierKeys.Control && e.OriginalSource is TextBox && e.Key is Key.Left or Key.Right)
            return;
        else if (Keyboard.Modifiers == ModifierKeys.Control && e.Key is Key.M or Key.D or Key.Left or Key.Right)
        {
            if (!e.IsRepeat)
            {
                switch (e.Key)
                {
                    case Key.M: ToggleCompact(); break;
                    case Key.D: FavoriteButton_Click(sender, e); break;
                    case Key.Left: PreviousButton_Click(sender, e); break;
                    case Key.Right: NextButton_Click(sender, e); break;
                    default: return;
                }
            }
        }
        else if (Keyboard.Modifiers == ModifierKeys.Control && e.Key is Key.F or Key.L)
        {
            if (_compact) ToggleCompact();
            SettingsPanel.Visibility = Visibility.Collapsed;
            var field = e.Key == Key.F ? FilterInput : LinkInput;
            field.Focus();
            field.SelectAll();
        }
        else if (e.Key == Key.Escape && FilterInput.IsKeyboardFocused)
        {
            FilterInput.Clear();
            QueueList.Focus();
        }
        else if (Keyboard.Modifiers != ModifierKeys.None || e.OriginalSource is TextBox || SettingsPanel.IsVisible)
            return;
        else if (e.Key == Key.M && !e.IsRepeat)
            MuteButton_Click(sender, e);
        else if (e.Key == Key.Space && !e.IsRepeat && e.OriginalSource is not RadioButton)
            PlayButton_Click(sender, e);
        else if (e.Key == Key.Enter && QueueList.IsKeyboardFocusWithin && e.OriginalSource is ListBoxItem && !e.IsRepeat)
            PlaySelection();
        else
            return;

        e.Handled = true;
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
            await EnsurePlayerAsync();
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

            QueueTab.IsChecked = true;
            LinkInput.Clear();
            FilterInput.Clear();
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
            ScheduleWidgetRelease();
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
        if (_queue.Current?.IsLocal == true)
        {
            StatusText.Text = exception is FileNotFoundException
                ? "Arquivo não encontrado. Confira a pasta de origem."
                : "Não foi possível reproduzir o arquivo local.";
            StatusText.ToolTip = exception.Message;
            return;
        }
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

        if (!_scrolling) _scroll.Snap(_queueScrollViewer.VerticalOffset);
        var target = Math.Clamp(_scroll.Target - e.Delta * .7, 0, _queueScrollViewer.ScrollableHeight);
        if (target != _scroll.Target)
        {
            _scrolling = true;
            _scroll.SetTarget(target);
        }
        e.Handled = true;
    }

    private static string FormatTime(double milliseconds) => Track.FormatDuration(milliseconds);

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
