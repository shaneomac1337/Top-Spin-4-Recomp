namespace TopSpin4.Launcher.Core;

public enum UpdateState
{
    /// <summary>Not asked yet, turned off, or the check at start could not reach GitHub.</summary>
    Unknown,
    Checking,
    UpToDate,
    CheckFailed,
    Available,
    Downloading,
    /// <summary>Downloaded and checked; the next step replaces the program files and restarts the Launcher.</summary>
    ReadyToInstall,
    Installing,
}

/// <summary>
/// Updates as a model with no UI: Home's update line, the Update page and the Settings row all draw this one. It looks for a
/// newer release at start unless the player turned that off, and installs one only when the player asks. Nothing here ever
/// stands in the way of Play.
/// </summary>
public sealed class UpdateModel(UpdateChecker checker, UpdateInstaller installer, LauncherPreferences preferences)
{
    private CancellationTokenSource? _stop;

    public UpdateState State { get; private set; }
    public AvailableUpdate? Update { get; private set; }
    public UpdateProgress? Progress { get; private set; }

    /// <summary>Why the last check, download or install did not work; null otherwise.</summary>
    public string? Problem { get; private set; }

    /// <summary>What a downloaded update waits for, when it can't be installed yet; null otherwise.</summary>
    public string? Waiting { get; private set; }

    /// <param name="reason">Null: for nothing, but the player finishes it.</param>
    public void WaitFor(string? reason)
    {
        if (State != UpdateState.ReadyToInstall || Waiting == reason) return;
        Waiting = reason;
        Changed?.Invoke();
    }

    public bool ChecksAtStart => preferences.CheckForUpdates;

    /// <summary>Raised on whichever thread changed the model; the window marshals it.</summary>
    public event Action? Changed;

    /// <summary>Turns the check at start on or off; on also checks now.</summary>
    public async Task SetChecksAtStartAsync(bool on)
    {
        if (on == ChecksAtStart) return;
        try
        {
            preferences.CheckForUpdates = on;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Problem = "The choice could not be saved: " + error.Message;
        }
        Changed?.Invoke();
        if (on && ChecksAtStart && State == UpdateState.Unknown) await CheckAsync(asked: false);
    }

    /// <param name="asked">The player pressed "Check now": then a failure is shown. At start it is not worth a message.</param>
    public async Task CheckAsync(bool asked)
    {
        if (State is UpdateState.Checking or UpdateState.Downloading or UpdateState.ReadyToInstall or UpdateState.Installing) return;
        if (!asked && (!ChecksAtStart || Update is not null)) return;
        var known = Update;
        Set(UpdateState.Checking);
        try
        {
            Update = await checker.CheckAsync();
            Set(Update is null ? UpdateState.UpToDate : UpdateState.Available);
        }
        catch (UpdateException error)
        {
            // An update found earlier is still there.
            if (known is not null) Set(UpdateState.Available);
            else Set(asked ? UpdateState.CheckFailed : UpdateState.Unknown, asked ? error.Message : null);
        }
    }

    /// <summary>Downloads the update; it then waits in <see cref="UpdateState.ReadyToInstall"/>.</summary>
    public async Task DownloadAsync()
    {
        if (State != UpdateState.Available || Update is not { } update) return;
        using var stop = new CancellationTokenSource();
        _stop = stop;
        Progress = null;
        Set(UpdateState.Downloading);
        try
        {
            var percent = -1;
            await Task.Run(() => installer.PrepareAsync(update, new ProgressRelay<UpdateProgress>(report =>
            {
                Progress = report;
                // Each percent is enough for the bar.
                if ((int)(report.Fraction * 100) == percent && report.Step == UpdateStep.Downloading) return;
                percent = (int)(report.Fraction * 100);
                Changed?.Invoke();
            }), stop.Token), CancellationToken.None);
            Set(UpdateState.ReadyToInstall);
        }
        catch (OperationCanceledException)
        {
            Set(UpdateState.Available);
        }
        catch (UpdateException error)
        {
            Set(UpdateState.Available, error.Message);
        }
        finally
        {
            _stop = null;
        }
    }

    public void Stop() => _stop?.Cancel();

    /// <summary>
    /// Replaces the program files and starts the new Launcher with <paramref name="restart"/>; true when this one has to
    /// exit at once.
    /// </summary>
    public bool Install(Action restart)
    {
        if (State != UpdateState.ReadyToInstall) return false;
        Set(UpdateState.Installing);
        try
        {
            installer.Install(restart);
            return true;
        }
        catch (UpdateException error)
        {
            Set(UpdateState.Available, error.Message);
            return false;
        }
    }

    /// <summary>"Downloading  43%, 37 of 85 MB".</summary>
    public string ProgressText => Progress switch
    {
        { Step: UpdateStep.Downloading } progress =>
            $"Downloading  {(int)(progress.Fraction * 100)}%, {Megabytes(progress.BytesDone)} of {Megabytes(progress.BytesTotal)} MB",
        { Step: UpdateStep.Unpacking } => "Unpacking",
        _ => "Starting the download",
    };

    public static long Megabytes(long bytes) => (long)Math.Round(bytes / 1e6);

    private void Set(UpdateState state, string? problem = null)
    {
        State = state;
        Problem = problem;
        Waiting = null;
        Changed?.Invoke();
    }
}

/// <summary>The Launcher's own choices, kept in <c>userdata</c> beside the game's Settings file (which only holds the game's).</summary>
public sealed class LauncherPreferences(string userFolder)
{
    public const string FileName = "launcher-settings.txt";
    private const string CheckKey = "check_for_updates=";

    private string FilePath => Path.Combine(userFolder, FileName);

    /// <summary>Look for a newer release when the Launcher opens; on unless the player turned it off.</summary>
    public bool CheckForUpdates
    {
        get
        {
            try
            {
                return !File.Exists(FilePath) || !File.ReadLines(FilePath).Any(line => line.Trim() == CheckKey + "false");
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                // A choice that can't be read might have been "no".
                return false;
            }
        }
        set
        {
            Directory.CreateDirectory(userFolder);
            File.WriteAllText(FilePath, CheckKey + (value ? "true" : "false") + "\n");
        }
    }
}
