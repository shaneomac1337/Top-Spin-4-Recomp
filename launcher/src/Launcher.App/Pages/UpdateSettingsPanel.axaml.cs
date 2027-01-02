using Avalonia.Controls;
using TopSpin4.Launcher.Core;

namespace TopSpin4.Launcher.Pages;

/// <summary>The Updates card on the Settings page: the check at start, and a check now.</summary>
public partial class UpdateSettingsPanel : UserControl
{
    private readonly UpdateModel? _model;
    private readonly string _current;

    // The designer and the XAML loader need a parameterless constructor.
    public UpdateSettingsPanel() : this(null, "") { }

    public UpdateSettingsPanel(UpdateModel? model, string current)
    {
        InitializeComponent();
        _model = model;
        _current = current;
        OnRadio.Click += async (_, _) => await Choose(true);
        OffRadio.Click += async (_, _) => await Choose(false);
        CheckButton.Click += async (_, _) =>
        {
            if (_model is null) return;
            if (_model.Update is not null) UpdatePressed?.Invoke();
            else await _model.CheckAsync(asked: true);
        };
    }

    /// <summary>An update is there and the player wants to see it.</summary>
    public event Action? UpdatePressed;

    public Control EntryControl => OnRadio.IsChecked == true ? OnRadio : OffRadio;

    public Control LastControl => CheckButton;

    private async Task Choose(bool on)
    {
        if (_model is not null) await _model.SetChecksAtStartAsync(on);
    }

    public void Refresh()
    {
        if (_model is null) return;
        OnRadio.IsChecked = _model.ChecksAtStart;
        OffRadio.IsChecked = !_model.ChecksAtStart;
        // Stays enabled while it checks, so a pad player's focus stays on it.
        CheckButton.Content = _model.Update is { } update ? $"See version {update.Name}" : "Check now";
        ResultText.Classes.Set("error", _model.Problem is not null);
        ResultText.Text = _model.Problem ?? _model.State switch
        {
            UpdateState.Checking => "Checking…",
            UpdateState.UpToDate => $"You have the newest version, {_current}.",
            UpdateState.Unknown => $"You have version {_current}.",
            UpdateState.Downloading => _model.ProgressText,
            _ => $"You have {_current}.",
        };
    }
}
