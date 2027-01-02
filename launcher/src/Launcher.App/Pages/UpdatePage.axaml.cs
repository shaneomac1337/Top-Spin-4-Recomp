using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using TopSpin4.Launcher.Core;

namespace TopSpin4.Launcher.Pages;

/// <summary>The update page: draws <see cref="UpdateModel"/> and reports its buttons.</summary>
public partial class UpdatePage : UserControl
{
    private readonly UpdateModel? _model;
    private readonly string _current;
    private AvailableUpdate? _shownNotes;
    private bool _working;

    // The designer and the XAML loader need a parameterless constructor.
    public UpdatePage() : this(null, "") { }

    /// <param name="current">This Launcher's version, "1.0.6".</param>
    public UpdatePage(UpdateModel? model, string current)
    {
        InitializeComponent();
        _model = model;
        _current = current;
        BackButton.Click += (_, _) => BackPressed?.Invoke();
        LaterButton.Click += (_, _) => BackPressed?.Invoke();
        InstallButton.Click += (_, _) => InstallPressed?.Invoke();
        StopButton.Click += (_, _) => _model?.Stop();
        // The notes between them are longer than directional focus looks.
        foreach (var button in new[] { InstallButton, LaterButton, StopButton }) XYFocus.SetDown(button, ReleaseButton);
        ReleaseButton.Click += (_, _) => ReleasePagePressed?.Invoke();
    }

    public event Action? BackPressed;
    public event Action? InstallPressed;
    public event Action? ReleasePagePressed;

    public Control EntryControl => InstallButton.IsEffectivelyVisible ? InstallButton : StopButton.IsEffectivelyVisible ? StopButton : BackButton;

    public void FocusFirst() => EntryControl.Focus(NavigationMethod.Tab);

    public void Refresh()
    {
        if (_model?.Update is not { } update) return;
        var state = _model.State;
        TitleText.Text = $"Update to {update.Name}";
        IntroText.Text = $"You have {_current}. The download is {UpdateModel.Megabytes(update.Size)} MB, then the Launcher restarts by itself. " +
            "Your game files, saves and settings stay as they are.";
        ProblemText.Text = _model.Problem ?? _model.Waiting;
        ProblemText.IsVisible = ProblemText.Text is not null;
        // Waiting is not a failure.
        ProblemText.Classes.Set("error", _model.Problem is not null);
        ProblemText.Classes.Set("body", _model.Problem is null);

        var working = state is UpdateState.Downloading or UpdateState.Installing;
        Buttons.IsVisible = !working;
        ProgressPanel.IsVisible = working;
        StopButton.IsVisible = state == UpdateState.Downloading;
        InstallButton.Content = state == UpdateState.ReadyToInstall ? "RESTART AND UPDATE" : _model.Problem is null ? "UPDATE NOW" : "TRY AGAIN";
        Bar.IsIndeterminate = state == UpdateState.Installing || _model.Progress is null or { Step: not UpdateStep.Downloading };
        Bar.Value = _model.Progress?.Fraction ?? 0;
        ProgressText.Text = state == UpdateState.Installing ? "Installing. The Launcher restarts in a moment." : _model.ProgressText;
        XYFocus.SetUp(ReleaseButton, working ? StopButton : InstallButton);
        // The focused button goes away as the progress takes its place, and the other way round.
        if (working != _working)
        {
            _working = working;
            if (IsEffectivelyVisible) Dispatcher.UIThread.Post(FocusFirst, DispatcherPriority.Background);
        }

        if (ReferenceEquals(update, _shownNotes)) return;
        _shownNotes = update;
        NotesHost.Children.Clear();
        foreach (var section in update.Notes)
        {
            NotesHost.Children.Add(new TextBlock
            {
                Text = section.Heading, Classes = { "rowtitle" }, Margin = new(0, NotesHost.Children.Count == 0 ? 0 : 12, 0, 0),
            });
            foreach (var item in section.Items)
                NotesHost.Children.Add(new Grid
                {
                    ColumnDefinitions = new("22,*"),
                    Children =
                    {
                        new TextBlock { Text = "•", Classes = { "body" } },
                        new TextBlock { Text = item, Classes = { "body" }, [Grid.ColumnProperty] = 1, TextWrapping = TextWrapping.Wrap },
                    },
                });
        }
    }
}
