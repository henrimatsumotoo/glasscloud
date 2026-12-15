using GlassCloud.Services;

namespace GlassCloud.Tests;

public sealed class ArtworkUrlTests
{
    [Theory]
    [InlineData("https://i1.sndcdn.com/artworks-000012345678-abcde-large.jpg", "https://i1.sndcdn.com/artworks-000012345678-abcde-t500x500.jpg")]
    [InlineData("https://i1.sndcdn.com/avatars-000213946850-f2vva7-large.jpg", "https://i1.sndcdn.com/avatars-000213946850-f2vva7-t500x500.jpg")]
    [InlineData("https://a1.sndcdn.com/artworks-xyz-t300x300.jpg", "https://a1.sndcdn.com/artworks-xyz-t500x500.jpg")]
    [InlineData("https://i1.sndcdn.com/artworks-xyz-crop.jpg", "https://i1.sndcdn.com/artworks-xyz-t500x500.jpg")]
    public void Upgrade_RequestsThe500Version(string input, string expected)
    {
        Assert.Equal(expected, ArtworkUrl.Upgrade(input));
    }

    [Theory]
    [InlineData("https://i1.sndcdn.com/artworks-xyz-t500x500.jpg")]
    [InlineData("https://i1.sndcdn.com/artworks-xyz-original.jpg")]
    [InlineData("https://a1.sndcdn.com/images/default_avatar_large.png")]
    [InlineData("https://example.com/artworks-xyz-large.jpg")]
    [InlineData("")]
    public void Upgrade_LeavesAlreadyHighOrForeignUrlsUntouched(string input)
    {
        Assert.Equal(input, ArtworkUrl.Upgrade(input));
    }

    [Fact]
    public void Upgrade_KeepsQueryString()
    {
        Assert.Equal(
            "https://i1.sndcdn.com/artworks-xyz-t500x500.jpg?x=1",
            ArtworkUrl.Upgrade("https://i1.sndcdn.com/artworks-xyz-large.jpg?x=1"));
    }
}
