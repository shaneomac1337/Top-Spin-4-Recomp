namespace TopSpin4.Launcher.Core;

/// <summary>
/// One install as the Launcher works on it: its folders, the game exe and the setup that prepares it. The window and the
/// commands another launcher runs (<see cref="EasySetup"/>) both open it here, so they can't disagree.
/// </summary>
public sealed class GameInstall
{
    /// <summary>The folder the Launcher runs from: the install itself (ADR-0009).</summary>
    public string Folder { get; }
    public string UserDataRoot { get; }
    public string GameExe { get; }
    public GameFilesLocation Location { get; }
    public Preparation Preparation { get; }
    public SetupFlow Flow { get; }

    /// <summary>Why the install folder can't be used, or null (<see cref="UserDirectories.Refusal"/>).</summary>
    public string? Refusal { get; }

    public string ArtFolder => UserDirectories.ArtFolder(UserDataRoot);
    public string LogsFolder => Path.Combine(Path.GetDirectoryName(Path.GetFullPath(GameExe))!, "logs");

    /// <param name="cacheRoot">The command line's folder for the game files; it wins over the one the player moved them to.</param>
    /// <param name="userDataRoot">The command line's user data folder, else the install's own.</param>
    public GameInstall(string launcherDirectory, string? cacheRoot = null, string? userDataRoot = null, string? gameExe = null)
    {
        Folder = Path.TrimEndingDirectorySeparator(Path.GetFullPath(launcherDirectory));
        UserDataRoot = Path.GetFullPath(userDataRoot ?? UserDirectories.UserDataRoot(launcherDirectory));
        GameExe = gameExe ?? Path.Combine(launcherDirectory, LaunchArguments.GameExeName);
        Location = new GameFilesLocation(UserDataRoot);
        Preparation = new Preparation(Location.Resolve(cacheRoot, UserDirectories.PreparedDataRoot(launcherDirectory)));
        // A portable install writes beside the exe (ADR-0009): a folder that can't be written to is refused, never replaced
        // by a per-user one. With --user-data the developer's folder is the one checked.
        Refusal = UserDirectories.Refusal(userDataRoot is null ? Folder : UserDataRoot);
        // Setup ends with the shader step: the shaders of the game's archives and Modules, converted with the XenosRecomp
        // the release ships. A pack another XenosRecomp built is rebuilt before Play.
        var shaders = new ShaderPreparation(XenosRecompConverter.ShippedWith(launcherDirectory), ShaderConverter.Id,
            new GameModuleShaders(GameExe, Preparation, new StreamingPrepareRunner(TimeSpan.FromMinutes(10), "Reading the game's Module shaders")));
        // Then the pipeline step: the game's prepare-pipelines mode builds the pipeline store and the driver cache.
        var pipelines = new PipelinePreparation(GameExe, Preparation,
            new StreamingPrepareRunner(TimeSpan.FromMinutes(10), "Preparing pipelines"));
        // The disc row reads the disc's art the moment it accepts the disc. Once the disc is extracted (and at each start)
        // the art is read again from there if the art folder is missing or incomplete.
        Flow = new SetupFlow(Preparation, log: Log, readDiscArt: iso => DiscArt.FromIso(iso, ArtFolder, Log),
            readPreparedArt: root => DiscArt.RestoreFromFolder(root, ArtFolder, Log), refusal: Refusal, shaders: shaders,
            pipelines: pipelines);
    }

    /// <summary>
    /// The player may have moved the game files to another place. RecompLauncher looks for the finished-setup markers in the
    /// install itself (prepare.done in recomplauncher.json), so copies of them stay here too. Only it reads these.
    /// </summary>
    public void LeaveMarkers()
    {
        if (!GameFilesMoved || Preparation.Existing() is null) return;
        // A cleared stand-in stays away until RebuildIfCleared has seen it, whatever opens the install first.
        var cleared = ClearedByRecompLauncher;
        try
        {
            // Before the markers: with them and without it the install counts as cleared.
            if (!cleared) Directory.CreateDirectory(StandInCache);
            foreach (var name in new[] { Preparation.GameDataFolderName, Preparation.UpdateDataFolderName })
            {
                var copy = Path.Combine(Folder, name, PreparedFolder.MarkerFileName);
                Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
                File.Copy(Path.Combine(Preparation.CacheRoot, name, PreparedFolder.MarkerFileName), copy, overwrite: true);
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Log("Setup markers: " + error.Message);
        }
    }

    private bool GameFilesMoved =>
        !string.Equals(Path.TrimEndingDirectorySeparator(Path.GetFullPath(Preparation.CacheRoot)), Folder, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// RecompLauncher can only clear the <c>cache</c> in the install. When the game files were moved that one is an empty
    /// stand-in, so its being gone means the real one is to be built again.
    /// </summary>
    public void RebuildIfCleared()
    {
        // On a drive that is not there right now nothing can be rebuilt; the next Play with it does.
        if (!ClearedByRecompLauncher || Flow.Prepared is null) return;
        Flow.Repair();
        try
        {
            Directory.CreateDirectory(StandInCache);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Log("Setup markers: " + error.Message);
        }
    }

    private string StandInCache => Path.Combine(Folder, Preparation.ShaderCacheFolderName);

    private bool ClearedByRecompLauncher =>
        GameFilesMoved && File.Exists(Path.Combine(Folder, Preparation.GameDataFolderName, PreparedFolder.MarkerFileName))
        && !Directory.Exists(StandInCache);

    /// <summary>
    /// RecompLauncher keeps this install: it makes its own folder in every game it starts. It then also brings the updates, also
    /// when the player opens this Launcher by hand, for the gamertag.
    /// </summary>
    public bool KeptByRecompLauncher => Directory.Exists(Path.Combine(Folder, "recompdata"));

    /// <summary>The technical text behind a refused file or a failed setup goes to logs/launcher.log, with the game's logs.</summary>
    public void Log(string line)
    {
        try
        {
            Directory.CreateDirectory(LogsFolder);
            File.AppendAllText(Path.Combine(LogsFolder, "launcher.log"), $"{DateTime.Now:s} {line}{Environment.NewLine}");
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // The log is a convenience; a folder that can't be written to is not worth a message.
        }
    }
}
