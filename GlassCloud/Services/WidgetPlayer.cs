using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Windows;
using GlassCloud.Models;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace GlassCloud.Services;

/// <summary>
/// Ponte com o widget oficial do SoundCloud dentro de um WebView2.
/// Só conversa com o widget; nunca baixa, extrai ou grava áudio.
/// </summary>
public sealed class WidgetPlayer : IDisposable
{
    private readonly WebView2 _webView;
    private readonly SemaphoreSlim _initializationLock = new(1, 1);
    private readonly Dictionary<int, TaskCompletionSource<IReadOnlyList<Track>>> _pendingProbes = new();
    private readonly Dictionary<int, TaskCompletionSource<WidgetState>> _pendingQueries = new();
    private int _queryId;
    private TaskCompletionSource _bridgeReady = NewCompletionSource();
    private bool _initialized;
    private bool _disposed;
    private int _requestId;

    public WidgetPlayer(WebView2 webView)
    {
        _webView = webView;
    }

    public event EventHandler<int>? Ready;
    public event EventHandler<WidgetEventArgs<WidgetState>>? StateChanged;
    public event EventHandler<int>? Finished;
    public event EventHandler<WidgetEventArgs<Track>>? SoundChanged;
    public event EventHandler<string>? ErrorOccurred;

