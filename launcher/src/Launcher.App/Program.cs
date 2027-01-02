using Avalonia;
using TopSpin4.Launcher.Core;

namespace TopSpin4.Launcher;

internal static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        LauncherOptions options;
        try
        {
            options = LauncherOptions.Parse(args, Environment.GetEnvironmentVariable);
        }
        catch (ArgumentException error)
        {
            HostConsole.Attach();
            Console.Error.WriteLine(error.Message);
            return 64;
        }
        App.Options = options;
        // RecompLauncher replaces the files of its installs itself.
        if (!options.Managed)
        {
            var installer = new UpdateInstaller(AppContext.BaseDirectory, Updates.Http, new DriveDiskSpace());
            if (installer.WasCutOff) Updates.LoadWhatRestartNeeds();
            App.UpdateUndone = installer.Recover(options.Updated is not null);
            // This process is the new version, and its exe is the old one again: nothing more can be loaded here.
            if (installer.LauncherWentBack) return Updates.HandOver(args, wait: options.Setup || options.Play);
        }
        if (options.Setup || options.Play)
        {
            HostConsole.Attach();
            var install = new GameInstall(AppContext.BaseDirectory, options.CacheRoot, options.UserDataRoot, options.GameExe);
            if (options.Play && !options.Setup) return PlayProgress.Run(install, options);
            var code = new EasySetup(install.Flow, Console.Out).SetupAsync(options.Iso, options.TitleUpdate).GetAwaiter().GetResult();
            if (code == 0) install.LeaveMarkers();
            return code;
        }
        return BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    // Also used by the Avalonia previewer.
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>().UsePlatformDetect().LogToTrace();
}
