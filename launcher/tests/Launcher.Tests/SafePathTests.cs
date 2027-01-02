using TopSpin4.Launcher.Core;

namespace TopSpin4.Launcher.Tests;

public sealed class SafePathTests
{
    [Fact]
    public void A_drive_root_holds_files_like_any_folder()
    {
        var root = Path.GetPathRoot(Path.GetTempPath())!;
        Assert.Equal(Path.Combine(root, "added.dll"), SafePath.Inside(root, "added.dll"));
        Assert.Null(SafePath.Inside(Path.Combine(root, "game"), "../added.dll"));
        Assert.Null(SafePath.Inside(Path.Combine(root, "game"), "../game-2/added.dll"));
    }
}
