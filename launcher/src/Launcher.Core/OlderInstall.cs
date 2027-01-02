using System.Diagnostics;
using System.Security.Cryptography;

namespace TopSpin4.Launcher.Core;

/// <summary>
/// A Top Spin 4 Recomp the player already has in another folder. Each release unzips into a folder of its own, so a new
/// version starts empty: setup offers to take over the game files, saves and settings instead of asking for the disc again.
/// Nothing is taken until the player says so.
/// </summary>
/// <param name="Folder">The install's folder.</param>
/// <param name="GameFilesRoot">The folder that holds its game files: itself, or where the player moved them.</param>
/// <param name="Version">"1.0.5", or null when its Launcher doesn't say.</param>
public sealed record OlderInstall(string Folder, string GameFilesRoot, string? Version)
{
    public string UserDataFolder => Path.Combine(Folder, UserDirectories.UserDataFolderName);

    /// <summary>The player keeps the game files outside that folder: they stay there, and this install uses them too.</summary>
    public bool GameFilesStay => !IsSameOrInside(GameFilesRoot, Folder);

    /// <summary><paramref name="folder"/> is inside this install's folder, so deleting this one would delete it too.</summary>
    public bool Holds(string folder) => IsSameOrInside(folder, Folder);

    /// <summary>The newest-used install near this one: its parent folder, or a folder beside it. Looks nowhere else.</summary>
    public static OlderInstall? FindNear(string install, Preparation preparation)
    {
        var mine = Path.TrimEndingDirectorySeparator(Path.GetFullPath(install));
        if (Path.GetDirectoryName(mine) is not { } parent) return null;
        // Windows' "Extract all" adds a folder around the zip's own, so the neighbours may be one level further up.
        var places = Path.GetDirectoryName(parent) is { } above && Path.GetFileName(parent).Equals(Path.GetFileName(mine), StringComparison.OrdinalIgnoreCase)
            ? new[] { parent, above } : [parent];
        return Newest(places.SelectMany(place => Folders(place).Prepend(place)).SelectMany(WithWrapped), mine, preparation);
    }

    /// <summary>The install the player means by <paramref name="picked"/>: that folder, the one around it, or one in it.</summary>
    public static OlderInstall? FromPick(string picked, string install, Preparation preparation)
    {
        var mine = Path.TrimEndingDirectorySeparator(Path.GetFullPath(install));
        var folder = Path.TrimEndingDirectorySeparator(Path.GetFullPath(picked));
        if (Read(folder, mine, preparation) is { } exact) return exact;
        // They opened the install and picked its gamedata or userdata folder.
        if (UpdateInstaller.PlayerFolders.Contains(Path.GetFileName(folder), StringComparer.OrdinalIgnoreCase)
            && Path.GetDirectoryName(folder) is { } around && Read(around, mine, preparation) is { } outer) return outer;
        return Newest(Folders(folder).SelectMany(WithWrapped), mine, preparation);
    }

    private static OlderInstall? Newest(IEnumerable<string> folders, string mine, Preparation preparation) =>
        folders.Select(folder => Read(folder, mine, preparation)).OfType<OlderInstall>().OrderByDescending(LastUsed).FirstOrDefault();

    private static OlderInstall? Read(string folder, string mine, Preparation preparation)
    {
        if (string.Equals(folder, mine, StringComparison.OrdinalIgnoreCase)) return null;
        // Our exe is there too: a folder that only happens to be named gamedata is not an install.
        if (!File.Exists(Path.Combine(folder, LaunchArguments.GameExeName))) return null;
        var root = new GameFilesLocation(Path.Combine(folder, UserDirectories.UserDataFolderName)).Current(folder);
        return preparation.CanTakeFrom(root) ? new OlderInstall(folder, root, VersionOf(folder)) : null;
    }

    private static IEnumerable<string> WithWrapped(string folder)
    {
        var inner = Path.Combine(folder, Path.GetFileName(folder));
        return Directory.Exists(inner) ? [folder, inner] : [folder];
    }

