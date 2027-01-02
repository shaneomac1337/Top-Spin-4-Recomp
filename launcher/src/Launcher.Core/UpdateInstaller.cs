using System.IO.Compression;
using System.Security.Cryptography;

namespace TopSpin4.Launcher.Core;

public enum UpdateStep
{
    Downloading,
    Unpacking,
    Installing,
}

/// <summary>How far an update is; the fraction is the download's, which is nearly all of the wait.</summary>
public sealed record UpdateProgress(UpdateStep Step, double Fraction, long BytesDone, long BytesTotal);

/// <summary>
/// Installs a release over this install. Everything is downloaded, checked against GitHub's hash and unpacked in
/// <see cref="WorkFolderName"/> inside the install first, so nothing in use changes until it is all there. Then each
/// program file is renamed aside and the new one put in its place, the Launcher's own last. A failure puts every old file
/// back; if the PC goes off in the middle, the next start does (<see cref="Recover"/>). The player's folders are never touched.
/// </summary>
public sealed class UpdateInstaller(string installFolder, HttpClient http, IDiskSpace space) : IDisposable
{
    public const string WorkFolderName = ".topspin4-update";
    public const string LauncherExeName = "topspin4-launcher.exe";

    /// <summary>What belongs to the player. A release never holds these, and one that did would be refused.</summary>
    public static readonly IReadOnlyList<string> PlayerFolders =
    [
        Preparation.GameDataFolderName, Preparation.UpdateDataFolderName, Preparation.ShaderCacheFolderName,
        UserDirectories.UserDataFolderName, "logs",
    ];

    private readonly string _install = Path.TrimEndingDirectorySeparator(Path.GetFullPath(installFolder));

    private string Work => Path.Combine(_install, WorkFolderName);
    private string Zip => Path.Combine(Work, "download.zip");
    private string New => Path.Combine(Work, "new");
    private string Old => Path.Combine(Work, "old");
    /// <summary>There while program files are being swapped: one relative path per line that did not exist before.</summary>
    private string Journal => Path.Combine(Work, "installing.txt");
    /// <summary>There once the swap is being taken back, so a start never takes what is left for a finished update.</summary>
    private string UndoMark => Path.Combine(Work, "undoing");
    /// <summary>Held open while this Launcher downloads, waits or installs, so a second one leaves the folder alone.</summary>
    private string LockFile => Path.Combine(Work, "in-use");
    private FileStream? _lock;

    /// <summary>Downloads, checks and unpacks the release. Nothing of the install changes; a stop or a failure leaves no trace.</summary>
    public async Task PrepareAsync(AvailableUpdate update, IProgress<UpdateProgress>? progress, CancellationToken cancel)
    {
        try
        {
            if (File.Exists(Journal) && !IsInUse() && !Undo())
                throw new UpdateException("Some old files of the last try could not be put back yet. Restart the PC and open the Launcher again.");
            Clean(throwOnFailure: true);
            // The zip, what it unpacks to, and some room to spare.
            if (space.FreeBytes(_install) < update.Size * 5)
                throw new UpdateException($"There is not enough free space for the update: it needs about {update.Size * 5 >> 20} MB. Free some space, then try again.");
            Directory.CreateDirectory(Work);
            File.SetAttributes(Work, File.GetAttributes(Work) | FileAttributes.Hidden);
            _lock = new FileStream(LockFile, FileMode.Create, FileAccess.ReadWrite, FileShare.None);
            await DownloadAsync(update, progress, cancel);
            progress?.Report(new UpdateProgress(UpdateStep.Unpacking, 1, update.Size, update.Size));
            await Task.Run(() => Unpack(cancel), cancel);
            File.Delete(Zip);
        }
        catch (Exception error)
        {
            Clean();
            if (error is OperationCanceledException && !cancel.IsCancellationRequested)
                throw new UpdateException("GitHub did not answer in time. Check your internet connection, then try again.", error);
            if (error is HttpRequestException or HttpIOException)
                throw new UpdateException("The download was interrupted. Check your internet connection, then try again.", error);
            if (error is IOException or UnauthorizedAccessException or InvalidDataException)
                throw new UpdateException("The update could not be saved: " + error.Message, error);
            throw;
        }
    }

