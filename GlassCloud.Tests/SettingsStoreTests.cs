using GlassCloud.Models;
using GlassCloud.Services;

namespace GlassCloud.Tests;

public sealed class SettingsStoreTests : IDisposable
{
    private readonly string _directory = Path.Combine(
        Path.GetTempPath(), "glasscloud-tests-" + Guid.NewGuid().ToString("N"));

    private string FilePath => Path.Combine(_directory, "settings.json");

    [Fact]
    public void SaveAndLoad_RoundTripsQueueVolumeAndOptions()
    {
        var settings = new AppSettings
        {
            Queue = new List<Track>
            {
                new() { Id = "1", Title = "Flickermood", Artist = "Forss", ArtUrl = "https://i1.sndcdn.com/a.jpg", PermalinkUrl = "https://soundcloud.com/forss/flickermood", DurationMs = 214000 },
                new() { Id = "2", Title = "Outra", Artist = "Artista", PermalinkUrl = "https://soundcloud.com/a/b", DurationMs = 120000 }
            },
            CurrentIndex = 1,
            Volume = 42,
            ShowWidget = true,
            AmbientGlow = false,
            Repeat = RepeatMode.One,
            Shuffle = true
        };

        SettingsStore.Save(FilePath, settings);
        var loaded = SettingsStore.Load(FilePath);

        Assert.Equal(2, loaded.Queue.Count);
        Assert.Equal("Flickermood", loaded.Queue[0].Title);
        Assert.Equal("https://soundcloud.com/a/b", loaded.Queue[1].PermalinkUrl);
        Assert.Equal(1, loaded.CurrentIndex);
        Assert.Equal(42, loaded.Volume);
        Assert.True(loaded.ShowWidget);
        Assert.False(loaded.AmbientGlow);
        Assert.Equal(RepeatMode.One, loaded.Repeat);
        Assert.True(loaded.Shuffle);
    }

    [Fact]
    public void Load_MissingFile_ReturnsDefaults()
    {
        var loaded = SettingsStore.Load(FilePath);

        Assert.Empty(loaded.Queue);
        Assert.Equal(-1, loaded.CurrentIndex);
        Assert.Equal(70, loaded.Volume);
        Assert.False(loaded.ShowWidget);
        Assert.True(loaded.AmbientGlow);
        Assert.Equal(RepeatMode.Off, loaded.Repeat);
        Assert.False(loaded.Shuffle);
    }

    [Fact]
    public void Load_CorruptJson_ReturnsDefaults()
    {
        Directory.CreateDirectory(_directory);
        File.WriteAllText(FilePath, "{ isso não é json");

        var loaded = SettingsStore.Load(FilePath);

        Assert.Empty(loaded.Queue);
        Assert.Equal(70, loaded.Volume);
        Assert.False(loaded.ShowWidget);
    }

    [Fact]
    public void Sanitize_ClampsValuesAndDropsInvalidTracks()
    {
        var settings = new AppSettings
        {
            Queue = new List<Track>
            {
                new() { Title = "Sem link", PermalinkUrl = "" },
                new() { Title = "Válida", PermalinkUrl = "https://soundcloud.com/a/b" }
            },
            CurrentIndex = 99,
            Volume = 250,
            Repeat = (RepeatMode)42
        };

        var sanitized = SettingsStore.Sanitize(settings);

        Assert.Single(sanitized.Queue);
        Assert.Equal("Válida", sanitized.Queue[0].Title);
        Assert.Equal(0, sanitized.CurrentIndex);
        Assert.Equal(100, sanitized.Volume);
        Assert.Equal(RepeatMode.Off, sanitized.Repeat);
    }

    [Fact]
    public void Sanitize_InvalidVolumeFallsBackToDefault()
    {
        var settings = new AppSettings { Volume = double.NaN, Queue = null! };

        var sanitized = SettingsStore.Sanitize(settings);

        Assert.Equal(70, sanitized.Volume);
        Assert.Empty(sanitized.Queue);
        Assert.Equal(-1, sanitized.CurrentIndex);
    }

