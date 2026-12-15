namespace GlassCloud.Models;

public sealed class Track
{
    public string Id { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Artist { get; set; } = string.Empty;
    public string ArtUrl { get; set; } = string.Empty;
    public string PermalinkUrl { get; set; } = string.Empty;
    public long DurationMs { get; set; }
}