    private async Task DownloadAsync(AvailableUpdate update, IProgress<UpdateProgress>? progress, CancellationToken cancel)
    {
        using var response = await http.GetAsync(update.Download, HttpCompletionOption.ResponseHeadersRead, cancel);
        if (!response.IsSuccessStatusCode)
            throw new UpdateException($"The update could not be downloaded (GitHub answered {(int)response.StatusCode}). Try again later.");
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        await using (var input = await response.Content.ReadAsStreamAsync(cancel))
        await using (var output = new FileStream(Zip, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 20))
        {
            var buffer = new byte[1 << 16];
            long done = 0;
            while (true)
            {
                // A connection that stays open but sends nothing would otherwise wait for ever.
                using var stall = CancellationTokenSource.CreateLinkedTokenSource(cancel);
                stall.CancelAfter(TimeSpan.FromSeconds(30));
                int read;
                try
                {
                    read = await input.ReadAsync(buffer, stall.Token);
                }
                catch (OperationCanceledException) when (!cancel.IsCancellationRequested)
                {
                    throw new UpdateException("The download stopped getting data. Check your internet connection, then try again.");
                }
                if (read == 0) break;
                done += read;
                if (done > update.Size) break;
                hash.AppendData(buffer, 0, read);
                await output.WriteAsync(buffer.AsMemory(0, read), cancel);
                progress?.Report(new UpdateProgress(UpdateStep.Downloading, (double)done / update.Size, done, update.Size));
            }
        }
        if (Convert.ToHexStringLower(hash.GetHashAndReset()) != update.Sha256)
            throw new UpdateException("The download is damaged, so it was not installed. Try again.");
    }

    private void Unpack(CancellationToken cancel)
    {
        using var zip = ZipFile.OpenRead(Zip);
        foreach (var entry in zip.Entries)
        {
            cancel.ThrowIfCancellationRequested();
            var name = entry.FullName.Replace('\\', '/');
            if (name.EndsWith('/')) continue;
            // Everything is in one folder named after the version.
            var relative = name[(name.IndexOf('/') + 1)..];
            if (SafePath.Inside(New, relative) is not { } target || PlayerFolders.Append(WorkFolderName)
                    .Contains(relative.Split('/')[0], StringComparer.OrdinalIgnoreCase))
                throw new UpdateException("The update holds a file it should not, so it was not installed.");
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            // On the disk before anything is renamed: Windows can keep the rename and lose the contents when the power goes.
            using var input = entry.Open();
            using var output = new FileStream(target, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            input.CopyTo(output);
            output.Flush(flushToDisk: true);
        }
        foreach (var needed in new[] { LaunchArguments.GameExeName, LauncherExeName })
            if (!File.Exists(Path.Combine(New, needed)))
                throw new UpdateException($"The update is missing {needed}, so it was not installed.");
    }

    /// <summary>
    /// Puts the prepared release in place. <paramref name="restart"/> then starts the new Launcher; the caller exits right after,
    /// because this process's own exe is no longer under its name.
    /// </summary>
    /// <exception cref="UpdateException">It failed, and everything is as it was.</exception>
    public void Install(Action restart)
    {
        try
        {
            // The Launcher last: until then a start after a power cut still finds one that can undo the rest.
            var files = Directory.EnumerateFiles(New, "*", SearchOption.AllDirectories)
                .Select(path => Path.GetRelativePath(New, path))
                .OrderBy(path => path.Equals(LauncherExeName, StringComparison.OrdinalIgnoreCase)).ToList();
            var added = files.Where(file => !File.Exists(Path.Combine(_install, file))).ToList();
            WriteJournal(added);
            foreach (var file in files)
            {
                // Known to be free first, so the folder is without a Launcher for no longer than two renames take.
                if (file.Equals(LauncherExeName, StringComparison.OrdinalIgnoreCase)) WaitUntilFree(Path.Combine(New, file));
                var current = Path.Combine(_install, file);
                var aside = Path.Combine(Old, file);
                Directory.CreateDirectory(Path.GetDirectoryName(aside)!);
                Directory.CreateDirectory(Path.GetDirectoryName(current)!);
                if (File.Exists(current)) Rename(current, aside);
                Rename(Path.Combine(New, file), current);
            }
            // Complete: from here a start must not undo it, and only a new Launcher that can't be started does.
            File.Delete(Journal);
            try
            {
                restart();
            }
            catch
            {
                WriteJournal(added);
                throw;
            }
            Dispose();
        }
        catch (Exception error)
        {
            var undone = Undo();
            throw new UpdateException(undone
                ? "The update could not be installed, and nothing has changed. Close the game and other programs that use its folder, then try again. (" + error.Message + ")"
                : "The update could not be installed, and some old files could not be put back yet. Restart the PC and open the Launcher again. (" + error.Message + ")", error);
        }
    }

    private void WriteJournal(IEnumerable<string> added)
    {
        using var file = new FileStream(Journal, FileMode.Create, FileAccess.Write, FileShare.None);
        file.Write(System.Text.Encoding.UTF8.GetBytes(string.Concat(added.Select(path => path + "\n"))));
        file.Flush(flushToDisk: true);
    }

    private static void Rename(string from, string to) => Patiently(() => File.Move(from, to));

    private static void WaitUntilFree(string path) =>
        Patiently(() => new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None).Dispose());

