using System.Globalization;
using TopSpin4.Launcher.Core;

namespace TopSpin4.Launcher.Tests;

/// <summary>What RecompLauncher reads from --setup (its developer guide, "Easy Setup").</summary>
public sealed class EasySetupTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("ts4-easy-").FullName;
    private readonly TestDisc _disc = new();
    private readonly FakeDiskSpace _space = new();

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private SetupFlow Flow(string? refusal = null) => new(new Preparation(Path.Combine(_root, "install"), FileManifest.Parse(_disc.ManifestText()),
        FileManifest.Parse(TestTitleUpdate.ManifestText()), _space, new FakeTime()), new FakeTime(), refusal: refusal);

    private string Iso()
    {
        var path = Path.Combine(_root, "game.iso");
        _disc.WriteImage(path);
        return path;
    }

    private string Update() => TestTitleUpdate.Package().WriteTo(Path.Combine(_root, "TU"));

    private string Text(string name)
    {
        var path = Path.Combine(_root, name);
        File.WriteAllText(path, "not a game file");
        return path;
    }

    private static async Task<(int Code, string[] Lines)> Run(SetupFlow flow, string? iso, string? update)
    {
        var output = new StringWriter();
        var code = await new EasySetup(flow, output).SetupAsync(iso, update, TestContext.Current.CancellationToken);
        return (code, output.ToString().Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries));
    }

    private static double[] Numbers(IEnumerable<string> lines) => lines.Where(line => line.StartsWith("progress "))
        .Select(line => double.Parse(line.Split(' ')[1], CultureInfo.InvariantCulture)).ToArray();

    [Fact]
    public async Task Play_waits_for_a_preparing_step_that_still_runs_instead_of_calling_it_the_game()
    {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "Uses a copy of sleep as the game without a window.");
        var folder = Directory.CreateDirectory(Path.Combine(_root, "play")).FullName;
        var exe = Path.Combine(folder, "ts4-stand-in");
        File.Copy("/usr/bin/sleep", exe);
        using var left = System.Diagnostics.Process.Start(exe, "1.5");
        var output = new StringWriter();

        var code = await GameSession.PlayAsync(new GameInstall(folder, gameExe: exe), new LauncherOptions(), output, null, null,
            TestContext.Current.CancellationToken);

        Assert.True(left.HasExited);
        Assert.Contains("Finishing what was being prepared", output.ToString());
        // Nothing is set up here, which is the next thing it looks at.
        Assert.Equal(EasySetup.NotSetUpExitCode, code);
    }

    [Fact]
    public void Graphics_cleared_in_RecompLauncher_are_rebuilt_whatever_opened_the_install_in_between()
    {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "Stands in for the game files with sparse files of their size.");
        var folder = Directory.CreateDirectory(Path.Combine(_root, "kept")).FullName;
        var moved = Directory.CreateDirectory(Path.Combine(_root, "moved")).FullName;
        foreach (var (name, manifest) in new[] { ("gamedata", FileManifest.Disc), ("updatedata", FileManifest.TitleUpdate) })
        {
            foreach (var entry in manifest.Files)
            {
                var path = Path.Combine(moved, name, entry.Path);
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                using var file = File.Create(path);
                file.SetLength(entry.Size);
            }
            File.WriteAllText(Path.Combine(moved, name, PreparedFolder.MarkerFileName), "manifest_version=" + manifest.Version);
        }
        var pack = Path.Combine(moved, "cache", ShaderPackFile.FileName);
        Directory.CreateDirectory(Path.GetDirectoryName(pack)!);
        File.WriteAllText(pack, "bad graphics");
        GameInstall Open() => new(folder, cacheRoot: moved);
        var standIn = Path.Combine(folder, "cache");

        Open().LeaveMarkers();
        Assert.True(Directory.Exists(standIn));
        Open().RebuildIfCleared();
        Assert.True(File.Exists(pack));

        Directory.Delete(standIn);
        // --setup, and this Launcher opened by hand, leave the markers again before the next Play.
        Open().LeaveMarkers();
        // The drive with the game files is not connected.
        Directory.Move(moved, moved + "-away");
        Open().RebuildIfCleared();
        Directory.Move(moved + "-away", moved);
        Open().RebuildIfCleared();

        Assert.False(File.Exists(pack));
        Assert.True(Directory.Exists(standIn));
    }

    [Fact]
    public async Task A_build_moves_forward_and_ends_at_one()
    {
        var (code, lines) = await Run(Flow(), Iso(), Update());

        Assert.Equal(0, code);
        var numbers = Numbers(lines);
        Assert.Equal(numbers.Order(), numbers);
        Assert.Equal("progress 1 Ready to play", lines[^1]);
        // Two different numbers between 0 and 1 are what opens RecompLauncher's setup window.
        Assert.True(numbers.Where(number => number is > 0 and < 1).Distinct().Count() > 1);
        Assert.Single(numbers, 1d);
        // RecompLauncher adds its own.
        Assert.DoesNotContain(lines, line => line.Contains(" left"));
    }

    [Fact]
    public async Task A_check_of_a_finished_setup_stays_on_one_number_and_needs_no_files()
    {
        await Run(Flow(), Iso(), Update());

        var (code, lines) = await Run(Flow(), null, null);

        Assert.Equal(0, code);
        Assert.Equal(["progress 0.01 Checking your game files", "progress 1 Already built"], lines);
    }

    [Fact]
    public async Task A_wrong_file_names_its_input_and_nothing_is_written()
    {
        var (code, lines) = await Run(Flow(), Text("other.iso"), Update());

        Assert.Equal(EasySetup.SetupFailedExitCode, code);
        Assert.StartsWith("wrong-input game ", lines[^1]);
        Assert.False(Directory.Exists(Path.Combine(_root, "install")));

        (code, lines) = await Run(Flow(), Iso(), Text("other-update"));

        Assert.Equal(EasySetup.SetupFailedExitCode, code);
        Assert.StartsWith("wrong-input update ", lines[^1]);
        Assert.False(Directory.Exists(Path.Combine(_root, "install")));
    }

    [Fact]
    public async Task A_full_drive_is_a_failure_with_its_reason_last_not_a_wrong_file()
    {
        _space.Free = 1000;

        var (code, lines) = await Run(Flow(), Iso(), Update());

        Assert.Equal(EasySetup.SetupFailedExitCode, code);
        Assert.Contains("space", lines[^1]);
        Assert.DoesNotContain(lines, line => line.StartsWith("wrong-input"));
    }

    [Fact]
    public async Task A_folder_that_cannot_be_written_to_says_so()
    {
        var (code, lines) = await Run(Flow("This folder can't be written to."), Iso(), Update());

        Assert.Equal(EasySetup.SetupFailedExitCode, code);
        Assert.Equal("This folder can't be written to.", lines[^1]);
    }

    [Fact]
    public async Task Play_needs_a_setup_and_is_silent_when_nothing_has_to_be_prepared()
    {
        var output = new StringWriter();
        Assert.Equal(EasySetup.NotSetUpExitCode, await new EasySetup(Flow(), output).PrepareForPlayAsync(TestContext.Current.CancellationToken));

        await Run(Flow(), Iso(), Update());
        output = new StringWriter();

        Assert.Null(await new EasySetup(Flow(), output).PrepareForPlayAsync(TestContext.Current.CancellationToken));
        Assert.Equal("", output.ToString());
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(GameExitReport.GpuFailureExitCode, EasySetup.GpuFailureExitCode)]
    [InlineData(GameExitReport.NativeUnavailableExitCode, EasySetup.NativeUnavailableExitCode)]
    [InlineData(7, 7)]
    [InlineData(0x100, 1)]
    public void Exit_codes_are_ones_RecompLauncher_can_explain(int game, int expected) =>
        Assert.Equal(expected, EasySetup.ExitCodeFor(GameExitReport.FromExit(game, null)));
}
