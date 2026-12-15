using System;

namespace GlassCloud.Services;

/// <summary>
/// O widget do SoundCloud entrega capas e avatares em -large.jpg (100x100).
/// Para o cover e o brilho ambiente, pedimos a versão 500x500 do mesmo CDN.
/// </summary>
public static class ArtworkUrl
{
    private static readonly HashSet<string> SmallSizes = new(StringComparer.OrdinalIgnoreCase)
    {
        "large", "badge", "small", "tiny", "mini", "crop", "square", "t300x300", "t200x200", "t120x120", "t67x67"
    };

    public static string Upgrade(string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return string.Empty;
        }

        var value = url.Trim();
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp) ||
            !uri.Host.EndsWith("sndcdn.com", StringComparison.OrdinalIgnoreCase))
        {
            return value;
        }

        var path = uri.AbsolutePath;
        var lastSlash = path.LastIndexOf('/');
        var fileName = path[(lastSlash + 1)..];
        var dot = fileName.LastIndexOf('.');
        if (dot <= 0)
        {
            return value;
        }

        var stem = fileName[..dot];
        var extension = fileName[dot..];
        var dash = stem.LastIndexOf('-');
        if (dash <= 0)
        {
            return value;
        }

        var size = stem[(dash + 1)..];
        if (!SmallSizes.Contains(size))
        {
            return value;
        }

        var builder = new UriBuilder(uri)
        {
            Path = path[..(lastSlash + 1)] + stem[..dash] + "-t500x500" + extension
        };
        return builder.Uri.AbsoluteUri;
    }
}