    public async Task InitializeAsync()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_initialized)
        {
            return;
        }

        await _initializationLock.WaitAsync();
        try
        {
            if (_initialized)
            {
                return;
            }

            var localDirectory = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GlassCloud");
            var siteDirectory = Path.Combine(localDirectory, "site");
            Directory.CreateDirectory(siteDirectory);
            await File.WriteAllTextAsync(Path.Combine(siteDirectory, "player.html"), PlayerHtml.Value);

            var options = new CoreWebView2EnvironmentOptions("--autoplay-policy=no-user-gesture-required");
            var environment = await CoreWebView2Environment.CreateAsync(
                userDataFolder: Path.Combine(localDirectory, "webview2"),
                options: options);
            await _webView.EnsureCoreWebView2Async(environment);
            _webView.CoreWebView2.SetVirtualHostNameToFolderMapping(
                "glass.local", siteDirectory, CoreWebView2HostResourceAccessKind.Allow);
            _webView.CoreWebView2.Settings.AreDefaultContextMenusEnabled = false;
            _webView.CoreWebView2.Settings.AreDevToolsEnabled = false;
            _webView.CoreWebView2.Settings.IsStatusBarEnabled = false;
            _webView.CoreWebView2.WebMessageReceived += OnWebMessageReceived;
            _webView.Source = new Uri("https://glass.local/player.html");

            await _bridgeReady.Task.WaitAsync(TimeSpan.FromSeconds(25));
            _initialized = true;
        }
        catch (Exception exception)
        {
            ErrorOccurred?.Invoke(this, $"Não foi possível iniciar o widget: {exception.Message}");
            throw;
        }
        finally
        {
            _initializationLock.Release();
        }
    }

    public async Task<int> LoadAsync(string url, bool autoPlay, double startMs = 0)
    {
        var requestId = Interlocked.Increment(ref _requestId);
        await SendAsync(new WidgetCommand("load", url, autoPlay, requestId, startMs));
        return requestId;
    }

    /// <summary>
    /// Carrega um link num widget invisível só para ler as faixas (getSounds),
    /// sem interromper a reprodução atual.
    /// </summary>
    public async Task<IReadOnlyList<Track>> ProbeAsync(string url)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        await InitializeAsync();

        var requestId = Interlocked.Increment(ref _requestId);
        var completion = new TaskCompletionSource<IReadOnlyList<Track>>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        lock (_pendingProbes)
        {
            _pendingProbes[requestId] = completion;
        }

        try
        {
            await SendAsync(new WidgetCommand("probe", url, RequestId: requestId));
            return await completion.Task.WaitAsync(TimeSpan.FromSeconds(30));
        }
        catch (TimeoutException)
        {
            throw new TimeoutException(
                "O SoundCloud demorou para responder. Verifique sua conexão e tente novamente.");
        }
        finally
        {
            lock (_pendingProbes)
            {
                _pendingProbes.Remove(requestId);
            }
        }
    }

    /// <summary>
    /// Pergunta o estado atual ao widget (isPlaying + getPosition). É a mesma chamada que o
    /// player nativo do SoundCloud faz; nunca gera estado nem toca nada.
    /// </summary>
    public async Task<WidgetState> QueryStateAsync(TimeSpan? timeout = null)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        await InitializeAsync();

        var slot = Interlocked.Increment(ref _queryId);
        var completion = new TaskCompletionSource<WidgetState>(TaskCreationOptions.RunContinuationsAsynchronously);
        lock (_pendingQueries)
        {
            _pendingQueries[slot] = completion;
        }

        try
        {
            await SendAsync(new WidgetCommand("state", Slot: slot));
            return await completion.Task.WaitAsync(timeout ?? TimeSpan.FromSeconds(3));
        }
        finally
        {
            lock (_pendingQueries)
            {
                _pendingQueries.Remove(slot);
            }
        }
    }


    public Task PlayAsync() => SendAsync(new WidgetCommand("play"));

    public Task PauseAsync() => SendAsync(new WidgetCommand("pause"));

    public Task SeekAsync(double milliseconds) => SendAsync(new WidgetCommand(
        "seek", Milliseconds: Math.Max(0, milliseconds)));

    public Task SetVolumeAsync(double volume)
    {
        var normalizedVolume = (int)Math.Clamp(Math.Round(volume), 0, 100);
        return SendAsync(new WidgetCommand("volume", Volume: normalizedVolume));
    }

    // Consulta de leitura sobre o próprio WebView2 (não é comando para o widget).
    public bool IsDocumentPlayingAudio
    {
        get
        {
            try
            {
                return _initialized && _webView.CoreWebView2?.IsDocumentPlayingAudio == true;
            }
            catch (Exception)
            {
                return false;
            }
        }
    }

    private async Task SendAsync(WidgetCommand command)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        await InitializeAsync();
        var json = JsonSerializer.Serialize(command);
        if (!System.Windows.Application.Current.Dispatcher.CheckAccess())
        {
            await System.Windows.Application.Current.Dispatcher.InvokeAsync(() =>
                _webView.CoreWebView2.PostWebMessageAsJson(json));
            return;
        }

        _webView.CoreWebView2.PostWebMessageAsJson(json);
    }

    private void OnWebMessageReceived(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        try
        {
            using var document = JsonDocument.Parse(e.WebMessageAsJson);
            var root = document.RootElement;
            var type = root.GetProperty("type").GetString();
            var requestId = root.TryGetProperty("requestId", out var id) ? id.GetInt32() : 0;

            switch (type)
            {
                case "ready":
                    _bridgeReady.TrySetResult();
                    Ready?.Invoke(this, requestId);
                    break;
                case "state":
                    var state = new WidgetState(
                        root.GetProperty("playing").GetBoolean(),
                        ReadDouble(root, "positionMs"),
                        ReadDouble(root, "durationMs"));
                    var querySlot = root.TryGetProperty("slot", out var slot) ? slot.GetInt32() : -1;
                    if (querySlot >= 0 && TryCompleteQuery(querySlot, state))
                    {
                        break;
                    }

                    StateChanged?.Invoke(this, new WidgetEventArgs<WidgetState>(requestId, state));
                    break;
                case "finish":
                    Finished?.Invoke(this, requestId);
                    break;
                case "sound":
                    SoundChanged?.Invoke(this, new WidgetEventArgs<Track>(requestId, ReadTrack(root)));
                    break;
                case "sounds":
                    CompleteProbe(root, requestId);
                    break;
                case "error":
                    var message = root.TryGetProperty("message", out var error)
                        ? error.GetString()
                        : "O widget não conseguiu carregar este conteúdo.";
                    if (!TryFailProbe(requestId, message))
                    {
                        ErrorOccurred?.Invoke(this, string.IsNullOrWhiteSpace(message)
                            ? "O widget não conseguiu carregar este conteúdo."
                            : message);
                    }
                    break;
            }
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException or FormatException)
        {
            ErrorOccurred?.Invoke(this, $"Resposta inválida do widget: {exception.Message}");
        }
    }

    private void CompleteProbe(JsonElement root, int requestId)
    {
        TaskCompletionSource<IReadOnlyList<Track>>? completion;
        lock (_pendingProbes)
        {
            if (!_pendingProbes.Remove(requestId, out completion))
            {
                return;
            }
        }

        try
        {
            var tracks = root.GetProperty("items").EnumerateArray().Select(ReadTrack).ToArray();
            completion.TrySetResult(tracks);
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException)
        {
            completion.TrySetException(new WidgetProbeException(
                "O SoundCloud devolveu uma resposta inesperada para esse link."));
        }
    }

    private bool TryCompleteQuery(int slot, WidgetState state)
    {
        TaskCompletionSource<WidgetState>? completion;
        lock (_pendingQueries)
        {
            if (!_pendingQueries.Remove(slot, out completion))
            {
                return false;
            }
        }

        completion.TrySetResult(state);
        return true;
    }

    private bool TryFailProbe(int requestId, string? message)
    {
        TaskCompletionSource<IReadOnlyList<Track>>? completion;
        lock (_pendingProbes)
        {
            if (!_pendingProbes.Remove(requestId, out completion))
            {
                return false;
            }
        }

        completion.TrySetException(new WidgetProbeException(
            string.IsNullOrWhiteSpace(message)
                ? "Faixa privada, bloqueada ou indisponível no SoundCloud."
                : message));
        return true;
    }

    private static Track ReadTrack(JsonElement json) => new()
    {
        Id = ReadString(json, "id"),
        Title = ReadString(json, "title"),
        Artist = ReadString(json, "artist"),
        ArtUrl = ArtworkUrl.Upgrade(ReadString(json, "artworkUrl")),
        PermalinkUrl = ReadString(json, "permalinkUrl"),
        DurationMs = (long)ReadDouble(json, "durationMs")
    };

    private static string ReadString(JsonElement json, string name) =>
        json.TryGetProperty(name, out var property) && property.ValueKind == JsonValueKind.String
            ? property.GetString() ?? string.Empty
            : string.Empty;

    private static double ReadDouble(JsonElement json, string name) =>
        json.TryGetProperty(name, out var property) && property.TryGetDouble(out var value) ? value : 0;

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        if (_webView.CoreWebView2 is not null)
        {
            _webView.CoreWebView2.WebMessageReceived -= OnWebMessageReceived;
        }

        lock (_pendingProbes)
        {
            foreach (var pending in _pendingProbes.Values)
            {
                pending.TrySetException(new ObjectDisposedException(nameof(WidgetPlayer)));
            }

            _pendingProbes.Clear();

            foreach (var pending in _pendingQueries.Values)
            {
                pending.TrySetException(new ObjectDisposedException(nameof(WidgetPlayer)));
            }

            _pendingQueries.Clear();
        }

        _initializationLock.Dispose();
        _webView.Dispose();
    }

    private static TaskCompletionSource NewCompletionSource() =>
        new(TaskCreationOptions.RunContinuationsAsynchronously);

    private sealed record WidgetCommand(
        [property: JsonPropertyName("type")] string Type,
        [property: JsonPropertyName("url")] string? Url = null,
        [property: JsonPropertyName("autoPlay")] bool? AutoPlay = null,
        [property: JsonPropertyName("requestId")] int? RequestId = null,
        [property: JsonPropertyName("ms")] double? Milliseconds = null,
        [property: JsonPropertyName("value")] int? Volume = null,
        [property: JsonPropertyName("slot")] int? Slot = null);

    private static readonly Lazy<string> PlayerHtml = new(() => """
        <!doctype html>
        <html lang="pt-BR">
        <head>
          <meta charset="utf-8">
          <meta name="viewport" content="width=device-width, initial-scale=1">
          <style>
            html, body { margin: 0; width: 100%; height: 100%; overflow: hidden; background: #11141d; }
            #soundcloud-widget { display: block; width: 100%; height: 100%; border: 0; }
            #import-host { position: absolute; left: -10000px; top: 0; width: 320px; height: 200px; }
            #import-host iframe { width: 320px; height: 200px; border: 0; }
          </style>
          <script src="https://w.soundcloud.com/player/api.js"></script>
        </head>
        <body>
          <iframe id="soundcloud-widget" allow="autoplay" title="Player oficial do SoundCloud"></iframe>
          <div id="import-host"></div>
          <script>
            (() => {
              'use strict';

              const playbackFrame = document.getElementById('soundcloud-widget');
              const importHost = document.getElementById('import-host');

              let playbackWidget = null;
              let importWidget = null;
              let importReady = false;
              let pendingProbe = null;
              let probeInFlight = false;

              let activeRequestId = 0;
              let activeUrl = '';
              let currentVolume = 70;
              let lastSound = null;
              let lastPosition = 0;
              let pausedSeek = null;
              let lastPlaying = false;
              let finishSent = false;
              let manualPause = false;
              let endCheck = null;

              function cancelEndCheck() {
                clearTimeout(endCheck);
                endCheck = null;
              }

              function finishPlayback() {
                if (pendingLoad || finishSent || manualPause || pausedSeek !== null) return;
                cancelEndCheck();
                finishSent = true;
                lastPlaying = playbackWidgetPlaying = false;
                if (lastSound) lastPosition = lastSound.durationMs;
                playbackPosition = lastPosition;
                emitState(false, lastPosition);
                post('finish');
              }

              // Alguns finais chegam como PAUSE seguido de posição zero, sem FINISH.
              // Confirme no widget, sem usar o tempo interpolado da interface.
              function checkEnd() {
                const duration = lastSound && lastSound.durationMs;
                if (!duration || duration < 1000 || manualPause || finishSent || pendingLoad ||
                    endCheck !== null || lastPosition < duration - 400) return;
                const request = activeRequestId;
                const timer = endCheck = setTimeout(() => {
                  playbackWidget.isPaused(paused => {
                    if (request !== activeRequestId || timer !== endCheck) return;
                    endCheck = null;
                    if (paused) finishPlayback();
                  });
                }, 850);
              }

              // Estado do player principal, guardado à parte dos eventos da aba de importação.
              let playbackWidgetPlaying = false;
              let playbackPosition = 0;
              let lastProgressSent = 0;
              let pendingLoad = null;
              let readyHandledFor = -1;

              const baseOptions = {
                auto_play: false,
                buying: false,
                sharing: false,
                download: false,
                show_artwork: true,
                show_user: true,
                show_comments: false,
                show_reposts: false,
                show_teaser: false,
                visual: false,
                single_active: false
              };

              function post(type, payload, requestId) {
                if (!window.chrome || !window.chrome.webview) return;
                const message = Object.assign(
                  { type, requestId: requestId === undefined ? activeRequestId : requestId },
                  payload || {});
                window.chrome.webview.postMessage(message);
              }

              function normalizeSound(sound) {
                if (!sound) return null;
                return {
                  id: String(sound.id || sound.permalink_url || sound.title || ''),
                  title: sound.title || 'Faixa sem título',
                  artist: (sound.user && sound.user.username) || 'Artista não informado',
                  artworkUrl: sound.artwork_url || (sound.user && sound.user.avatar_url) || '',
                  permalinkUrl: sound.permalink_url || '',
                  durationMs: Number(sound.duration) || 0
                };
              }

              function emitSound(sound) {
                const normalized = normalizeSound(sound);
                if (!normalized) return;
                lastSound = normalized;
                post('sound', normalized);
              }

              function emitState(playing, positionMs) {
                post('state', {
                  playing: Boolean(playing),
                  positionMs: Math.max(0, Number(positionMs) || 0),
                  durationMs: lastSound ? lastSound.durationMs : 0
                });
              }

              function reportError(message, requestId) {
                post('error', {
                  message: message || 'Faixa privada, bloqueada ou indisponível no SoundCloud.'
                }, requestId);
              }

              function playerUrl(url, autoPlay) {
                const parameters = new URLSearchParams({
                  url: url,
                  auto_play: autoPlay ? 'true' : 'false',
                  buying: 'false',
                  sharing: 'false',
                  download: 'false',
                  show_artwork: 'true',
                  show_user: 'true',
                  show_comments: 'false',
                  show_reposts: 'false',
                  show_teaser: 'false',
                  visual: 'false',
                  single_active: 'false'
                });
                return 'https://w.soundcloud.com/player/?' + parameters.toString();
              }

              function loadOptions(autoPlay, callback) {
                return Object.assign({}, baseOptions, {
                  auto_play: Boolean(autoPlay),
                  callback: callback
                });
              }

              function handleLoadReady() {
                if (!pendingLoad) return;
                const load = pendingLoad;
                if (readyHandledFor === load.requestId) return;
                readyHandledFor = load.requestId;
                pendingLoad = null;
                activeRequestId = load.requestId;
                finishSent = manualPause = false;
                playbackPosition = 0;
                playbackWidgetPlaying = false;
                activeUrl = load.url;
                lastSound = null;
                pausedSeek = load.startMs > 0 ? load.startMs : null;
                lastPosition = playbackPosition = pausedSeek ?? 0;
                lastProgressSent = 0;
                lastPlaying = false;
                playbackWidget.setVolume(currentVolume);
                playbackWidget.getCurrentSound(sound => {
                  if (activeRequestId !== load.requestId) return;
                  emitSound(sound);
                });
                if (load.autoPlay) {
                  applyPausedSeek();
                  playbackWidget.play();
                  // Tente novamente se o primeiro play chegou antes de a nova faixa estar pronta.
                  setTimeout(() => {
                    if (activeRequestId !== load.requestId || pendingLoad || manualPause ||
                        finishSent || lastPlaying || lastPosition > 0) return;
                    playbackWidget.isPaused(paused => {
                      if (paused && activeRequestId === load.requestId && !pendingLoad &&
                          !manualPause && !finishSent && !lastPlaying && !lastPosition) playbackWidget.play();
                    });
                  }, 2500);
                } else {
                  emitState(false, lastPosition);
                }
              }

              function applyPausedSeek() {
                if (pausedSeek === null) return;
                lastPosition = pausedSeek;
                pausedSeek = null;
                playbackWidget.seekTo(lastPosition);
              }

              function ensurePlaybackWidget(url, autoPlay) {
                playbackFrame.src = playerUrl(url, autoPlay);
                playbackWidget = SC.Widget(playbackFrame);

                playbackWidget.bind(SC.Widget.Events.READY, handleLoadReady);
                playbackWidget.bind(SC.Widget.Events.PLAY, () => {
                  if (pendingLoad) return;
                  cancelEndCheck();
                  finishSent = manualPause = false;
                  if (!pendingLoad) applyPausedSeek();
                  lastPlaying = true;
                  playbackWidgetPlaying = true;
                  playbackWidget.getCurrentSound(sound => {
                    if (!lastPlaying || pendingLoad) return;
                    emitSound(sound);
                    emitState(true, lastPosition);
                  });
                });
                playbackWidget.bind(SC.Widget.Events.PAUSE, () => {
                  if (lastPlaying) checkEnd();
                  lastPlaying = false;
                  playbackWidgetPlaying = false;
                  if (pendingLoad) return;
                  emitState(false, lastPosition);
                  const pausedRequest = activeRequestId;
                  playbackWidget.getPosition(position => {
                    if (pendingLoad || lastPlaying || pausedSeek !== null || pausedRequest !== activeRequestId) return;
                    lastPosition = Math.max(0, Number(position) || 0);
                    playbackPosition = lastPosition;
                    checkEnd();
                    emitState(false, lastPosition);
                  });
                });
                playbackWidget.bind(SC.Widget.Events.FINISH, finishPlayback);
                playbackWidget.bind(SC.Widget.Events.SEEK, progress => {
                  if (pendingLoad || pausedSeek !== null) return;
                  lastPosition = Math.max(0, Number(progress.currentPosition) || 0);
                  playbackPosition = lastPosition;
                  emitState(lastPlaying, lastPosition);
                });
                playbackWidget.bind(SC.Widget.Events.PLAY_PROGRESS, progress => {
                  // Um evento atrasado de progresso não deve desfazer uma pausa.
                  if (pendingLoad || !lastPlaying) return;
                  lastPosition = Math.max(0, Number(progress.currentPosition) || 0);
                  playbackPosition = lastPosition;
                  checkEnd();
                  // O WPF interpola a posição. Preserve os eventos de controle e de fim.
                  if (Math.abs(lastPosition - lastProgressSent) < 200) return;
                  lastProgressSent = lastPosition;
                  emitState(true, lastPosition);
                });
                playbackWidget.bind(SC.Widget.Events.ERROR, () => {
                  if (pendingLoad) {
                    reportError('Faixa privada, bloqueada ou indisponível no SoundCloud.', pendingLoad.requestId);
                    pendingLoad = null;
                    return;
                  }
                  reportError();
                });
              }

              function startPlayback(message) {
                cancelEndCheck();
                const requestId = Number(message.requestId) || 0;
                const autoPlay = Boolean(message.autoPlay);
                pendingLoad = { requestId, url: message.url, autoPlay, startMs: Number(message.ms) || 0 };
                readyHandledFor = -1;

                if (!playbackWidget) {
                  activeRequestId = requestId;
                  ensurePlaybackWidget(message.url, false);
                  return;
                }

                playbackWidget.pause();
                playbackWidget.load(message.url, loadOptions(false, handleLoadReady));
              }

              function ensureImportWidget() {
                if (importWidget) return;
                const frame = document.createElement('iframe');
                frame.title = 'Leitor de playlists do SoundCloud';
                frame.setAttribute('allow', 'autoplay');
                frame.src = playerUrl('https://soundcloud.com/forss/flickermood', false);
                importHost.appendChild(frame);
                importWidget = SC.Widget(frame);
                importWidget.bind(SC.Widget.Events.READY, () => {
                  importReady = true;
                  runProbe();
                });
                importWidget.bind(SC.Widget.Events.ERROR, () => {
                  if (!pendingProbe) return;
                  const requestId = pendingProbe.requestId;
                  pendingProbe = null;
                  probeInFlight = false;
                  reportError('Faixa privada, bloqueada ou indisponível no SoundCloud.', requestId);
                });
                // A aba de importação nunca toca, mas manda eventos. Devolver os flags dela ao
                // estado do player evita que ela marque "tocando" no lugar dele.
                ['PLAY', 'PAUSE', 'PLAY_PROGRESS', 'FINISH'].forEach(name => {
                  importWidget.bind(SC.Widget.Events[name], () => {
                    lastPlaying = playbackWidgetPlaying;
                    lastPosition = playbackPosition;
                  });
                });
              }

              function runProbe() {
                if (!pendingProbe || !importReady || probeInFlight) return;
                const probe = pendingProbe;
                probeInFlight = true;
                importWidget.load(probe.url, loadOptions(false, () => {
                  importWidget.getSounds(sounds => {
                    probeInFlight = false;
                    if (probe !== pendingProbe) return;
                    pendingProbe = null;
                    const items = (sounds || []).map(normalizeSound).filter(Boolean);
                    if (items.length === 0) {
                      reportError('Nenhuma faixa tocável foi encontrada nesse link.', probe.requestId);
                      return;
                    }
                    post('sounds', { url: probe.url, items }, probe.requestId);
                  });
                }));
              }

              function startProbe(message) {
                ensureImportWidget();
                pendingProbe = {
                  requestId: Number(message.requestId) || 0,
                  url: message.url
                };
                probeInFlight = false;
                runProbe();
              }

              window.chrome.webview.addEventListener('message', event => {
                const message = event.data;
                try {
                  switch (message.type) {
                    case 'load':
                      startPlayback(message);
                      break;
                    case 'probe':
                      startProbe(message);
                      break;
                    case 'play':
                      manualPause = false;
                      if (pendingLoad) pendingLoad.autoPlay = true;
                      else if (playbackWidget) {
                        applyPausedSeek();
                        playbackWidget.play();
                      }
                      break;
                    case 'pause':
                      manualPause = true;
                      cancelEndCheck();
                      if (pendingLoad) pendingLoad.autoPlay = false;
                      if (playbackWidget) playbackWidget.pause();
                      break;
                    case 'seek':
                      cancelEndCheck();
                      if (pendingLoad) pendingLoad.startMs = Math.max(0, Number(message.ms) || 0);
                      if (playbackWidget && !pendingLoad) {
                        lastPosition = Math.max(0, Number(message.ms) || 0);
                        playbackPosition = lastPosition;
                        // Antes do primeiro play, seekTo pode iniciar o áudio por conta própria.
                        if (lastPlaying) playbackWidget.seekTo(lastPosition);
                        else pausedSeek = lastPosition;
                        emitState(lastPlaying, lastPosition);
                      }
                      break;
                    case 'volume':
                      currentVolume = Math.min(100, Math.max(0, Number(message.value) || 0));
                      if (playbackWidget) playbackWidget.setVolume(currentVolume);
                      break;
                    case 'state':
                      if (playbackWidget && !pendingLoad) {
                        const slot = Number(message.slot) || 0;
                        playbackWidget.isPaused(paused => {
                          playbackWidget.getPosition(position => {
                            // Sem isto o flag compartilhado pela aba de importação continuaria
                            // dizendo "tocando" e o próximo evento mandaria o estado errado.
                            lastPlaying = !paused;
                            playbackWidgetPlaying = !paused;
                            playbackPosition = pausedSeek ?? Math.max(0, Number(position) || 0);
                            post('state', {
                              slot: slot,
                              playing: !paused,
                              positionMs: playbackPosition,
                              durationMs: lastSound ? lastSound.durationMs : 0
                            });
                          });
                        });
                      }
                      break;
                  }
                } catch (error) {
                  reportError(error && error.message);
                }
              });

              if (typeof SC === 'undefined' || !SC.Widget) {
                reportError('Não foi possível carregar a API oficial do SoundCloud. Verifique sua conexão.');
                return;
              }

              post('ready', {});
            })();
          </script>
        </body>
        </html>
        """);
}

public sealed record WidgetState(bool Playing, double PositionMs, double DurationMs);

public sealed class WidgetEventArgs<T>(int requestId, T value) : EventArgs
{
    public int RequestId { get; } = requestId;
    public T Value { get; } = value;
}

public sealed class WidgetProbeException(string message) : Exception(message);
