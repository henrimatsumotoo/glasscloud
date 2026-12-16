using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using GlassCloud.Models;
using GlassCloud.Services;
using NAudio.Wave;

namespace GlassCloud.Tests;

public class LocalMusicTests
{
    [Fact]
    public void CoverIsCachedAfterSourceClosesAndReused()
    {
        var bitmap = BitmapSource.Create(1, 2, 96, 96, PixelFormats.Bgr32, null, new byte[8], 4);
        var png = new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(bitmap));
        BitmapImage cover;
        using (var stream = new MemoryStream())
        {
            png.Save(stream);
            stream.Position = 0;
            cover = LocalMusic.ReadCover(stream);
        }
        var dir = Directory.CreateTempSubdirectory();
        try
        {
            var uri = LocalMusic.CacheCover(cover, dir.FullName);
            Assert.Equal(uri, LocalMusic.CacheCover(cover, dir.FullName));
            Assert.Equal(2, cover.PixelHeight);
            Assert.Equal(new Uri(uri).LocalPath, Assert.Single(dir.GetFiles()).FullName);
        }
        finally { dir.Delete(true); }
    }

    [Fact]
    public async Task LocalWaveReadsDurationAndSupportsPausedSeekWithoutEditingOriginal()
    {
        var path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid()} música.wav");
        try
        {
            using (var writer = new WaveFileWriter(path, new WaveFormat(44100, 16, 1)))
                writer.Write(new byte[88200], 0, 88200);
            var original = File.ReadAllBytes(path);
            var track = await LocalMusic.ReadAsync(path);
            Assert.True(track.IsLocal);
            Assert.Equal(path, track.LocalPath);
            Assert.Equal(1000, track.DurationMs);
            Assert.False(string.IsNullOrWhiteSpace(track.Title));
            using (var player = new LocalPlayer(path))
            {
                player.Seek(400);
                Assert.Equal(400, player.PositionMs);
                player.Seek(1200);
                Assert.Equal(1000, player.PositionMs);
                player.Seek(-5);
                Assert.Equal(0, player.PositionMs);
            }
            Assert.Equal(original, File.ReadAllBytes(path));
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void LocalDetailsAndCoverSurviveRestartAndMissingDisk()
    {
        var path = Path.GetTempFileName();
        try
        {
            var track = new Track
            {
                LocalPath = @"F:\Music\Demo.mp3", ArtUrl = "file:///C:/covers/test.png",
                Title = "Uma música", Artist = "Outro artista", DurationMs = 60000
            };
            var online = new Track { PermalinkUrl = "https://soundcloud.com/forss/flickermood" };
            SettingsStore.Save(path, new AppSettings
            {
                CurrentIndex = 1, Queue = [online, track], Favorites = [track, new Track { LocalPath = @"F:\Music\demo.mp3" }]
            });
            var saved = SettingsStore.Load(path);
            Assert.Equal(1, saved.CurrentIndex);
            var local = Assert.Single(saved.Favorites);
            Assert.Equal(track.ArtUrl, local.ArtUrl);
            Assert.Equal(track.Title, local.Title);
            Assert.Equal(track.Artist, local.Artist);
            Assert.Equal(track.LocalPath, local.LocalPath);
            var queue = new PlayQueue();
            foreach (var item in saved.Queue) queue.Add(item);
            Assert.False(queue.Select(0)!.IsLocal);
            Assert.Equal(local.LibraryKey, queue.Next(fromFinish: true)!.LibraryKey);
            queue.Repeat = RepeatMode.All;
            Assert.False(queue.Next(fromFinish: true)!.IsLocal);
        }
        finally { File.Delete(path); }
    }

    [Theory]
    [InlineData("Demo.MP3", true)]
    [InlineData("demo.flac", true)]
    [InlineData("demo.mp3.txt", false)]
    [InlineData("demo.wav", true)]
    public void ImportChecksAudioExtension(string file, bool supported) =>
        Assert.Equal(supported, LocalMusic.Supports(file));
}
