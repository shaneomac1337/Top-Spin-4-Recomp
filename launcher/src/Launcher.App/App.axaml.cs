using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using TopSpin4.Launcher.Core;

namespace TopSpin4.Launcher;

public partial class App : Application
{
    /// <summary>The parsed command line; set by Program before Avalonia starts.</summary>
    internal static LauncherOptions Options { get; set; } = new();

    /// <summary>An update was cut off last time, and the old version was put back before the window opened.</summary>
    internal static bool UpdateUndone { get; set; }

    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            if (PlayProgress.Active) PlayProgress.OnAppReady(desktop);
            else desktop.MainWindow = new MainWindow();
        }
        base.OnFrameworkInitializationCompleted();
    }
}
