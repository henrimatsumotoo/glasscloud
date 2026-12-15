using GlassCloud.Services;

namespace GlassCloud.Tests;

public class LinkValidatorTests
{
    [Theory]
    [InlineData("https://soundcloud.com/forss/flickermood")]
    [InlineData("http://www.soundcloud.com/forss/flickermood/")]
    [InlineData("https://m.soundcloud.com/forss/flickermood?si=tracking")]
    public void AcceptsTrackLinks(string input)
    {
        var result = LinkValidator.Validate(input);

        Assert.True(result.IsValid, result.Error);
        Assert.False(result.IsPlaylist);
        Assert.Equal("https://soundcloud.com/forss/flickermood", result.NormalizedUrl);
    }

    [Fact]
    public void DetectsPlaylists()
    {
        var result = LinkValidator.Validate("https://soundcloud.com/artist/sets/meu-album");

        Assert.True(result.IsValid, result.Error);
        Assert.True(result.IsPlaylist);
        Assert.Equal("https://soundcloud.com/artist/sets/meu-album", result.NormalizedUrl);
    }

    [Fact]
    public void AcceptsShortLinks()
    {
        var result = LinkValidator.Validate("https://on.soundcloud.com/abc123");

        Assert.True(result.IsValid, result.Error);
        Assert.Equal("https://on.soundcloud.com/abc123", result.NormalizedUrl);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("soundcloud.com/forss/flickermood")]
    [InlineData("https://soundcloud.com/forss")]
    [InlineData("https://soundcloud.com/discover")]
    [InlineData("https://soundcloud.com/forss/sets")]
    [InlineData("https://soundcloud.com/a/b/c")]
    [InlineData("https://on.soundcloud.com/ab")]
    public void RejectsMalformedLinks(string input)
    {
        var result = LinkValidator.Validate(input);

        Assert.False(result.IsValid);
        Assert.False(string.IsNullOrWhiteSpace(result.Error));
    }

    [Fact]
    public void RejectsOtherHosts()
    {
        var result = LinkValidator.Validate("https://www.youtube.com/watch?v=123");

        Assert.False(result.IsValid);
        Assert.Contains("SoundCloud", result.Error);
    }
}
