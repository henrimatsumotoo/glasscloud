namespace GlassCloud.Models;

/// <summary>Estado persistido em %AppData%\GlassCloud\settings.json.</summary>
public sealed class AppSettings
{
    public List<Track> Queue { get; set; } = new();

    public int CurrentIndex { get; set; } = -1;

    public double Volume { get; set; } = 70;

    public bool ShowWidget { get; set; } = true;

    public bool AmbientGlow { get; set; } = true;

    public RepeatMode Repeat { get; set; } = RepeatMode.Off;

    public bool Shuffle { get; set; }
}
