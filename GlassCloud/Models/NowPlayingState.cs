using System.IO;
using System.Text.Json;
using System.Windows.Media;
using GlassCloud.Models;

namespace GlassCloud.Services;

/// <summary>
/// O que foi carregado no widget, independente de estar tocando. O widget não emite
/// evento próprio quando uma faixa é carregada pausada, então o app mantém esse estado.
/// </summary>
public sealed class NowPlayingState
{
    private NowPlayingState(Track track, bool playing, double positionMs)
    {
        Track = track;
        Playing = playing;
        PositionMs = positionMs;
    }

    public Track Track { get; }

    public bool Playing { get; }

    public double PositionMs { get; }

    public static NowPlayingState Loaded(Track track) => new(track, false, 0);

    public NowPlayingState With(bool? playing = null, double? positionMs = null) => new(
        Track,
        playing ?? Playing,
        positionMs ?? PositionMs);
}
