using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Windows;
using GlassCloud.Models;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace GlassCloud.Services;

public sealed class WidgetPlayer : IDisposable
{
    private readonly WebView2 _webView;
    private readonly SemaphoreSlim _initializationLock = new(1, 1);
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
    public event EventHandler<WidgetEventArgs<IReadOnlyList<Track>>>? SoundsLoaded;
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

            await _bridgeReady.Task.WaitAsync(TimeSpan.FromSeconds(35));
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

    public async Task<int> LoadAsync(string url, bool autoPlay)
    {
        var requestId = Interlocked.Increment(ref _requestId);
        await SendAsync(new WidgetCommand("load", url, autoPlay, requestId));
        return requestId;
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

    private async Task SendAsync(WidgetCommand command)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        await InitializeAsync();
        if (!System.Windows.Application.Current.Dispatcher.CheckAccess())
        {
            await System.Windows.Application.Current.Dispatcher.InvokeAsync(() =>
                _webView.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(command)));
            return;
        }

        _webView.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(command));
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
                    StateChanged?.Invoke(this, new WidgetEventArgs<WidgetState>(requestId, state));
                    break;
                case "finish":
                    Finished?.Invoke(this, requestId);
                    break;
                case "sound":
                    SoundChanged?.Invoke(this, new WidgetEventArgs<Track>(requestId, ReadTrack(root)));
                    break;
                case "sounds":
                    var tracks = root.GetProperty("items").EnumerateArray().Select(ReadTrack).ToArray();
                    SoundsLoaded?.Invoke(this, new WidgetEventArgs<IReadOnlyList<Track>>(requestId, tracks));
                    break;
                case "error":
                    var message = root.TryGetProperty("message", out var error)
                        ? error.GetString()
                        : "O widget não conseguiu carregar este conteúdo.";
                    ErrorOccurred?.Invoke(this, string.IsNullOrWhiteSpace(message)
                        ? "O widget não conseguiu carregar este conteúdo."
                        : message);
                    break;
            }
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException or FormatException)
        {
            ErrorOccurred?.Invoke(this, $"Resposta inválida do widget: {exception.Message}");
        }
    }

    private static Track ReadTrack(JsonElement json) => new()
    {
        Id = ReadString(json, "id"),
        Title = ReadString(json, "title"),
        Artist = ReadString(json, "artist"),
        ArtUrl = ReadString(json, "artworkUrl"),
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
        [property: JsonPropertyName("value")] int? Volume = null);

    private static readonly Lazy<string> PlayerHtml = new(() => """
        <!doctype html>
        <html lang="pt-BR">
        <head>
          <meta charset="utf-8">
          <meta name="viewport" content="width=device-width, initial-scale=1">
          <style>
            html, body { margin: 0; width: 100%; height: 100%; overflow: hidden; background: #11141d; }
            iframe { display: block; width: 100%; height: 100%; border: 0; }
          </style>
          <script src="https://w.soundcloud.com/player/api.js"></script>
        </head>
        <body>
          <iframe id="soundcloud-widget" allow="autoplay" title="Player oficial do SoundCloud"></iframe>
          <script>
            (() => {
              'use strict';
              const initialUrl = 'https://soundcloud.com/forss/flickermood';
              const iframe = document.getElementById('soundcloud-widget');
              let activeRequestId = 0;
              let activeUrl = initialUrl;
              let currentVolume = 70;
              let lastSound = null;
              let lastPosition = 0;
              let lastPlaying = false;
              let shouldPlay = false;

              function post(type, payload = {}) {
                if (window.chrome && window.chrome.webview) {
                  window.chrome.webview.postMessage(Object.assign({ type, requestId: activeRequestId }, payload));
                }
              }

              function normalizeSound(sound) {
                if (!sound) return null;
                return {
                  id: String(sound.id || sound.permalink_url || sound.title || ''),
                  title: sound.title || 'Faixa sem título',
                  artist: (sound.user && sound.user.username) || 'Artista não informado',
                  artworkUrl: sound.artwork_url || '',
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
                  playing,
                  positionMs: Math.max(0, Number(positionMs) || 0),
                  durationMs: lastSound ? lastSound.durationMs : 0
                });
              }

              function reportError(message) {
                post('error', { message: message || 'Faixa privada, bloqueada ou indisponível no SoundCloud.' });
              }

              if (typeof SC === 'undefined' || !SC.Widget) {
                reportError('Não foi possível carregar a API oficial do SoundCloud. Verifique sua conexão.');
                return;
              }

              const parameters = new URLSearchParams({
                url: initialUrl,
                auto_play: 'false',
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
              iframe.src = 'https://w.soundcloud.com/player/?' + parameters.toString();
              const widget = SC.Widget(iframe);

              widget.bind(SC.Widget.Events.READY, () => {
                const requestId = activeRequestId;
                widget.setVolume(currentVolume);
                widget.getCurrentSound(sound => {
                  if (requestId !== activeRequestId) return;
                  emitSound(sound);
                  emitState(false, 0);
                });
                widget.getSounds(sounds => {
                  if (requestId !== activeRequestId) return;
                  post('sounds', {
                    url: activeUrl,
                    items: (sounds || []).map(normalizeSound).filter(Boolean)
                  });
                });
                post('ready', { url: activeUrl });
                if (shouldPlay) {
                  shouldPlay = false;
                  widget.play();
                }
              });

              widget.bind(SC.Widget.Events.PLAY, () => {
                lastPlaying = true;
                widget.getCurrentSound(sound => {
                  emitSound(sound);
                  emitState(true, lastPosition);
                });
              });
              widget.bind(SC.Widget.Events.PAUSE, () => {
                lastPlaying = false;
                widget.getPosition(position => {
                  lastPosition = Math.max(0, Number(position) || lastPosition);
                  emitState(false, lastPosition);
                });
              });
              widget.bind(SC.Widget.Events.FINISH, () => {
                lastPlaying = false;
                if (lastSound) lastPosition = lastSound.durationMs;
                emitState(false, lastPosition);
                post('finish');
              });
              widget.bind(SC.Widget.Events.SEEK, progress => {
                lastPosition = Math.max(0, Number(progress.currentPosition) || 0);
                emitState(lastPlaying, lastPosition);
              });
              widget.bind(SC.Widget.Events.PLAY_PROGRESS, progress => {
                lastPlaying = true;
                lastPosition = Number(progress.currentPosition) || 0;
                emitState(true, lastPosition);
              });
              widget.bind(SC.Widget.Events.ERROR, () => reportError());

              window.chrome.webview.addEventListener('message', event => {
                const message = event.data;
                try {
                  switch (message.type) {
                    case 'load':
                      activeRequestId = Number(message.requestId) || 0;
                      activeUrl = message.url;
                      lastSound = null;
                      lastPosition = 0;
                      shouldPlay = Boolean(message.autoPlay);
                      widget.load(message.url, {
                        auto_play: shouldPlay,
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
                      });
                      break;
                    case 'play':
                      widget.play();
                      break;
                    case 'pause':
                      widget.pause();
                      break;
                    case 'seek':
                      lastPosition = Math.max(0, Number(message.ms) || 0);
                      widget.seekTo(lastPosition);
                      emitState(lastPlaying, lastPosition);
                      break;
                    case 'volume':
                      currentVolume = Math.min(100, Math.max(0, Number(message.value) || 0));
                      widget.setVolume(currentVolume);
                      break;
                  }
                } catch (error) {
                  reportError(error && error.message);
                }
              });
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
