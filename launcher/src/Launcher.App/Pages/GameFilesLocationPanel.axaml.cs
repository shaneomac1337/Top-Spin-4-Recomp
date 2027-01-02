using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using TopSpin4.Launcher.Core;

namespace TopSpin4.Launcher.Pages;

/// <summary>
/// The "Game files go to … [Change…]" line: draws <see cref="GameFilesLocationModel"/> and turns
/// Change… into a folder picker and then <see cref="GameFilesLocationModel.ChangeAsync"/>.
/// </summary>
public partial class GameFilesLocationPanel : UserControl
{
    private readonly GameFilesLocationModel _model;
    private bool _wasMoving;

    // The designer and the XAML loader need a parameterless constructor.
    public GameFilesLocationPanel() : this(new GameFilesLocationModel(new Preparation(Path.GetTempPath()), new GameFilesLocation(Path.GetTempPath()))) { }

    public GameFilesLocationPanel(GameFilesLocationModel model)
    {
        InitializeComponent();
        _model = model;
        ChangeButton.Click += async (_, _) => await Change();
        StopMoveButton.Click += (_, _) => _model.Stop();
    }

    public Control EntryControl => _model.Moving ? StopMoveButton : ChangeButton;

    private async Task Change()
    {
        if (!_model.CanChange || TopLevel.GetTopLevel(this)?.StorageProvider is not { } storage) return;
        var folders = await storage.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = "Choose where the game files go",
            AllowMultiple = false,
        });
        if (folders.Count == 0 || folders[0].TryGetLocalPath() is not { } folder) return;
        // The game files go into a folder of their own, so the pick is never filled with them.
        var place = Directory.Exists(folder) && Directory.EnumerateFileSystemEntries(folder).Any()
            ? Path.Combine(folder, "TopSpin4Recomp") : folder;
        await _model.ChangeAsync(place, CancellationToken.None);
    }

    /// <summary>Draws the model. The free space is only asked while nothing is being written.</summary>
    public void Refresh()
    {
        var idle = _model.CanChange;
        var prepared = _model.FilesPrepared;
        PathText.Text = (prepared ? "Game files are in " : "Game files go to ") + _model.Folder;
        SpaceText.IsVisible = idle;
        WarningText.IsVisible = idle && _model.Warning is not null;
        if (idle)
        {
            SpaceText.Text = _model.SpaceLine;
            WarningText.Text = _model.Warning;
        }
        ChangeButton.IsEnabled = idle;
        MessageText.IsVisible = _model.Message is not null;
        MessageText.Text = _model.Message;
        MoveProgressPanel.IsVisible = _model.Moving;
        if (_model.Progress is { } progress)
        {
            MoveProgressBar.Value = progress.Fraction;
            MoveProgressText.Text = GameFilesLocationModel.Describe(progress);
        }
        else if (_model.Moving)
        {
            MoveProgressBar.Value = 0;
            MoveProgressText.Text = "Starting";
        }
        if (_model.Moving == _wasMoving) return;
        _wasMoving = _model.Moving;
        // Change… and Stop take turns, and the focus goes with them. After the page, which looks for a place of its own first.
        Dispatcher.UIThread.Post(() =>
        {
            var focused = TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement() as InputElement;
            if (IsEffectivelyVisible && focused is not { IsEffectivelyEnabled: true, IsEffectivelyVisible: true })
                EntryControl.Focus(NavigationMethod.Tab);
        }, DispatcherPriority.ContextIdle);
    }
}
