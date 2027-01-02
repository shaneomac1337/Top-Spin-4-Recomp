using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Threading;
using TopSpin4.Launcher.Core;

namespace TopSpin4.Launcher;

/// <summary>
/// <c>--play</c>: the game opens straight away, and a small window shows only when something has to be prepared first (after
/// an update, a new graphics driver, or with shaders the last session met). It goes by itself when the game starts.
/// </summary>
internal static class PlayProgress
{
    private static readonly Lock Gate = new();
    private static readonly CancellationTokenSource Cancel = new();
    private static readonly TaskCompletionSource<bool> NeedsWindow = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private static GameInstall? _install;
    private static (double Fraction, string Text) _now;
    private static bool _done;
    private static Action? _update;

    /// <summary>The app was started for this window, not for the Launcher's own.</summary>
    public static bool Active => _install is not null;

    public static int Run(GameInstall install, LauncherOptions options)
    {
        var play = Task.Run(() => GameSession.PlayAsync(install, options, Console.Out, Report, Finish, Cancel.Token));
        // Also when it ended without starting the game.
        play.ContinueWith(_ => Finish(), TaskScheduler.Default);
        if (NeedsWindow.Task.GetAwaiter().GetResult())
        {
            _install = install;
            // Without the app's own exit, closing the window would end the wait for the game.
            Program.BuildAvaloniaApp().StartWithClassicDesktopLifetime([], ShutdownMode.OnExplicitShutdown);
        }
        return play.GetAwaiter().GetResult();
    }

    private static void Report(double fraction, string text)
    {
        Action? update;
        lock (Gate)
        {
            _now = (fraction, text);
            update = _update;
        }
        NeedsWindow.TrySetResult(true);
        if (update is not null) Dispatcher.UIThread.Post(update);
    }

    private static void Finish()
    {
        Action? update;
        lock (Gate)
        {
            _done = true;
            update = _update;
        }
        NeedsWindow.TrySetResult(false);
        if (update is not null) Dispatcher.UIThread.Post(update);
    }

    internal static void OnAppReady(IClassicDesktopStyleApplicationLifetime desktop)
    {
        var window = new PlayWindow(_install!.ArtFolder, _install.Log);
        // On a TV or a handheld a small window looks broken.
        if (App.Options.BigPicture) window.WindowState = WindowState.FullScreen;
        var closing = false;
        void Update()
        {
            (double fraction, string text) now;
            bool done;
            lock (Gate) (now, done) = (_now, _done);
            if (done)
            {
                closing = true;
                desktop.Shutdown();
                return;
            }
            window.Show(now.fraction, now.text);
        }
        // Closing the window or Stop: no game, then. What is being prepared is picked up at the next start.
        window.Closing += (_, e) =>
        {
            if (closing) return;
            // Windows is shutting down (our own Shutdown has set closing): nothing may hold it up.
            if (e.CloseReason is WindowCloseReason.ApplicationShutdown or WindowCloseReason.OSShutdown)
            {
                Cancel.Cancel();
                return;
            }
            e.Cancel = true;
            window.ShowStopping();
            Cancel.Cancel();
        };
        lock (Gate) _update = Update;
        window.Show();
        // Not right away: the game may have started by now, and a shutdown before the app's loop runs is lost.
        Dispatcher.UIThread.Post(Update);
    }
}
