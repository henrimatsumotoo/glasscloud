namespace GlassCloud.Models;

public sealed class Track
{
    public string Id { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Artist { get; set; } = string.Empty;
    public string ArtUrl { get; set; } = string.Empty;
    public string PermalinkUrl { get; set; } = string.Empty;
    public long DurationMs { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? LocalPath { get; set; }

    [System.Text.Json.Serialization.JsonIgnore]
    public bool IsLocal => !string.IsNullOrWhiteSpace(LocalPath);

    [System.Text.Json.Serialization.JsonIgnore]
    public string LibraryKey => IsLocal ? "local:" + LocalPath!.ToUpperInvariant() : string.IsNullOrWhiteSpace(Id)
        ? (PermalinkUrl ?? string.Empty).Split('?', '#')[0].TrimEnd('/')
        : Id;

    [System.Text.Json.Serialization.JsonIgnore]
    public string DurationLabel => DurationMs > 0 ? FormatDuration(DurationMs) : "–";

    public static string FormatDuration(double milliseconds)
    {
        if (!double.IsFinite(milliseconds) || milliseconds <= 0) return "0:00";
        var seconds = (long)Math.Round(milliseconds / 1000);
        return seconds >= 3600
            ? $"{seconds / 3600}:{seconds / 60 % 60:00}:{seconds % 60:00}"
            : $"{seconds / 60}:{seconds % 60:00}";
    }
}
