// Renders the Launcher's pages to PNG with Avalonia's headless platform: no window opens and the
// game is never played (Settings reads the game's settings export, a short run of the exe that
// shows nothing). Copied from WWE All Stars' Launcher.Screenshots (ADR-0004).
//
//   dotnet run --project tools/Launcher.Screenshots -- <output folder> <game exe> <cache folder> <user data folder> [<empty folder>]
//
// The home, Settings (Graphics and Profile tabs) and Achievements pages are drawn from a real,
// set-up install (the developer's own: its disc art, settings and unlocks), so the output holds
// game art: keep it in an ignored folder and copy picked shots to docs/images (ADR-0012). The
// setup page is drawn from an empty folder (a temporary one unless given; the footer shows its
// path), and again with an older install on offer. The update page and Home's update line are drawn from a
// made-up release this tool serves itself; no page asks the internet. Each page at 1280x720, as it opens,
// at 100 % and 200 % scaling, and at the Steam Deck's 1280x800. TS4_SHOTS=home,update draws only those.
using System.Net;
using System.Text;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using TopSpin4.Launcher;
using TopSpin4.Launcher.Core;
using TopSpin4.Launcher.Pages;

if (args.Length is < 4 or > 5)
{
    Console.Error.WriteLine("usage: Launcher.Screenshots <output folder> <game exe> <cache folder> <user data folder> [<empty folder>]");
    return 2;
}
var output = Path.GetFullPath(args[0]);
var gameExe = Path.GetFullPath(args[1]);
var cache = Path.GetFullPath(args[2]);
var userData = Path.GetFullPath(args[3]);
Directory.CreateDirectory(output);

AppBuilder.Configure<App>()
    .UseSkia()
    .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false })
    .SetupWithoutStarting();

// Managed: no update check, so nothing depends on what GitHub says today.
var installed = new LauncherOptions(CacheRoot: cache, GameExe: gameExe, UserDataRoot: userData) { Managed = true };
Capture(installed, "home", _ => { });
Capture(installed, "settings", window => OpenSettings(window, tab: 0));
Capture(installed, "settings-profile", window => OpenSettings(window, tab: -1));
Capture(installed, "achievements", window => ClickNamed(window, "Achievements"));

using var feed = ServeRelease();
var updating = installed with { Managed = false, UpdateFeed = feed.Prefixes.First() + "latest" };
Capture(updating, "home-update", _ => { });
Capture(updating, "update", window => Press(window, "UpdateButton"));
Capture(updating, "update-progress", window =>
{
    Press(window, "UpdateButton");
    Press(window, "InstallButton");
});
Capture(updating, "settings-updates", window =>
{
    OpenSettings(window, tab: 0);
    window.GetVisualDescendants().OfType<UpdateSettingsPanel>().First().BringIntoView();
});
CaptureWindow(() =>
{
    var play = new PlayWindow(UserDirectories.ArtFolder(userData), Console.Error.WriteLine);
    play.Show();
    play.Show(0.43, "Preparing shaders, 2 min left");
    return play;
}, "play", _ => { }, sizes: [(760, 360), (1280, 800)]);

var scratch = args.Length > 4 ? Path.GetFullPath(args[4]) : Directory.CreateTempSubdirectory("ts4-launcher-screens-").FullName;
if (Directory.Exists(scratch) && Directory.EnumerateFileSystemEntries(scratch).Any())
{
    Console.Error.WriteLine($"not empty: {scratch}");
    return 2;
}
try
{
    Capture(new LauncherOptions(CacheRoot: scratch, GameExe: gameExe,
        UserDataRoot: Path.Combine(scratch, "userdata")) { UpdateFeed = feed.Prefixes.First() + "none" }, "setup", _ => { });
    Capture(new LauncherOptions(CacheRoot: scratch, GameExe: gameExe,
        UserDataRoot: Path.Combine(scratch, "userdata")) { UpdateFeed = feed.Prefixes.First() + "none" }, "setup-takeover", window =>
        window.GetVisualDescendants().OfType<SetupPage>().First()
            .Offer(new OlderInstall(@"D:\Games\TopSpin4Recomp-1.0.6", @"D:\Games\TopSpin4Recomp-1.0.6", "1.0.6")));
}
finally
{
    Directory.Delete(scratch, recursive: true);
}
return 0;

void Capture(LauncherOptions options, string name, Action<Window> prepare) => CaptureWindow(() =>
{
    App.Options = options;
    var window = new MainWindow();
    window.Show();
    return window;
}, name, prepare, [(1280, 720), (1280, 800)]);

