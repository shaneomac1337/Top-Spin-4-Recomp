using TopSpin4.Launcher.Core;

namespace TopSpin4.Launcher.Tests;

public sealed class LauncherOptionsTests
{
    [Fact]
    public void Values_follow_the_option_or_an_equals_sign()
    {
        var options = LauncherOptions.Parse(["--setup", "--iso=Z:\\my games\\a=b.iso", "--title-update", "TU", "--cache", "c"]);

        Assert.True(options.Setup);
        Assert.Equal("Z:\\my games\\a=b.iso", options.Iso);
        Assert.Equal("TU", options.TitleUpdate);
        Assert.Equal("c", options.CacheRoot);
        Assert.False(options.Play);
    }

    [Theory]
    [InlineData("--iso")]
    [InlineData("--iso=")]
    [InlineData("--play=yes")]
    [InlineData("--nonsense")]
    public void A_wrong_command_line_is_refused_with_the_usage(string argument) =>
        Assert.Contains("Usage:", Assert.Throws<ArgumentException>(() => LauncherOptions.Parse([argument])).Message);

    [Fact]
    public void RecompLauncher_is_recognised_by_its_environment()
    {
        string? Environment(string name) => name switch { "RECOMPLAUNCHER" => "1", "RECOMPLAUNCHER_MODE" => "bigpicture", _ => null };

        Assert.True(LauncherOptions.Parse([], Environment) is { Managed: true, BigPicture: true });
        Assert.True(LauncherOptions.Parse([], _ => null) is { Managed: false, BigPicture: false });
    }
}
