using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using GlassCloud.Models;

namespace GlassCloud.Services;

/// <summary>
/// Leitura e gravação do settings.json. Qualquer falha de leitura vira os padrões;
/// a UI decide o que fazer quando a gravação falha.
/// </summary>
public static class SettingsStore
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public static string DefaultPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "GlassCloud",
        "settings.json");

    public static AppSettings Load(string path)
    {
        if (!File.Exists(path))
        {
            return new AppSettings();
        }

        try
        {
            var json = File.ReadAllText(path);
            var settings = JsonSerializer.Deserialize<AppSettings>(json, Options);
            return Sanitize(settings);
        }
        catch (Exception exception) when (exception is JsonException or IOException
            or UnauthorizedAccessException or NotSupportedException)
        {
            return new AppSettings();
        }
    }

    public static void Save(string path, AppSettings settings)
    {
        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var json = JsonSerializer.Serialize(Sanitize(settings), Options);
        var temporary = path + ".tmp";
        File.WriteAllText(temporary, json);
        File.Move(temporary, path, overwrite: true);
    }

    public static AppSettings Sanitize(AppSettings? settings)
    {
        settings ??= new AppSettings();

        var queue = new List<Track>();
        if (settings.Queue is not null)
        {
            foreach (var track in settings.Queue)
            {
                if (!HasSource(track))
                {
                    continue;
                }

                queue.Add(track);
            }
        }

        settings.Favorites = (settings.Favorites ?? new List<Track>())
            .Where(HasSource)
            .DistinctBy(track => track.LibraryKey)
            .ToList();
        settings.Queue = queue;
        settings.CurrentIndex = queue.Count == 0
            ? -1
            : Math.Clamp(settings.CurrentIndex, -1, queue.Count - 1);
        settings.Volume = double.IsFinite(settings.Volume) ? Math.Clamp(settings.Volume, 0, 100) : 70;
        if (!Enum.IsDefined(settings.Repeat))
        {
            settings.Repeat = RepeatMode.Off;
        }

        if (!Enum.IsDefined(settings.SpectrumSource))
        {
            settings.SpectrumSource = SpectrumSourceKind.Simulated;
        }

        if (!Enum.IsDefined(settings.SpectrumColors))
        {
            settings.SpectrumColors = SpectrumColorMode.Preset;
        }

        // Um 0 (ou qualquer lixo) vira o padrão; o resto cabe na faixa que a view desenha.
        settings.SpectrumBarCount = settings.SpectrumBarCount is >= SpectrumSmoother.MinBars and <= SpectrumSmoother.MaxBars
            ? settings.SpectrumBarCount
            : AppSettings.DefaultSpectrumBars;

        return settings;
    }

    // Uma unidade externa pode estar desconectada durante a restauração da fila.
    private static bool HasSource(Track? track) => track is not null &&
        (track.IsLocal ? Path.IsPathFullyQualified(track.LocalPath!) : !string.IsNullOrWhiteSpace(track.PermalinkUrl));
}