    [Fact]
    public void Load_OldJsonWithoutSpectrumFields_UsesSpectrumDefaults()
    {
        // Exatamente o formato gravado antes do espectro existir.
        Directory.CreateDirectory(_directory);
        File.WriteAllText(FilePath, """
            {
              "Queue": [],
              "CurrentIndex": -1,
              "Volume": 55,
              "ShowWidget": false,
              "AmbientGlow": true,
              "Repeat": "Off",
              "Shuffle": false
            }
            """);

        var loaded = SettingsStore.Load(FilePath);

        Assert.Equal(55, loaded.Volume);
        Assert.False(loaded.ShowWidget);
        Assert.True(loaded.ShowSpectrum);
        Assert.Equal(SpectrumSourceKind.Simulated, loaded.SpectrumSource);
        Assert.Equal(64, loaded.SpectrumBarCount);
        Assert.Equal(SpectrumColorMode.Preset, loaded.SpectrumColors);
    }

    [Fact]
    public void SaveAndLoad_RoundTripsSpectrumSettings()
    {
        var settings = new AppSettings
        {
            ShowSpectrum = false,
            SpectrumSource = SpectrumSourceKind.Loopback,
            SpectrumBarCount = 88,
            SpectrumColors = SpectrumColorMode.Cover
        };

        SettingsStore.Save(FilePath, settings);
        var loaded = SettingsStore.Load(FilePath);

        Assert.False(loaded.ShowSpectrum);
        Assert.Equal(SpectrumSourceKind.Loopback, loaded.SpectrumSource);
        Assert.Equal(88, loaded.SpectrumBarCount);
        Assert.Equal(SpectrumColorMode.Cover, loaded.SpectrumColors);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(12)]
    [InlineData(31)]
    [InlineData(97)]
    [InlineData(400)]
    public void Sanitize_SpectrumBarCountOutsideRange_FallsBackToDefault(int bars)
    {
        var sanitized = SettingsStore.Sanitize(new AppSettings { SpectrumBarCount = bars });

        Assert.Equal(AppSettings.DefaultSpectrumBars, sanitized.SpectrumBarCount);
    }

    [Theory]
    [InlineData(32)]
    [InlineData(64)]
    [InlineData(96)]
    public void Sanitize_SpectrumBarCountInRange_IsKept(int bars)
    {
        var sanitized = SettingsStore.Sanitize(new AppSettings { SpectrumBarCount = bars });

        Assert.Equal(bars, sanitized.SpectrumBarCount);
    }

    [Fact]
    public void Sanitize_UnknownSpectrumEnums_FallBackToDefaults()
    {
        var sanitized = SettingsStore.Sanitize(new AppSettings
        {
            SpectrumSource = (SpectrumSourceKind)7,
            SpectrumColors = (SpectrumColorMode)9
        });

        Assert.Equal(SpectrumSourceKind.Simulated, sanitized.SpectrumSource);
        Assert.Equal(SpectrumColorMode.Preset, sanitized.SpectrumColors);
    }

    [Fact]
    public void FavoritesSurviveClearingQueueAndReopening()
    {
        var track = new Track { Id = "7", PermalinkUrl = "https://soundcloud.com/example/track" };
        var settings = new AppSettings { Queue = [track], Favorites = [track] };
        SettingsStore.Save(FilePath, settings);
        var loaded = SettingsStore.Load(FilePath);
        loaded.Queue.Clear();
        SettingsStore.Save(FilePath, loaded);
        loaded = SettingsStore.Load(FilePath);
        Assert.Empty(loaded.Queue);
        Assert.Equal("7", Assert.Single(loaded.Favorites).Id);
    }

    [Fact]
    public void FavoritesDropDuplicatesAndInvalidEntriesWithoutChangingQueue()
    {
        var track = new Track { PermalinkUrl = "https://soundcloud.com/test/one" };
        var alternate = new Track { PermalinkUrl = track.PermalinkUrl + "/?share=1" };
        var settings = SettingsStore.Sanitize(new AppSettings
        {
            Favorites = [track, alternate, new Track(), null!],
            Queue = [track, alternate]
        });
        Assert.Same(track, Assert.Single(settings.Favorites));
        Assert.Equal(2, settings.Queue.Count);
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_directory))
            {
                Directory.Delete(_directory, recursive: true);
            }
        }
        catch (IOException)
        {
        }
    }
}
