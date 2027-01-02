using System.Diagnostics;
using TopSpin4.Launcher.Core;

namespace TopSpin4.Launcher;

/// <summary>Puts the update parts together for this install.</summary>
internal static class Updates
{
    // One for the whole process. The timeout is for an answer to start; a download that runs has its own stall check.
    public static HttpClient Http { get; } = new() { Timeout = TimeSpan.FromSeconds(30) };

    public static UpdateInstaller Installer(GameInstall install) => new(install.Folder, Http, new DriveDiskSpace());

    public static UpdateModel Model(GameInstall install, Version current, string? feed) =>
        new(new UpdateChecker(Http, current, feed is null ? null : new Uri(feed)), Installer(install), new LauncherPreferences(install.UserDataRoot));

    /// <summary>
    /// Call before the Launcher's exe is swapped. It is a single file, and .NET reads each part of itself from the exe's path
    /// when it is first needed, which after the swap is another version. So this runs what comes after the swap once, in vain.
    /// </summary>
    public static void LoadWhatRestartNeeds() =>
        TryStart(new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory, UpdateInstaller.WorkFolderName, "none.exe"))
        {
            UseShellExecute = false, WorkingDirectory = AppContext.BaseDirectory, ArgumentList = { "--updated=0" },
        });

    public static bool TryStart(ProcessStartInfo start)
    {
        try
        {
            Process.Start(start)?.Dispose();
            return true;
        }
        catch (Exception error) when (error is InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            return false;
        }
    }

    /// <summary>
    /// Runs the Launcher that is back under this one's name, with the same command line. <paramref name="wait"/> passes its
    /// exit code on, for a caller that waits for this process.
    /// </summary>
    public static int HandOver(string[] args, bool wait)
    {
        var start = new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory, UpdateInstaller.LauncherExeName))
        {
            UseShellExecute = false, WorkingDirectory = Environment.CurrentDirectory,
        };
        foreach (var argument in args) start.ArgumentList.Add(argument);
        try
        {
            using var other = Process.Start(start);
            if (!wait || other is null) return 0;
            other.WaitForExit();
            return other.ExitCode;
        }
        catch (Exception error) when (error is InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            // The files are right again, so the player's next start works.
            return 1;
        }
    }

    /// <summary>How the new Launcher starts: on the same folders as this one, and told what it is.</summary>
    public static ProcessStartInfo Restart(LauncherOptions options, string version)
    {
        var start = new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory, UpdateInstaller.LauncherExeName))
        {
            UseShellExecute = false,
            WorkingDirectory = AppContext.BaseDirectory,
        };
        start.ArgumentList.Add("--updated=" + version);
        if (options.CacheRoot is { } cache) start.ArgumentList.Add("--cache=" + Path.GetFullPath(cache));
        if (options.UserDataRoot is { } user) start.ArgumentList.Add("--user-data=" + Path.GetFullPath(user));
        if (options.GameExe is { } exe) start.ArgumentList.Add("--game-exe=" + Path.GetFullPath(exe));
        if (options.UpdateFeed is { } feed) start.ArgumentList.Add("--update-feed=" + feed);
        return start;
    }
}
