using System.Globalization;

namespace TopSpin4.Launcher.Core;

/// <summary>
/// What another launcher (RecompLauncher) runs instead of this one's window: <c>--setup</c> prepares the game from the
/// player's files and reports as RecompLauncher reads it, and <c>--play</c> gets the game ready and starts it.
/// <c>recomplauncher.json</c> names both. Both drive the window's own <see cref="SetupFlow"/>.
/// </summary>
/// <remarks>
/// The report, one line each: <c>progress &lt;0 to 1&gt; &lt;text&gt;</c>, and <c>wrong-input &lt;id&gt; &lt;reason&gt;</c>
/// for a file the player has to choose again. A run that builds nothing stays on one number and ends with
/// <c>progress 1 Already built</c>: that is how RecompLauncher tells a check from a build.
/// </remarks>
/// <param name="onProgress">Told every step of the way, for a window that shows it; from any thread.</param>
public sealed class EasySetup(SetupFlow flow, TextWriter output, Action<double, string>? onProgress = null)
{
    /// <summary>The input ids in <c>recomplauncher.json</c>.</summary>
    public const string GameInput = "game", TitleUpdateInput = "update";

    /// <summary>
    /// Exit codes of our own, which <c>recomplauncher.json</c> explains to the player. Proton keeps only the last 8 bits
    /// of a code, and a crash can come out as 3, 5 or 9, so these stay between 10 and 125.
    /// </summary>
    public const int SetupFailedExitCode = 10, NotSetUpExitCode = 20, AlreadyRunningExitCode = 21, GpuFailureExitCode = 22,
        NativeUnavailableExitCode = 23, ShadersFailedExitCode = 24;

    // A check stays on this number; a build moves between the two below and only its end is 1.
    private const double Checking = 0.01, FirstBuilt = 0.02, LastBuilt = 0.99;

    /// <summary>The progress given is of work that moves, not of a check or a wait.</summary>
    public static bool IsBuilding(double fraction) => fraction >= FirstBuilt;

    private readonly Lock _gate = new();
    private (int Percent, string Text) _last = (-1, "");

    /// <summary>Says that something has to end before the work here can start.</summary>
    public void Wait(string text) => Report(Checking, text);

    /// <summary>Prepares what is missing. What is already there is left alone, and its file is not opened.</summary>
    /// <returns>0, or the exit code; the reason is the last line written.</returns>
    public async Task<int> SetupAsync(string? disc, string? titleUpdate, CancellationToken cancel = default)
    {
        Report(Checking, "Checking your game files");
        if (flow.Phase == SetupPhase.Refused) return Fail(flow.Message);
        if (flow.Phase == SetupPhase.Ready)
        {
            await Task.Run(flow.RefreshArt, cancel);
            return Done("Already built");
        }
        // Both files are checked before the first byte is copied, so a wrong one is refused at once.
        if (flow.Disc.Needed)
        {
            if (disc is null) return Fail("The game files are not set up. Choose your disc image (.iso) and set the game up again.");
            await flow.ChooseDisc(disc);
            if (Refused(GameInput, flow.Disc) is { } refused) return refused;
        }
        if (flow.TitleUpdate.Needed)
        {
            if (titleUpdate is null) return Fail("Title Update 1 is not set up. Choose its file and set the game up again.");
            await flow.ChooseTitleUpdate(titleUpdate);
            if (Refused(TitleUpdateInput, flow.TitleUpdate) is { } refused) return refused;
        }
        return await BuildAsync(flow.PrepareAsync, cancel) ?? Done("Ready to play");
    }

    /// <summary>
    /// Before a start without the window: rebuilds shaders or pipelines an update or a new driver made stale, and adds the
    /// shaders the last session met (the window does that when a session ends; here the other launcher waits for this process
    /// to end, so they are added before the next start).
    /// </summary>
    /// <returns>Null when the game can start, else the exit code.</returns>
    public async Task<int?> PrepareForPlayAsync(CancellationToken cancel = default)
    {
        if (flow.Phase == SetupPhase.Refused) return Fail(flow.Message);
        if (flow.Prepared is null)
        {
            output.WriteLine("The game is not set up. Run the setup again.");
            return NotSetUpExitCode;
        }
        if (flow.WantsRebuild) return await BuildAsync(flow.PrepareAsync, cancel);
        // The pack without the new shaders still works, so a top-up that failed never keeps the player from the game.
        return await BuildAsync(flow.AddTopUpsAsync, cancel) is { } code && code != ShadersFailedExitCode ? code : null;
    }

    /// <summary>The exit code for a finished session: the game's own, or one <c>recomplauncher.json</c> can explain.</summary>
    public static int ExitCodeFor(GameExitReport report) => report.Kind switch
    {
        GameExitKind.Closed => 0,
        GameExitKind.GpuFailure => GpuFailureExitCode,
        GameExitKind.NativeUnavailable => NativeUnavailableExitCode,
        // Never 0, which a crash code's last 8 bits could be.
        _ => report.ExitCode is var code && (code & 0xFF) == 0 ? 1 : code,
    };

    private async Task<int?> BuildAsync(Func<CancellationToken, Task> step, CancellationToken cancel)
    {
        void Follow()
        {
            if (flow.Phase != SetupPhase.Preparing) return;
            Report(Math.Clamp(flow.ProgressFraction, FirstBuilt, LastBuilt), flow.StepText, flow.TimeLeft);
        }
        flow.Changed += Follow;
        try
        {
            await step(cancel);
        }
        finally
        {
            flow.Changed -= Follow;
        }
        if (flow.Phase != SetupPhase.Ready)
            return Refused(GameInput, flow.Disc) ?? Refused(TitleUpdateInput, flow.TitleUpdate) ?? Fail(flow.Message);
        // The pipelines build during play when their step fails, but without a shader pack the game can't start.
        if (flow.PipelineFailure is { } pipelines) output.WriteLine(pipelines);
        if (flow.ShaderFailure is not { } shaders) return null;
        output.WriteLine(shaders);
        return ShadersFailedExitCode;
    }

    /// <summary>A file that can't be used sends the player back to its row, with the reason the window would show.</summary>
    private int? Refused(string input, SetupRow row)
    {
        if (row.State != RowState.Rejected) return null;
        output.WriteLine($"wrong-input {input} {row.Reason?.ReplaceLineEndings(" ")}");
        return SetupFailedExitCode;
    }

    private int Fail(string? reason)
    {
        output.WriteLine(reason ?? "Setup did not finish. Set the game up again.");
        return SetupFailedExitCode;
    }

    private int Done(string text)
    {
        Report(1, text);
        return 0;
    }

    // Setup reports many times a second from worker threads: one line per percent and step, and the number never goes back.
    // RecompLauncher works out the time left itself and adds it to the line, so only our own window gets ours.
    private void Report(double fraction, string text, TimeSpan? timeLeft = null)
    {
        lock (_gate)
        {
            var percent = Math.Max((int)Math.Round(fraction * 100), _last.Percent);
            if ((percent, text) == _last) return;
            _last = (percent, text);
            output.WriteLine(string.Create(CultureInfo.InvariantCulture, $"progress {percent / 100.0:0.##} {text}"));
            output.Flush();
        }
        onProgress?.Invoke(fraction, timeLeft is { } left ? $"{text}, {SetupProgress.TimeLeftText(left)}" : text);
    }
}
