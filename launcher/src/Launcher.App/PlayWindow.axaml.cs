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
        KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape) Close();
        };
        // The pad: A on Stop, or B. A button still held from pressing Play in the other launcher doesn't count.
        _padTimer.Tick += (_, _) =>
        {
            var state = IsActive && XInputPad.TryRead(out var read) ? read : default;
            if (_pad.Update(state, Environment.TickCount64) == PadAction.Back) Close();
        };
        Opened += (_, _) => _padTimer.Start();
        Closed += (_, _) => _padTimer.Stop();
    }

    public void Show(double fraction, string text)
    {
        if (!StopButton.IsEnabled) return;
        Bar.Value = fraction;
        StepText.Text = text;
        PercentText.Text = $"{(int)(fraction * 100)}%";
    }

    public void ShowStopping()
    {
        StopButton.IsEnabled = false;
        StepText.Text = "Stopping";
    }
}
