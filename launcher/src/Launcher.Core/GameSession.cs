using System.ComponentModel;
using System.Diagnostics;

namespace TopSpin4.Launcher.Core;

/// <summary>Starts the game and says how it ended, for the window's Play and for <c>--play</c>.</summary>
public static class GameSession
{
    /// <summary>How Play (or Safe start) runs the game.</summary>
    /// <param name="userDataRoot">
    /// Set only when the command line moved the user data folder; otherwise the game finds the same folder itself.
    /// </param>
    public static ProcessStartInfo StartInfo(string gameExe, PreparedData prepared, string? userDataRoot, bool safe)
    {
        var start = new ProcessStartInfo(gameExe)
        {
            UseShellExecute = false,
            WorkingDirectory = Path.GetDirectoryName(Path.GetFullPath(gameExe))!,
        };
        List<string> extra = [];
        if (userDataRoot is not null) extra.Add("--user_data_root=" + Path.GetFullPath(userDataRoot));
        foreach (var argument in safe ? LaunchArguments.SafeStart(prepared, extra) : LaunchArguments.Play(prepared, extra))
            start.ArgumentList.Add(argument);
        return start;
    }

    /// <summary>A copy of this install's game runs already (one of another folder doesn't count).</summary>
    public static bool IsRunning(string gameExe) => Running(gameExe).Any;

    /// <summary>
    /// Also whether it has a window. Without one it is a preparing step the player stopped waiting for (the Launcher never ends
    /// those, see <see cref="StreamingPrepareRunner"/>), or a game in its first moment.
    /// </summary>
    private static (bool Any, bool HasWindow) Running(string gameExe)
    {
        var any = false;
        var path = Path.GetFullPath(gameExe);
        foreach (var process in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(gameExe)))
        {
            using (process)
            {
                try
                {
                    if (string.Equals(process.MainModule?.FileName, path, StringComparison.OrdinalIgnoreCase))
                    {
                        any = true;
                        if (process.MainWindowHandle != 0) return (true, true);
                    }
                }
                catch (Exception error) when (error is Win32Exception or InvalidOperationException)
                {
                    // It ended meanwhile, or belongs to someone else.
                }
            }
        }
        return (any, false);
    }

    /// <summary>How long <see cref="PlayAsync"/> waits for a preparing step that still runs; one never takes longer.</summary>
    private static readonly TimeSpan PreparingLimit = TimeSpan.FromMinutes(10);

    /// <summary>
    /// <c>--play</c>: gets the game ready if something is stale, starts it and waits for it.
    /// </summary>
    /// <param name="onStarting">The game is about to start: a progress window can go.</param>
    /// <returns>The exit code for the other launcher.</returns>
    public static async Task<int> PlayAsync(GameInstall install, LauncherOptions options, TextWriter output,
        Action<double, string>? onProgress, Action? onStarting, CancellationToken cancel)
    {
        if (!File.Exists(install.GameExe))
        {
            output.WriteLine(LaunchArguments.GameExeNotFound + ".");
            return EasySetup.NotSetUpExitCode;
        }
        var easy = new EasySetup(install.Flow, output, onProgress);
        for (var waited = Stopwatch.StartNew(); Running(install.GameExe) is { Any: true, HasWindow: false } && waited.Elapsed < PreparingLimit;)
        {
            easy.Wait("Finishing what was being prepared");
            await Task.Delay(500, cancel).ContinueWith(_ => { }, TaskScheduler.Default);
            if (cancel.IsCancellationRequested) return 0;
        }
        if (IsRunning(install.GameExe))
        {
            output.WriteLine("The game is already running.");
            return EasySetup.AlreadyRunningExitCode;
        }
        if (options.Managed)
        {
            install.RebuildIfCleared();
            install.LeaveMarkers();
        }
        var failed = await easy.PrepareForPlayAsync(cancel);
        // The player closed the progress window: they no longer want to play, and that is no failure.
        if (cancel.IsCancellationRequested) return 0;
        if (failed is { } code) return code;
        var start = StartInfo(install.GameExe, install.Flow.Prepared!, options.UserDataRoot, options.Safe);
        onStarting?.Invoke();
        try
        {
            using var game = Process.Start(start) ?? throw new InvalidOperationException("no process was started.");
            await game.WaitForExitAsync(CancellationToken.None);
            var report = GameExitReport.FromExit(game.ExitCode, GameExitReport.NewestSessionLog(install.LogsFolder));
            if (report.Message is { } message) output.WriteLine(message);
            return EasySetup.ExitCodeFor(report);
        }
        catch (Exception error) when (error is InvalidOperationException or Win32Exception)
        {
            install.Log("Start game: " + error.Message);
            output.WriteLine("The game could not be started: " + error.Message);
            return EasySetup.SetupFailedExitCode;
        }
    }
}