    private static IEnumerable<string> Folders(string folder)
    {
        try
        {
            return Directory.EnumerateDirectories(folder).ToList();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    private static DateTime LastUsed(OlderInstall install)
    {
        // The game writes a log on every start.
        var logs = Path.Combine(install.Folder, "logs");
        return Directory.GetLastWriteTimeUtc(Directory.Exists(logs) ? logs : install.Folder);
    }

    private static string? VersionOf(string folder)
    {
        try
        {
            var product = FileVersionInfo.GetVersionInfo(Path.Combine(folder, UpdateInstaller.LauncherExeName)).ProductVersion;
            var version = ReleaseVersion.OfBuild(product);
            return version > new Version(0, 0, 0) ? ReleaseVersion.Name(version) : null;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static bool IsSameOrInside(string path, string folder)
    {
        var inner = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
        var outer = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder)).TrimEnd(Path.DirectorySeparatorChar);
        return inner.Equals(outer, StringComparison.OrdinalIgnoreCase)
            || inner.StartsWith(outer + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Copies the saves, settings, achievements and disc art into <paramref name="userDataRoot"/>. The old ones stay where
    /// they are. Saves this install already has are never replaced: it then copies nothing.
    /// </summary>
    /// <returns>False when this install keeps its own saves.</returns>
    public bool CopyUserData(string userDataRoot, CancellationToken cancel)
    {
        if (!Directory.Exists(UserDataFolder)) return true;
        var files = Directory.EnumerateFiles(UserDataFolder, "*", SearchOption.AllDirectories)
            .Select(path => Path.GetRelativePath(UserDataFolder, path))
            // Where the game files are is this install's own business.
            .Where(path => !path.Equals(GameFilesLocation.FileName, StringComparison.OrdinalIgnoreCase)
                && !path.Equals(CopiesFileName, StringComparison.OrdinalIgnoreCase)).ToList();
        var saves = Path.Combine(userDataRoot, SavesFolderName);
        // A takeover that was stopped left copies here, and the player may have gone on playing the old version since. A save
        // that is still such a copy, or the same as the old one, is not this install's own.
        var record = Path.Combine(userDataRoot, CopiesFileName);
        // Its first line is the folder they came from: another install's saves are not to be mixed with them.
        string[] noted = File.Exists(record) ? File.ReadAllLines(record) : [];
        var same = noted.Length > 0 && noted[0].Equals(Folder, StringComparison.OrdinalIgnoreCase);
        var copies = same ? noted.ToHashSet(StringComparer.OrdinalIgnoreCase) : [];
        string Entry(string root, string file) => $"{Hash(Path.Combine(root, file))} {file}";
        if (Directory.Exists(saves) && Directory.EnumerateFiles(saves, "*", SearchOption.AllDirectories)
                .Where(path => !path.EndsWith(Taking, StringComparison.Ordinal)).Select(path => Path.GetRelativePath(userDataRoot, path))
                .Any(file => !copies.Contains(Entry(userDataRoot, file))
                    && !(File.Exists(Path.Combine(UserDataFolder, file)) && Entry(UserDataFolder, file) == Entry(userDataRoot, file)))) return false;
        Directory.CreateDirectory(userDataRoot);
        var old = Path.Combine(UserDataFolder, SavesFolderName);
        // Added to: until every file is copied again, the copies of the last try are here too.
        if (!same) File.WriteAllLines(record, [Folder]);
        File.AppendAllLines(record, files.Where(file => Path.Combine(UserDataFolder, file).StartsWith(old + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            .Select(file => Entry(UserDataFolder, file)));
        foreach (var file in files)
        {
            cancel.ThrowIfCancellationRequested();
            var target = Path.Combine(userDataRoot, file);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            // Under another name first: a copy that is cut off never looks like a save.
            using (var input = new FileStream(Path.Combine(UserDataFolder, file), FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            using (var output = new FileStream(target + Taking, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                input.CopyTo(output);
                output.Flush(flushToDisk: true);
            }
            File.Move(target + Taking, target, overwrite: true);
        }
        return true;
    }

    /// <summary>The game's saves inside <c>userdata</c>, named after its title ID.</summary>
    private static readonly string SavesFolderName = ReferenceBuild.TitleId.ToString("X8", System.Globalization.CultureInfo.InvariantCulture);

    private const string Taking = ".taking";

    /// <summary>In the new <c>userdata</c> until the takeover is done: the old folder, then the hash and path of every save copied.</summary>
    public const string CopiesFileName = "taking-over.txt";

    private static string Hash(string path)
    {
        using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        return Convert.ToHexStringLower(SHA256.HashData(file));
    }

    /// <summary>The takeover is done: from here on the saves are this install's own.</summary>
    public static void Finish(string userDataRoot)
    {
        try
        {
            File.Delete(Path.Combine(userDataRoot, CopiesFileName));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // It only matters to another takeover, and then only for saves nobody played on since.
        }
    }
}