void CaptureWindow(Func<Window> open, string name, Action<Window> prepare, (int Width, int Height)[] sizes)
{
    if (Environment.GetEnvironmentVariable("TS4_SHOTS") is { Length: > 0 } only && !only.Split(',').Contains(name)) return;
    var window = open();
    // The art is read on a pool thread when the window opens, and the home page fades in; let both settle.
    Pump(TimeSpan.FromSeconds(2), () => false);
    prepare(window);
    Pump(TimeSpan.FromSeconds(3), () => false);
    foreach (var (width, height) in sizes)
    {
        (window.Width, window.Height) = (width, height);
        Pump(TimeSpan.FromMilliseconds(300), () => false);
        // A render target draws the focus outline at the wrong place; screenshots show none.
        window.FocusManager?.ClearFocus();
        Dispatcher.UIThread.RunJobs();
        var first = (width, height) == sizes[0];
        foreach (var scale in first ? new[] { 1, 2 } : [1])
        {
            var size = new PixelSize(width * scale, height * scale);
            using var bitmap = new RenderTargetBitmap(size, new Vector(96 * scale, 96 * scale));
            bitmap.Render(window);
            var path = Path.Combine(output, first ? $"{name}-{scale * 100}.png" : $"{name}-{width}x{height}.png");
            bitmap.Save(path);
            Console.WriteLine(path);
        }
    }
    window.Close();
    Dispatcher.UIThread.RunJobs();
}

// A made-up release: "latest" answers as GitHub does, and its zip stops part way, so the progress can be drawn.
static HttpListener ServeRelease()
{
    var free = new System.Net.Sockets.TcpListener(IPAddress.Loopback, 0);
    free.Start();
    var address = $"http://127.0.0.1:{((IPEndPoint)free.LocalEndpoint).Port}/";
    free.Stop();
    var listener = new HttpListener();
    listener.Prefixes.Add(address);
    listener.Start();
    _ = Task.Run(async () =>
    {
        while (listener.IsListening)
        {
            HttpListenerContext request;
            try
            {
                request = await listener.GetContextAsync();
            }
            catch (Exception error) when (error is HttpListenerException or ObjectDisposedException)
            {
                return;
            }
            if (request.Request.Url!.AbsolutePath == "/latest")
            {
                request.Response.OutputStream.Write(Encoding.UTF8.GetBytes("""
                    {"tag_name":"v1.1.0","html_url":"https://github.com/","body":"### Added\n\n- Updates with one press. The Launcher tells you when a new version is out and installs it for you, when you ask it to.\n- Bring your game, saves and settings over from an older version. You don't need the disc image again.\n\n### Fixed\n\n- The game no longer closes with an error when a sound ends at the wrong moment.","assets":[{"name":"TopSpin4Recomp-1.1.0.zip","size":85336232,"digest":"sha256:0000000000000000000000000000000000000000000000000000000000000000","browser_download_url":"ADDRESSzip"}]}
                    """.Replace("ADDRESS", address)));
                request.Response.Close();
            }
            else if (request.Request.Url.AbsolutePath == "/zip")
            {
                request.Response.ContentLength64 = 85336232;
                request.Response.OutputStream.Write(new byte[36_700_000]);
            }
            else
            {
                request.Response.StatusCode = 404;
                request.Response.Close();
            }
        }
    });
    return listener;
}

static void Press(Window window, string name)
{
    window.GetVisualDescendants().OfType<Button>().First(button => button.Name == name).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    Pump(TimeSpan.FromMilliseconds(500), () => false);
}

// Runs the UI thread's jobs until done() or the time is up.
static void Pump(TimeSpan time, Func<bool> done)
{
    var until = DateTime.UtcNow + time;
    while (DateTime.UtcNow < until && !done())
    {
        Dispatcher.UIThread.RunJobs();
        Thread.Sleep(20);
    }
    Dispatcher.UIThread.RunJobs();
}

// Settings reads the game's export first; wait for its tabs, then pick one (-1: the last).
static void OpenSettings(Window window, int tab)
{
    ClickNamed(window, "Settings");
    TabControl? Tabs() => window.GetVisualDescendants().OfType<TabControl>().FirstOrDefault(t => t.IsVisible && t.ItemCount > 0);
    Pump(TimeSpan.FromSeconds(60), () => Tabs() is not null);
    if (Tabs() is not { } tabs) throw new InvalidOperationException("the Settings page did not load the game's settings");
    tabs.SelectedIndex = tab < 0 ? tabs.ItemCount - 1 : tab;
    Pump(TimeSpan.FromMilliseconds(300), () => false);
}

static void ClickNamed(Window window, string name)
{
    window.GetVisualDescendants().OfType<Button>().First(b => AutomationProperties.GetName(b) == name)
        .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    Dispatcher.UIThread.RunJobs();
}
