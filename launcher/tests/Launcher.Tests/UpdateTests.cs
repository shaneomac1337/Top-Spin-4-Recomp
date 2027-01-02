using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using TopSpin4.Launcher.Core;

namespace TopSpin4.Launcher.Tests;

public sealed class UpdateTests : IDisposable
{
    private static readonly Uri Feed = new("http://feed.test/latest");

    private readonly string _install = Directory.CreateTempSubdirectory("ts4-update-").FullName;
    private readonly FakeWeb _web = new();
    private readonly FakeDiskSpace _space = new();

    public void Dispose() => Directory.Delete(_install, recursive: true);

    private sealed class FakeWeb : HttpMessageHandler
    {
        public Func<HttpRequestMessage, HttpResponseMessage> Answer { get; set; } = _ => new HttpResponseMessage(HttpStatusCode.NotFound);
        public List<HttpRequestMessage> Asked { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancel)
        {
            Asked.Add(request);
            return Task.FromResult(Answer(request));
        }
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;
    private string At(string path) => Path.Combine(_install, path);
    private string Work => At(UpdateInstaller.WorkFolderName);

    private void Write(string path, string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(At(path))!);
        File.WriteAllText(At(path), text);
    }

    private static byte[] Zip(params (string Path, string Text)[] files)
    {
        using var memory = new MemoryStream();
        using (var zip = new ZipArchive(memory, ZipArchiveMode.Create))
            foreach (var (path, text) in files)
            {
                using var writer = new StreamWriter(zip.CreateEntry("TopSpin4Recomp-1.1.0/" + path).Open());
                writer.Write(text);
            }
        return memory.ToArray();
    }

    private static readonly (string, string)[] Release =
        [("topspin4.exe", "new game"), ("topspin4-launcher.exe", "new launcher"), ("sounds/a.wav", "new sound"), ("added.dll", "added")];

