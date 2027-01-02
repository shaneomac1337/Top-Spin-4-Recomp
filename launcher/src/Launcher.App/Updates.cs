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

    /// <summary>How the new Launcher starts: on the same folders as this one, and told what it is.</summary>
    public static ProcessStartInfo Restart(LauncherOptions options, string version)
    {
        var start = new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory, UpdateInstaller.LauncherExeName))
        {
            UseShellExecute = false,
            WorkingDirectory = AppContext.BaseDirectory,
        };
        start.ArgumentList.Add("--updated=" + version);
        if (options.CacheRoot is { } cache) start.ArgumentList.Add("--cache=" + cache);
        if (options.UserDataRoot is { } user) start.ArgumentList.Add("--user-data=" + user);
        if (options.GameExe is { } exe) start.ArgumentList.Add("--game-exe=" + exe);
        if (options.UpdateFeed is { } feed) start.ArgumentList.Add("--update-feed=" + feed);
        return start;
    }
}
