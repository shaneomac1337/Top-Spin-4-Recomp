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
    public static bool IsRunning(string gameExe)
    {
        var path = Path.GetFullPath(gameExe);
        foreach (var process in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(gameExe)))
        {
            using (process)
            {
                try
                {
                    if (string.Equals(process.MainModule?.FileName, path, StringComparison.OrdinalIgnoreCase)) return true;
                }
                catch (Exception error) when (error is Win32Exception or InvalidOperationException)
                {
                    // It ended meanwhile, or belongs to someone else.
                }
            }
        }
        return false;
    }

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
        if (IsRunning(install.GameExe))
        {
            output.WriteLine("The game is already running.");
            return EasySetup.AlreadyRunningExitCode;
        }
        var failed = await new EasySetup(install.Flow, output, onProgress).PrepareForPlayAsync(cancel);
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