    private void Publish(byte[] zip, string tag = "v1.1.0", string? digest = null, string body = "")
    {
        var json = JsonSerializer.Serialize(new
        {
            tag_name = tag, html_url = "https://github.com/x", body,
            assets = new[] { new { name = $"TopSpin4Recomp-{tag.TrimStart('v')}.zip", size = zip.Length, browser_download_url = "http://feed.test/zip",
                digest = digest ?? "sha256:" + Convert.ToHexStringLower(SHA256.HashData(zip)) } },
        });
        _web.Answer = request => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = request.RequestUri == Feed ? new StringContent(json) : new ByteArrayContent(zip),
        };
    }

    private UpdateChecker Checker(string current = "1.0.6", Uri? feed = null) => new(new HttpClient(_web), Version.Parse(current), feed ?? Feed);
    private UpdateInstaller Installer() => new(_install, new HttpClient(_web), _space);

    private void WriteInstall()
    {
        Write("topspin4.exe", "old game");
        Write("topspin4-launcher.exe", "old launcher");
        Write("sounds/a.wav", "old sound");
        Write("userdata/save", "my save");
        Write("gamedata/disc", "my disc");
    }

    private void AssertUntouched()
    {
        Assert.Equal("old game", File.ReadAllText(At("topspin4.exe")));
        Assert.Equal("old launcher", File.ReadAllText(At("topspin4-launcher.exe")));
        Assert.Equal("old sound", File.ReadAllText(At("sounds/a.wav")));
        Assert.False(File.Exists(At("added.dll")));
        Assert.Equal("my save", File.ReadAllText(At("userdata/save")));
        Assert.False(Directory.Exists(Work));
    }

    [Theory]
    [InlineData("1.0.6", true)]
    [InlineData("1.1.0", false)]
    [InlineData("1.2.0", false)]
    public async Task Only_a_newer_release_is_offered(string current, bool offered)
    {
        Publish(Zip(Release));
        Assert.Equal(offered, await Checker(current).CheckAsync(Token) is { Name: "1.1.0" });
    }

    [Theory]
    [InlineData("1.0.6+85b27f6aaaa", "1.0.6")]
    [InlineData("1.0.6 (85b27f6)", "1.0.6")]
    [InlineData("1.0.6", "1.0.6")]
    [InlineData(null, "0.0.0")]
    public void A_build_knows_its_version(string? informational, string expected) =>
        Assert.Equal(expected, ReleaseVersion.Name(ReleaseVersion.OfBuild(informational)));

    [Fact]
    public async Task The_question_to_GitHub_says_nothing_about_the_player()
    {
        Publish(Zip(Release));
        await Checker().CheckAsync(Token);

        var request = Assert.Single(_web.Asked);
        Assert.Equal("TopSpin4RecompLauncher/1.0.6", request.Headers.UserAgent.ToString());
        Assert.Equal(["Accept", "User-Agent"], request.Headers.Select(header => header.Key).Order());
    }

    [Fact]
    public async Task A_release_is_not_offered_without_a_hash_or_from_another_address()
    {
        Publish(Zip(Release), digest: "");
        Assert.Null(await Checker().CheckAsync(Token));

        // The real feed only takes links to this project's own releases; the fake answer points elsewhere.
        var json = JsonSerializer.Serialize(new { tag_name = "v9.0.0", html_url = "https://github.com/x", assets = new[] { new {
            name = "TopSpin4Recomp-9.0.0.zip", size = 1, browser_download_url = "https://example.org/zip", digest = "sha256:" + new string('0', 64) } } });
        _web.Answer = _ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json) };
        Assert.Null(await new UpdateChecker(new HttpClient(_web), new Version(1, 0, 6)).CheckAsync(Token));
    }

    [Theory]
    [InlineData(HttpStatusCode.Forbidden, "in an hour")]
    [InlineData(HttpStatusCode.InternalServerError, "500")]
    public async Task A_refused_check_says_what_to_do(HttpStatusCode status, string expected)
    {
        _web.Answer = _ => new HttpResponseMessage(status);
        Assert.Contains(expected, (await Assert.ThrowsAsync<UpdateException>(() => Checker().CheckAsync(Token))).Message);
    }

    [Fact]
    public async Task An_answer_that_is_not_a_release_is_a_plain_failure()
    {
        _web.Answer = _ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("<html>sign in to the hotel wifi</html>") };
        await Assert.ThrowsAsync<UpdateException>(() => Checker().CheckAsync(Token));
    }

    [Fact]
    public void The_notes_keep_headings_and_bullets_as_plain_text()
    {
        var notes = ReleaseNotes.Parse("Unofficial port.\n\n### Added\n\n- The game now **fills** 16:10 screens (#23, #25).\r\n  See [the help](https://x.y).\n\nA paragraph.\n\n### Changed\n\n### Fixed\n* A `crash`.\n\nSHA-256");

        Assert.Equal(["Added", "Fixed"], notes.Select(section => section.Heading));
        Assert.Equal(["The game now fills 16:10 screens. See the help."], notes[0].Items);
        Assert.Equal(["A crash."], notes[1].Items);
    }

    private async Task<UpdateInstaller> Prepared(byte[] zip)
    {
        Publish(zip);
        var installer = Installer();
        await installer.PrepareAsync((await Checker().CheckAsync(Token))!, null, Token);
        return installer;
    }

    [Fact]
    public async Task An_update_replaces_the_program_and_leaves_the_players_folders()
    {
        WriteInstall();
        var installer = await Prepared(Zip(Release));
        // Nothing has changed yet.
        Assert.Equal("old game", File.ReadAllText(At("topspin4.exe")));

        var restarted = "";
        installer.Install(() => restarted = File.ReadAllText(At("topspin4-launcher.exe")));

        Assert.Equal("new launcher", restarted);
        Assert.Equal("new game", File.ReadAllText(At("topspin4.exe")));
        Assert.Equal("new sound", File.ReadAllText(At("sounds/a.wav")));
        Assert.Equal("added", File.ReadAllText(At("added.dll")));
        Assert.Equal("my save", File.ReadAllText(At("userdata/save")));
        Assert.Equal("my disc", File.ReadAllText(At("gamedata/disc")));

        Assert.False(Installer().Recover(updated: true));
        await Installer().CleanUpAsync();
        Assert.False(Directory.Exists(Work));
        Assert.Equal("new game", File.ReadAllText(At("topspin4.exe")));
    }

    [Fact]
    public async Task An_update_that_cannot_restart_puts_everything_back()
    {
        WriteInstall();
        var installer = await Prepared(Zip(Release));

        Assert.Throws<UpdateException>(() => installer.Install(() => throw new IOException("no")));

        AssertUntouched();
    }

    [Fact]
    public async Task An_update_the_power_cut_off_is_undone_at_the_next_start()
    {
        WriteInstall();
        (await Prepared(Zip(Release))).Dispose();
        // As Install leaves it part way: two files swapped, one added, the Launcher still the old one.
        File.WriteAllLines(Path.Combine(Work, "installing.txt"), ["added.dll", "new-folder/never-made.txt"]);
        Directory.CreateDirectory(Path.Combine(Work, "old", "sounds"));
        File.Move(At("topspin4.exe"), Path.Combine(Work, "old", "topspin4.exe"));
        File.Move(Path.Combine(Work, "new", "topspin4.exe"), At("topspin4.exe"));
        File.Move(Path.Combine(Work, "new", "added.dll"), At("added.dll"));
        File.Move(At("sounds/a.wav"), Path.Combine(Work, "old", "sounds", "a.wav"));

        Assert.True(Installer().Recover(updated: false));

        AssertUntouched();
    }

    [Fact]
    public async Task A_finished_update_is_not_undone_when_the_power_goes_before_the_restart()
    {
        WriteInstall();
        var installer = await Prepared(Zip(Release));
        var undone = true;

        // What a start at that moment would do, without --updated.
        installer.Install(() =>
        {
            installer.Dispose();
            undone = Installer().Recover(updated: false);
        });

        Assert.False(undone);
        Assert.Equal("new game", File.ReadAllText(At("topspin4.exe")));
    }

    [Fact]
    public async Task The_power_going_right_after_the_last_file_keeps_the_new_version()
    {
        WriteInstall();
        var installer = await Prepared(Zip(Release));
        installer.Install(() => { });
        // As it was one step earlier: every file is in place, and the note of the swap is still there.
        File.WriteAllLines(Path.Combine(Work, "installing.txt"), ["added.dll"]);

        Assert.False(Installer().Recover(updated: false));
        await Installer().CleanUpAsync();

        Assert.Equal("new game", File.ReadAllText(At("topspin4.exe")));
        Assert.Equal("added", File.ReadAllText(At("added.dll")));
        Assert.False(Directory.Exists(Work));
    }

    [Fact]
    public async Task Old_files_that_cannot_go_back_yet_are_kept_until_they_can()
    {
        WriteInstall();
        var installer = await Prepared(Zip(Release));
        var update = (await Checker().CheckAsync(Token))!;
        var inTheWay = At("topspin4.exe/in use");
        Assert.Throws<UpdateException>(() => installer.Install(() =>
        {
            File.Delete(At("topspin4.exe"));
            Write(inTheWay, "");
            throw new IOException("no");
        }));

        // Neither another try nor the next start may throw the only copy away.
        await Assert.ThrowsAsync<UpdateException>(() => installer.PrepareAsync(update, null, Token));
        installer.Dispose();
        Assert.False(Installer().Recover(updated: false));
        await Installer().CleanUpAsync();
        Assert.Equal("old game", File.ReadAllText(Path.Combine(Work, "old", "topspin4.exe")));

        Directory.Delete(At("topspin4.exe"), recursive: true);
        Assert.True(Installer().Recover(updated: false));
        AssertUntouched();
    }

    [Fact]
    public async Task Notes_the_disk_lost_do_not_stop_the_Launcher_from_starting()
    {
        WriteInstall();
        (await Prepared(Zip(Release))).Dispose();
        Directory.CreateDirectory(Path.Combine(Work, "old"));
        File.Move(At("topspin4.exe"), Path.Combine(Work, "old", "topspin4.exe"));
        File.WriteAllBytes(Path.Combine(Work, "installing.txt"), new byte[40]);

        Assert.True(Installer().Recover(updated: false));

        AssertUntouched();
    }

    [Fact]
    public async Task An_undone_update_says_when_the_Launcher_that_runs_is_the_wrong_one()
    {
        WriteInstall();
        (await Prepared(Zip(Release))).Dispose();
        File.WriteAllLines(Path.Combine(Work, "installing.txt"), ["added.dll"]);
        Directory.CreateDirectory(Path.Combine(Work, "old"));
        File.Move(At("topspin4-launcher.exe"), Path.Combine(Work, "old", "topspin4-launcher.exe"));
        File.Move(Path.Combine(Work, "new", "topspin4-launcher.exe"), At("topspin4-launcher.exe"));

        var installer = Installer();
        Assert.True(installer.Recover(updated: false));

        Assert.True(installer.LauncherWentBack);
        AssertUntouched();
    }

    [Fact]
    public async Task A_second_Launcher_leaves_a_waiting_update_alone()
    {
        WriteInstall();
        var installer = await Prepared(Zip(Release));

        Assert.False(Installer().Recover(updated: false));
        await Installer().CleanUpAsync();
        installer.Install(() => { });

        Assert.Equal("new game", File.ReadAllText(At("topspin4.exe")));
    }

    [Fact]
    public async Task An_update_whose_files_are_gone_fails_and_changes_nothing()
    {
        WriteInstall();
        var installer = await Prepared(Zip(Release));
        Directory.Delete(Path.Combine(Work, "new"), recursive: true);

        Assert.Throws<UpdateException>(() => installer.Install(() => { }));

        AssertUntouched();
    }

    [Fact]
    public async Task A_damaged_download_is_not_installed()
    {
        WriteInstall();
        Publish(Zip(Release), digest: "sha256:" + new string('0', 64));
        var update = (await Checker().CheckAsync(Token))!;

        await Assert.ThrowsAsync<UpdateException>(() => Installer().PrepareAsync(update, null, Token));

        AssertUntouched();
    }

    [Theory]
    [InlineData("userdata/save")]
    [InlineData("GameData/disc")]
    [InlineData("../outside.txt")]
    public async Task A_release_with_a_file_where_none_belongs_is_refused(string path)
    {
        WriteInstall();
        await Assert.ThrowsAsync<UpdateException>(() => Prepared(Zip([.. Release, (path, "bad")])));
        AssertUntouched();
    }

    [Fact]
    public async Task A_full_drive_is_noticed_before_the_download()
    {
        WriteInstall();
        _space.Free = 10;
        await Assert.ThrowsAsync<UpdateException>(() => Prepared(Zip(Release)));
        Assert.Single(_web.Asked);
        AssertUntouched();
    }

    private UpdateModel Model() => new(Checker(), Installer(), new LauncherPreferences(At("userdata")));

    [Fact]
    public async Task A_check_at_start_that_fails_stays_silent_and_one_the_player_asked_for_does_not()
    {
        var model = Model();
        await model.CheckAsync(asked: false);
        Assert.True(model is { State: UpdateState.Unknown, Problem: null });

        await model.CheckAsync(asked: true);
        Assert.Equal(UpdateState.CheckFailed, model.State);
        Assert.NotNull(model.Problem);
    }

    [Fact]
    public async Task Turned_off_it_asks_nothing_until_the_player_does()
    {
        Publish(Zip(Release));
        await Model().SetChecksAtStartAsync(false);

        var model = Model();
        Assert.False(model.ChecksAtStart);
        await model.CheckAsync(asked: false);
        Assert.Empty(_web.Asked);

        await model.CheckAsync(asked: true);
        Assert.Equal(UpdateState.Available, model.State);
    }

    [Fact]
    public async Task The_model_downloads_then_installs_and_a_failure_can_be_tried_again()
    {
        WriteInstall();
        Publish(Zip(Release));
        var model = Model();
        await model.CheckAsync(asked: false);
        var good = _web.Answer;
        _web.Answer = _ => new HttpResponseMessage(HttpStatusCode.BadGateway);
        await model.DownloadAsync();
        Assert.Equal(UpdateState.Available, model.State);
        Assert.Contains("502", model.Problem);

        _web.Answer = good;
        await model.DownloadAsync();
        Assert.Equal(UpdateState.ReadyToInstall, model.State);
        Assert.Null(model.Problem);
        Assert.True(model.Install(() => { }));
        Assert.Equal("new game", File.ReadAllText(At("topspin4.exe")));
    }
}
