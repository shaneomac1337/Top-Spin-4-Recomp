using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using TopSpin4.Launcher.Core;
using TopSpin4.Launcher.Platform;

namespace TopSpin4.Launcher;

/// <summary>The window of <see cref="PlayProgress"/>: one progress bar, over the player's own picture.</summary>
public partial class PlayWindow : Window
{
    private readonly PadNavigator _pad = new();
    private bool _padReleased;
    private readonly DispatcherTimer _padTimer = new() { Interval = TimeSpan.FromMilliseconds(16) };

    // The designer and the XAML loader need a parameterless constructor.
    public PlayWindow() : this(Path.GetTempPath(), _ => { }) { }

    public PlayWindow(string artFolder, Action<string> log)
    {
        InitializeComponent();
        Avalonia.Media.Imaging.Bitmap? picture = null;
        var theme = LauncherTheme.From(DiscArtFolder.Open(artFolder), (slot, path) => slot switch
        {
            DiscArtSlot.Background => (picture = LauncherLook.Load(path, log)) is not null,
            DiscArtSlot.TitleIcon => (Icon = LauncherLook.Icon(path, log)) is not null,
            _ => true,
        });
        LauncherLook.Apply(theme.Palette);
        if (picture is not null)
        {
            BackgroundImage.Source = picture;
            BackgroundImage.IsVisible = true;
            var dark = Color.Parse(theme.Palette.Scrim);
            SideScrim.Background = new LinearGradientBrush
            {
                StartPoint = new(0, 0, RelativeUnit.Relative),
                EndPoint = new(1, 0, RelativeUnit.Relative),
                GradientStops = { new(dark, 0), new(dark, 0.6), new(Color.FromArgb(0, dark.R, dark.G, dark.B), 1) },
            };
        }
        StopButton.Click += (_, _) => Close();
        // Enter still held from pressing Play in the other launcher repeats here: only a fresh press counts.
        var lastPress = Environment.TickCount64;
        var released = false;
        // Space presses a button when it is let go, so letting go of one that was not pressed here must not count either.
        var space = false;
        AddHandler(KeyUpEvent, (_, e) =>
        {
            released = true;
            if (e.Key != Key.Space) return;
            e.Handled = !space;
            space = false;
        }, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        AddHandler(KeyDownEvent, (_, e) =>
        {
            if (e.Key is not (Key.Enter or Key.Space)) return;
            e.Handled = !released && Environment.TickCount64 - lastPress < 700;
            lastPress = Environment.TickCount64;
            released = false;
            if (e.Key == Key.Space) space |= !e.Handled;
        }, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        Opened += (_, _) => lastPress = Environment.TickCount64;
        Deactivated += (_, _) => space = false;
        KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape) Close();
        };
        // The pad: A on Stop, or B. A button still held from pressing Play in the other launcher doesn't count.
        var ticks = 0;
        _padTimer.Tick += (_, _) =>
        {
            // Proton can wipe the window white just after it opens, and it stays so until something visible is drawn again.
            if (++ticks % 15 == 0) TitleText.InvalidateVisual();
            var state = IsActive && XInputPad.TryRead(out var read) ? read : default;
            _padReleased |= IsActive && state.Buttons == 0;
            if (_pad.Update(state, Environment.TickCount64) is PadAction.Back or PadAction.Accept && _padReleased) Close();
        };
        Opened += (_, _) =>
        {
            _padTimer.Start();
            // The one button: Enter and A press it.
            StopButton.Focus(NavigationMethod.Tab);
        };
        Closed += (_, _) => _padTimer.Stop();
    }

    public void Show(double fraction, string text)
    {
        if (!StopButton.IsEnabled) return;
        // Until something is built there is nothing to measure.
        Bar.IsIndeterminate = !EasySetup.IsBuilding(fraction);
        Bar.Value = fraction;
        StepText.Text = text;
        PercentText.Text = Bar.IsIndeterminate ? "" : $"{(int)(fraction * 100)}%";
    }

    public void ShowStopping()
    {
        StopButton.IsEnabled = false;
        StepText.Text = "Stopping";
    }
}
