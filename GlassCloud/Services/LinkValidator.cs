using System;

namespace GlassCloud.Services;

public sealed record LinkValidationResult(bool IsValid, string NormalizedUrl, bool IsPlaylist, string? Error)
{
    public static LinkValidationResult Invalid(string error) => new(false, string.Empty, false, error);

    public static LinkValidationResult Valid(string url, bool isPlaylist) => new(true, url, isPlaylist, null);
}

/// <summary>
/// Valida e normaliza links de faixa/playlist do SoundCloud antes de qualquer chamada ao widget.
/// Nada é baixado nem consultado aqui.
/// </summary>
public static class LinkValidator
{
    private static readonly string[] ReservedRoots =
    {
        "discover", "search", "stream", "you", "upload", "notifications", "feed",
        "settings", "pages", "terms-of-use", "imprint", "jobs", "artists"
    };

    private static readonly string[] UserTabs =
    {
        "likes", "tracks", "albums", "sets", "reposts", "followers", "following"
    };

    public static LinkValidationResult Validate(string? input)
    {
        var value = input?.Trim() ?? string.Empty;
        if (value.Length == 0)
        {
            return LinkValidationResult.Invalid("Cole um link de faixa ou playlist do SoundCloud.");
        }

        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
        {
            return LinkValidationResult.Invalid("Isso não parece ser um link. Cole o endereço de uma faixa ou playlist do SoundCloud.");
        }

        var host = uri.Host.ToLowerInvariant();
        if (host.StartsWith("www.", StringComparison.Ordinal))
        {
            host = host[4..];
        }
        else if (host.StartsWith("m.", StringComparison.Ordinal))
        {
            host = host[2..];
        }

        if (host == "on.soundcloud.com")
        {
            return ValidateShortLink(uri);
        }

        if (host != "soundcloud.com")
        {
            return LinkValidationResult.Invalid("Só é possível tocar links do SoundCloud (soundcloud.com).");
        }

        return ValidateTrackOrSet(uri);
    }

    private static LinkValidationResult ValidateShortLink(Uri uri)
    {
        var segments = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (segments.Length != 1 || segments[0].Length < 4)
        {
            return LinkValidationResult.Invalid("Esse link curto do SoundCloud está incompleto. Copie o link novamente.");
        }

        return LinkValidationResult.Valid($"https://on.soundcloud.com/{segments[0]}", false);
    }

    private static LinkValidationResult ValidateTrackOrSet(Uri uri)
    {
        var segments = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (segments.Length == 0 || IsReserved(segments[0]))
        {
            return LinkValidationResult.Invalid("Esse link não aponta para uma faixa ou playlist do SoundCloud.");
        }

        if (segments.Length == 2)
        {
            if (Array.Exists(UserTabs, tab => string.Equals(tab, segments[1], StringComparison.OrdinalIgnoreCase)))
            {
                return LinkValidationResult.Invalid("Esse link é de uma página de perfil, não de uma faixa.");
            }

            return LinkValidationResult.Valid($"https://soundcloud.com/{segments[0]}/{segments[1]}", false);
        }

        if (segments.Length == 3 &&
            string.Equals(segments[1], "sets", StringComparison.OrdinalIgnoreCase))
        {
            return LinkValidationResult.Valid($"https://soundcloud.com/{segments[0]}/sets/{segments[2]}", true);
        }

        return LinkValidationResult.Invalid("Esse link não aponta para uma faixa ou playlist do SoundCloud.");
    }

    private static bool IsReserved(string segment) =>
        Array.Exists(ReservedRoots, root => string.Equals(root, segment, StringComparison.OrdinalIgnoreCase));
}