    // A virus scanner holds a new file for a moment after it was written.
    private static void Patiently(Action step)
    {
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                step();
                return;
            }
            catch (Exception error) when (attempt < 10 && (error is IOException or UnauthorizedAccessException))
            {
                Thread.Sleep(200);
            }
        }
    }

    /// <summary>The Launcher that runs is the one an undone update had put in: the old one is back under its name.</summary>
    public bool LauncherWentBack { get; private set; }

    /// <summary>Puts the old files back; false when one could not be (it stays aside for the next try).</summary>
    private bool Undo()
    {
        try
        {
            return UndoAll();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private bool UndoAll()
    {
        var complete = true;
        void Try(Action step)
        {
            try
            {
                step();
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                complete = false;
            }
        }
        try
        {
            if (File.Exists(Journal)) File.WriteAllText(UndoMark, "");
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // Only a second power cut, in the middle of this, would need it.
        }
        if (Directory.Exists(Old))
            foreach (var aside in Directory.EnumerateFiles(Old, "*", SearchOption.AllDirectories)
                         .OrderBy(path => Path.GetRelativePath(Old, path).Equals(LauncherExeName, StringComparison.OrdinalIgnoreCase)).ToList())
                Try(() => PutBack(aside));
        if (File.Exists(Journal))
            // A line the disk lost reads as zeros.
            foreach (var added in File.ReadAllLines(Journal).Where(line => line.Length > 0 && !line.Contains('\0')))
                if (SafePath.Inside(_install, added) is { } path && File.Exists(path)) Try(() => File.Delete(path));
        if (!complete) return false;
        Try(() => File.Delete(Journal));
        Clean();
        return true;
    }

    // The new file goes aside first: an exe that runs (this very Launcher, at the next start) can be renamed but not replaced.
    private void PutBack(string aside)
    {
        var relative = Path.GetRelativePath(Old, aside);
        var target = Path.Combine(_install, relative);
        string? taken = null;
        if (File.Exists(target))
        {
            taken = Path.Combine(Work, "taken", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path.GetDirectoryName(taken)!);
            Rename(target, taken);
        }
        try
        {
            Rename(aside, target);
        }
        catch when (taken is not null)
        {
            // Better the new file than none until the next try.
            File.Move(taken, target);
            throw;
        }
        if (relative.Equals(LauncherExeName, StringComparison.OrdinalIgnoreCase)) LauncherWentBack = true;
    }

    /// <summary>A start has an unfinished swap to look at.</summary>
    public bool WasCutOff => File.Exists(Journal);

    /// <summary>
    /// At every start: puts the old version back when an update was cut off part way (the PC went off). Not when the
    /// Launcher was started by the update itself (<paramref name="updated"/>).
    /// </summary>
    /// <returns>True when a cut-off update was undone.</returns>
    public bool Recover(bool updated)
    {
        if (updated || !File.Exists(Journal) || IsInUse()) return false;
        // Every new file was in place already: only the note of it was left.
        if (!File.Exists(UndoMark) && Directory.Exists(New) && !Directory.EnumerateFiles(New, "*", SearchOption.AllDirectories).Any())
        {
            try
            {
                File.Delete(Journal);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                // The next start tries again.
            }
            return false;
        }
        return Undo();
    }

    /// <summary>Another Launcher is working in the folder.</summary>
    private bool IsInUse()
    {
        if (_lock is not null || !File.Exists(LockFile)) return false;
        try
        {
            using var mine = new FileStream(LockFile, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
            return false;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return true;
        }
    }

    /// <summary>Lets go of the work folder; what is in it stays.</summary>
    public void Dispose()
    {
        _lock?.Dispose();
        _lock = null;
    }

    /// <summary>Removes what a finished update left. The old Launcher may still be closing, so it tries for a moment.</summary>
    public async Task CleanUpAsync()
    {
        for (var attempt = 0; attempt < 20 && !File.Exists(Journal) && !Clean(); attempt++) await Task.Delay(250);
    }

    private bool Clean(bool throwOnFailure = false)
    {
        try
        {
            if (IsInUse()) throw new IOException("Another Launcher window is updating this folder.");
            // Old files that still have to go back are the only copies of them.
            if (File.Exists(Journal)) throw new IOException("The last update is not put back yet.");
            Dispose();
            if (!Directory.Exists(Work)) return true;
            // A file the player marked read-only can be renamed, but not deleted.
            foreach (var file in new DirectoryInfo(Work).EnumerateFiles("*", SearchOption.AllDirectories))
                if (file.IsReadOnly) file.IsReadOnly = false;
            Directory.Delete(Work, recursive: true);
            return true;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            if (throwOnFailure) throw;
            return false;
        }
    }
}
