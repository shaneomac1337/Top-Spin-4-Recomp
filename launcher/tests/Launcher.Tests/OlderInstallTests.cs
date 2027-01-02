using TopSpin4.Launcher.Core;

namespace TopSpin4.Launcher.Tests;

public sealed class OlderInstallTests : IDisposable
{
    private const string Save = "54540859/profile/User/63E83FFD/save.bin";

    private readonly string _root = Directory.CreateTempSubdirectory("ts4-older-").FullName;
    private readonly TestDisc _disc = new();

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private string At(params string[] parts) => Path.Combine([_root, .. parts]);
    private string New => At("TopSpin4Recomp-1.1.0");
    private string NewData => Path.Combine(New, "userdata");

    private Preparation Preparation(string root) => new(root, FileManifest.Parse(_disc.ManifestText()),
        FileManifest.Parse(TestTitleUpdate.ManifestText()), new FakeDiskSpace(), new FakeTime());

    private string Old(string name = "TopSpin4Recomp-1.0.5", string? gameFiles = null)
    {
        var folder = At(name);
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "topspin4.exe"), "");
        var iso = At("game.iso");
        _disc.WriteImage(iso);
        Preparation(gameFiles ?? folder).Prepare(iso, TestTitleUpdate.Package().WriteTo(At("TU")), null, CancellationToken.None);
        Write(Path.Combine(folder, "userdata", Save), "old save");
        Write(Path.Combine(folder, "userdata", "topspin4.settings.toml"), "ts4_msaa = \"4\"\n");
        Write(Path.Combine(folder, "cache", "pack"), "shaders");
        if (gameFiles is not null) new GameFilesLocation(Path.Combine(folder, "userdata")).Record(gameFiles);
        return folder;
    }

    private static void Write(string path, string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }

    private static Task<string?> Take(SetupFlow flow, OlderInstall older, string userData) =>
        flow.TakeOverAsync(older, userData, new GameFilesLocation(userData), TestContext.Current.CancellationToken);

    [Fact]
    public async Task The_game_moves_over_and_the_saves_and_settings_are_copied()
    {
        var old = Old();
        Directory.CreateDirectory(New);
        var preparation = Preparation(New);
        var flow = new SetupFlow(preparation, new FakeTime());

        var older = OlderInstall.FindNear(New, preparation);
        Assert.Equal(old, older?.Folder);
        var told = await Take(flow, older!, NewData);

        Assert.Equal(SetupPhase.Ready, flow.Phase);
        Assert.Contains(old, told);
        Assert.NotNull(preparation.Existing());
        Assert.Equal("old save", File.ReadAllText(Path.Combine(NewData, Save)));
        Assert.True(File.Exists(Path.Combine(NewData, "topspin4.settings.toml")));
        Assert.Equal("shaders", File.ReadAllText(Path.Combine(New, "cache", "pack")));
        // The saves are only copied: the old folder still has them until the player deletes it.
        Assert.Equal("old save", File.ReadAllText(Path.Combine(old, "userdata", Save)));
        Assert.False(Directory.Exists(Path.Combine(old, "gamedata")));
    }

    [Fact]
    public async Task An_old_folder_this_one_is_inside_is_never_called_unneeded()
    {
        var old = Old();
        var mine = Path.Combine(old, "TopSpin4Recomp-1.1.0");
        Directory.CreateDirectory(mine);
        var preparation = Preparation(mine);
        var flow = new SetupFlow(preparation, new FakeTime());

        var older = OlderInstall.FindNear(mine, preparation)!;
        Assert.Equal(old, older.Folder);
        var told = await Take(flow, older, Path.Combine(mine, "userdata"));

        Assert.Equal(SetupPhase.Ready, flow.Phase);
        Assert.DoesNotContain("no longer need", told);
        Assert.Contains("Don't delete", told);
    }

    [Fact]
    public async Task Saves_that_are_already_here_are_never_replaced()
    {
        Old();
        Write(Path.Combine(NewData, Save), "new save");
        var preparation = Preparation(New);
        var flow = new SetupFlow(preparation, new FakeTime());

        var told = await Take(flow, OlderInstall.FindNear(New, preparation)!, NewData);

        Assert.Equal("new save", File.ReadAllText(Path.Combine(NewData, Save)));
        Assert.False(File.Exists(Path.Combine(NewData, "topspin4.settings.toml")));
        Assert.Contains("kept its own", told);
        Assert.DoesNotContain("no longer need", told);
        Assert.Equal(SetupPhase.Ready, flow.Phase);
    }

    [Fact]
    public void Saves_played_on_after_a_takeover_stopped_come_along_at_the_next_try()
    {
        var old = Old();
        var older = OlderInstall.FindNear(New, Preparation(New))!;
        Assert.True(older.CopyUserData(NewData, CancellationToken.None));
        // Stopped there. The player goes on in the old version, then tries again, twice.
        Write(Path.Combine(old, "userdata", Save), "played on");
        Assert.True(older.CopyUserData(NewData, CancellationToken.None));
        Write(Path.Combine(old, "userdata", Save), "and on");
        Assert.True(older.CopyUserData(NewData, CancellationToken.None));
        Assert.Equal("and on", File.ReadAllText(Path.Combine(NewData, Save)));

        // Played here meanwhile: these are this install's own.
        Write(Path.Combine(NewData, Save), "played here");
        Assert.False(older.CopyUserData(NewData, CancellationToken.None));
        Assert.Equal("played here", File.ReadAllText(Path.Combine(NewData, Save)));
    }

    [Fact]
    public void Copies_from_one_old_install_are_not_mixed_with_anothers_saves()
    {
        var one = Old();
        var other = Old("TopSpin4Recomp-1.0.4");
        Write(Path.Combine(other, "userdata", "54540859/profile/other.bin"), "other");
        var preparation = Preparation(New);
        Assert.True(OlderInstall.FromPick(one, New, preparation)!.CopyUserData(NewData, CancellationToken.None));
        Write(Path.Combine(other, "userdata", Save), "another player's save");

        Assert.False(OlderInstall.FromPick(other, New, preparation)!.CopyUserData(NewData, CancellationToken.None));

        Assert.Equal("old save", File.ReadAllText(Path.Combine(NewData, Save)));
        Assert.False(File.Exists(Path.Combine(NewData, "54540859/profile/other.bin")));
    }

    [Fact]
    public async Task A_finished_takeover_leaves_no_notes_behind()
    {
        Old();
        Directory.CreateDirectory(New);
        var preparation = Preparation(New);
        await Take(new SetupFlow(preparation, new FakeTime()), OlderInstall.FindNear(New, preparation)!, NewData);

        Assert.Equal(["54540859", "topspin4.settings.toml"],
            Directory.EnumerateFileSystemEntries(NewData).Select(path => Path.GetFileName(path)).Order());
    }

    [Fact]
    public async Task Game_files_the_player_keeps_elsewhere_stay_there()
    {
        var place = At("big drive", "TopSpin4Recomp");
        Old(gameFiles: place);
        Directory.CreateDirectory(New);
        var preparation = Preparation(New);
        var flow = new SetupFlow(preparation, new FakeTime());

        var older = OlderInstall.FindNear(New, preparation)!;
        Assert.True(older.GameFilesStay);
        await Take(flow, older, NewData);

        Assert.Equal(SetupPhase.Ready, flow.Phase);
        Assert.Equal(place, preparation.CacheRoot);
        Assert.Equal(place, new GameFilesLocation(NewData).Recorded);
        Assert.True(Directory.Exists(Path.Combine(place, "gamedata")));
    }

    [Fact]
    public async Task A_takeover_that_stopped_half_way_carries_on()
    {
        var old = Old();
        Directory.CreateDirectory(New);
        Directory.Move(Path.Combine(old, "gamedata"), Path.Combine(New, "gamedata"));
        Write(Path.Combine(NewData, Save), "old save");
        var preparation = Preparation(New);
        var flow = new SetupFlow(preparation, new FakeTime());

        await Take(flow, OlderInstall.FindNear(New, preparation)!, NewData);

        Assert.Equal(SetupPhase.Ready, flow.Phase);
        Assert.True(File.Exists(Path.Combine(NewData, "topspin4.settings.toml")));
    }

    [Fact]
    public void Damaged_files_that_must_be_copied_are_refused_and_the_old_ones_stay()
    {
        var old = Old();
        var data = Directory.EnumerateFiles(Path.Combine(old, "gamedata")).First(path => new FileInfo(path).Length > 0 && !path.EndsWith("prepared"));
        var bytes = File.ReadAllBytes(data);
        bytes[0] ^= 0xFF;
        File.WriteAllBytes(data, bytes);
        // A leftover folder in the way means a copy, not a rename.
        Directory.CreateDirectory(Path.Combine(New, "gamedata"));
        var preparation = Preparation(New);

        var problem = Assert.Throws<SetupException>(() => preparation.TakeFrom(old, null, CancellationToken.None));

        Assert.Equal(SetupError.DamagedFile, problem.Error);
        Assert.Null(preparation.Existing());
        Assert.True(File.Exists(data));
    }

    [Fact]
    public void Only_a_set_up_install_counts_and_never_this_one()
    {
        Directory.CreateDirectory(New);
        Directory.CreateDirectory(At("TopSpin4Recomp-1.0.4"));
        File.WriteAllText(At("TopSpin4Recomp-1.0.4", "topspin4.exe"), "");
        Assert.Null(OlderInstall.FindNear(New, Preparation(New)));

        var old = Old();
        Assert.Null(OlderInstall.FindNear(old, Preparation(New)));
    }

    [Theory]
    [InlineData("TopSpin4Recomp-1.0.5")]
    [InlineData("TopSpin4Recomp-1.0.5/gamedata")]
    [InlineData("TopSpin4Recomp-1.0.5/userdata")]
    [InlineData("")]
    public void The_player_may_pick_the_install_a_folder_in_it_or_the_one_around_it(string picked)
    {
        var old = Old();
        Directory.CreateDirectory(New);

        Assert.Equal(old, OlderInstall.FromPick(At(picked), New, Preparation(New))?.Folder);
    }

    [Fact]
    public void Extract_all_folders_around_either_version_are_seen_through()
    {
        var old = Old("TopSpin4Recomp-1.0.5/TopSpin4Recomp-1.0.5");
        var mine = Path.Combine(New, "TopSpin4Recomp-1.1.0");
        Directory.CreateDirectory(mine);

        Assert.Equal(old, OlderInstall.FindNear(mine, Preparation(mine))?.Folder);
    }
}
