using System.IO;
using System.Security.Cryptography;
using System.Windows.Media.Imaging;
using GlassCloud.Models;
using NAudio.Wave;
using Windows.Storage;
using Windows.Storage.FileProperties;

namespace GlassCloud.Services;

public static class LocalMusic
{
    public const string AudioFilter = "*.mp3;*.wav;*.flac;*.m4a;*.aac;*.wma";

    public static bool Supports(string path) =>
        AudioFilter.Split(';').Contains("*" + Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);

    public static async Task<Track> ReadAsync(string path)
    {
        if (!Supports(path)) throw new NotSupportedException("Formato de áudio não suportado.");
        path = Path.GetFullPath(path);
        using var audio = new AudioFileReader(path);
        if (audio.TotalTime <= TimeSpan.Zero) throw new InvalidDataException("Áudio sem duração.");
        var track = new Track
        {
            LocalPath = path,
            Title = Path.GetFileNameWithoutExtension(path),
            Artist = "Artista desconhecido",
            DurationMs = (long)audio.TotalTime.TotalMilliseconds
        };

        try
        {
            var file = await StorageFile.GetFileFromPathAsync(path);
            var info = await file.Properties.GetMusicPropertiesAsync();
            if (!string.IsNullOrWhiteSpace(info.Title)) track.Title = info.Title.Trim();
            if (!string.IsNullOrWhiteSpace(info.Artist)) track.Artist = info.Artist.Trim();
            using var thumbnail = await file.GetThumbnailAsync(ThumbnailMode.MusicView, 768);
            if (thumbnail?.Type == ThumbnailType.Image)
            {
                using var stream = thumbnail.AsStreamForRead();
                track.ArtUrl = CacheCover(ReadCover(stream));
            }
        }
        catch (Exception)
        {
            // Arquivos sem tags ou sem miniatura continuam reproduzíveis.
        }
        return track;
    }

    public static BitmapImage ReadCover(Stream stream)
    {
        var source = BitmapDecoder.Create(stream, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None).Frames[0];
        stream.Position = 0;
        var cover = new BitmapImage();
        cover.BeginInit();
        cover.CacheOption = BitmapCacheOption.OnLoad;
        if (source.PixelWidth >= source.PixelHeight) cover.DecodePixelWidth = Math.Min(768, source.PixelWidth);
        else cover.DecodePixelHeight = Math.Min(768, source.PixelHeight);
        cover.StreamSource = stream;
        cover.EndInit();
        cover.Freeze();
        return cover;
    }

    public static string CacheCover(BitmapSource cover, string? folder = null)
    {
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(cover));
        using var output = new MemoryStream();
        encoder.Save(output);
        var data = output.ToArray();
        folder ??= Path.Combine(Path.GetDirectoryName(SettingsStore.DefaultPath)!, "Covers");
        Directory.CreateDirectory(folder);
        var target = Path.Combine(folder, Convert.ToHexString(SHA256.HashData(data)) + ".png");
        if (!File.Exists(target)) File.WriteAllBytes(target, data);
        return new Uri(target).AbsoluteUri;
    }
}
