using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using TopSpin4.Launcher.Core;

namespace TopSpin4.Launcher.Pages;

/// <summary>The setup page: draws <see cref="SetupFlow"/> and turns clicks into its actions.</summary>
public partial class SetupPage : UserControl
{
    private readonly SetupFlow _flow;
    private CancellationTokenSource? _stop;
    private readonly Func<string, OlderInstall?>? _readOlder;
    private OlderInstall? _older;
    private SetupPhase? _shownPhase;
    private RowState _shownDisc = RowState.Empty;
    private RowState _shownTitleUpdate = RowState.Empty;

    // The designer and the XAML loader need a parameterless constructor.
    public SetupPage() : this(new SetupFlow(new Preparation(Path.GetTempPath()))) { }

    /// <param name="readOlder">Finds the older install in a folder the player picked; null offers no takeover.</param>
    public SetupPage(SetupFlow flow, Func<string, OlderInstall?>? readOlder = null)
    {
        InitializeComponent();
        _flow = flow;
        _readOlder = readOlder;
        TakeOverButton.Click += (_, _) =>
        {
            if (_older is { } older) TakeOverPressed?.Invoke(older);
        };
        OtherFolderButton.Click += async (_, _) => await PickOlder();
        PickOlderButton.Click += async (_, _) => await PickOlder();
        ChooseDiscButton.Click += async (_, _) =>
        {
            if (await Pick("Choose your Top Spin 4 disc image", [new FilePickerFileType("Disc image") { Patterns = ["*.iso"] }]) is { } path)
                await _flow.ChooseDisc(path);
        };
        ChooseTitleUpdateButton.Click += async (_, _) =>
        {
            if (await Pick("Choose Title Update 1", []) is { } path)
                await _flow.ChooseTitleUpdate(path);
        };
        HelpButton.Click += (_, _) => HelpPressed?.Invoke();
        PrepareButton.Click += async (_, _) => await PrepareAsync();
        StartOverButton.Click += (_, _) => _flow.StartOver();
        CancelButton.Click += (_, _) => Stop();
    }

    /// <summary>The player wants this older install's game, saves and settings.</summary>
    public event Action<OlderInstall>? TakeOverPressed;

    /// <summary>Offers to take over <paramref name="older"/>, found beside this install.</summary>
    public void Offer(OlderInstall older)
    {
        _older = older;
        PickResult.IsVisible = false;
        Refresh();
        FocusFirst();
    }

    private async Task PickOlder()
    {
        if (_readOlder is null || TopLevel.GetTopLevel(this)?.StorageProvider is not { } storage) return;
        var folders = await storage.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = "Choose the folder of your Top Spin 4 Recomp",
            AllowMultiple = false,
        });
        if (folders.Count == 0 || folders[0].TryGetLocalPath() is not { } folder) return;
        if (await Task.Run(() => _readOlder(folder)) is { } older)
        {
            Offer(older);
            return;
        }
        PickResult.Text = $"There is no set-up Top Spin 4 Recomp in {folder}. Choose the folder that holds topspin4.exe and gamedata.";
        PickResult.IsVisible = true;
    }

    /// <summary>"How do I get these files?": the window opens HELP.md.</summary>
    public event Action? HelpPressed;

    /// <summary>Stops a running setup; it resumes from the files already written.</summary>
    public void Stop() => _stop?.Cancel();

    private async Task<string?> Pick(string title, IReadOnlyList<FilePickerFileType> types)
    {
        if (TopLevel.GetTopLevel(this)?.StorageProvider is not { } storage) return null;
        var files = await storage.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = title,
            AllowMultiple = false,
            FileTypeFilter = [.. types, FilePickerFileTypes.All],
        });
        return files.Count > 0 ? files[0].TryGetLocalPath() : null;
    }

    /// <summary>Runs setup from the flow's state (the button does; the window does too for a shader pack that went stale).</summary>
    public Task PrepareAsync() => RunAsync(_flow.PrepareAsync);

    /// <summary>Takes the older install over, with the same Stop button; returns what to tell the player.</summary>
    public async Task<string?> TakeOverAsync(OlderInstall older, string userDataRoot, GameFilesLocation location)
    {
        string? told = null;
        await RunAsync(async cancel => told = await _flow.TakeOverAsync(older, userDataRoot, location, cancel));
        return told;
    }

    /// <summary>After a play session: adds the shaders the game met to the pack, with the same Stop button.</summary>
    public Task AddTopUpsAsync() => RunAsync(_flow.AddTopUpsAsync);

    private async Task RunAsync(Func<CancellationToken, Task> step)
    {
        // A second press before the page has changed must not take the Stop button from the first.
        if (_stop is not null) return;
        _stop = new CancellationTokenSource();
        try
        {
            await step(_stop.Token);
        }
        finally
        {
            _stop.Dispose();
            _stop = null;
        }
    }

    // ✓ and ✗ carry the result as well as colour.
    private static void DrawRow(SetupRow row, string emptyPath, TextBlock path, Button choose, TextBlock result,
        Expander details, TextBlock detailsText, bool busy)
    {
        path.Text = row.Path ?? (row.Needed ? emptyPath : "The game files already hold this.");
        choose.IsVisible = row.Needed;
        choose.IsEnabled = !busy;
        result.IsVisible = row.State != RowState.Empty;
        result.Classes.Set("error", row.State == RowState.Rejected);
        result.Classes.Set("body", row.State != RowState.Rejected);
        result.Text = row.State switch
        {
            RowState.Checking => "Checking…",
            RowState.Accepted => "✓ " + row.Summary,
            RowState.Rejected => "✗ " + row.Reason,
            _ => null,
        };
        details.IsVisible = row.State == RowState.Rejected && !string.IsNullOrWhiteSpace(row.Details);
        detailsText.Text = row.Details;
    }

    /// <summary>Draws the flow. Focus moves only when the phase or a row's result changes, so a pad press is never undone.</summary>
    public void Refresh()
    {
        var phase = _flow.Phase;
        var preparing = _flow.Busy;
        DrawRow(_flow.Disc, "No file chosen", DiscPathText, ChooseDiscButton, DiscResult, DiscDetails, DiscDetailsText, preparing);
        DrawRow(_flow.TitleUpdate, "No file chosen", TitleUpdatePathText, ChooseTitleUpdateButton, TitleUpdateResult,
            TitleUpdateDetails, TitleUpdateDetailsText, preparing);

        // Once a file is picked, or part of a setup is there, the player is on the other way.
        var canTake = _readOlder is not null && phase is SetupPhase.NeedsInputs or SetupPhase.Failed && (_flow.Disc.Needed || _flow.TitleUpdate.Needed);
        var offer = canTake && _older is not null;
        TakeOverPanel.IsVisible = offer;
        PickOlderPanel.IsVisible = canTake && !offer;
        // It sits at the far right, where directional focus from the rows does not look.
        if (canTake) XYFocus.SetUp(ChooseDiscButton, offer ? TakeOverButton : PickOlderButton);
        XYFocus.SetDown(PickOlderButton, ChooseDiscButton);
        if (!canTake) PickResult.IsVisible = false;
        if (_older is { } older)
        {
            TakeOverTitle.Text = older.Version is { } version ? $"You already have Top Spin 4 Recomp {version}" : "You already have Top Spin 4 Recomp";
            TakeOverText.Text = older.GameFilesStay
                ? $"Use its game, saves and settings here. The game files stay in {older.GameFilesRoot}."
                : "Your game, saves and settings come with you, and you don't need the disc image again. Play from this folder from now on.";
            TakeOverPath.Text = older.Folder;
        }
        // While something runs, only its progress matters.
        RowsPanel.IsVisible = !preparing;
        PrepareButton.IsVisible = !preparing && (!offer || _flow.CanPrepare || _flow.CanStartOver);
        PrepareButton.IsEnabled = _flow.CanPrepare;
        PrepareButton.Content = _flow.PrimaryLabel.ToUpperInvariant();
        StartOverButton.IsVisible = _flow.CanStartOver;
        HelpButton.IsEnabled = true;
        ProgressPanel.IsVisible = preparing;
        SetupMessage.IsVisible = _flow.Message is not null;
        SetupMessage.Text = _flow.Message;
        MessageDetails.IsVisible = _flow.MessageDetails is not null;
        MessageDetailsText.Text = _flow.MessageDetails;
        if (preparing)
        {
            SetupProgressBar.IsIndeterminate = _flow.ProgressIsIndeterminate;
            SetupProgressBar.Value = _flow.ProgressFraction;
            SetupProgressText.Text = _flow.ProgressText;
        }

        // A file that has just been rejected: the player's next move is to choose another one, so focus goes there.
        var rejected = (_flow.Disc.State == RowState.Rejected && _shownDisc != RowState.Rejected ? ChooseDiscButton : null)
            ?? (_flow.TitleUpdate.State == RowState.Rejected && _shownTitleUpdate != RowState.Rejected ? ChooseTitleUpdateButton : null);
        _shownDisc = _flow.Disc.State;
        _shownTitleUpdate = _flow.TitleUpdate.State;
        if (rejected is not null)
            Dispatcher.UIThread.Post(() => rejected.Focus(NavigationMethod.Tab), DispatcherPriority.Background);

        if (phase == _shownPhase) return;
        _shownPhase = phase;
        FocusFirst();
    }

    /// <summary>Focuses the control the player most likely wants next, after the layout has settled.</summary>
    public void FocusFirst() => Dispatcher.UIThread.Post(() =>
    {
        Control first = _flow.Phase switch
        {
            SetupPhase.Preparing => CancelButton,
            _ when TakeOverPanel.IsVisible && !_flow.CanPrepare => TakeOverButton,
            _ when _flow.CanPrepare => PrepareButton,
            _ when _flow.Disc.State != RowState.Accepted => ChooseDiscButton,
            _ => ChooseTitleUpdateButton,
        };
        first.Focus(NavigationMethod.Tab);
    }, DispatcherPriority.Background);

    /// <summary>"Set up the game" answers Enter only while this page is the one on show.</summary>
    public void SetDefault(bool isDefault) => PrepareButton.IsDefault = isDefault;

    /// <summary>The control the pad's first press lands on when nothing has focus.</summary>
    public Control EntryControl => TakeOverPanel.IsVisible ? TakeOverButton : PrepareButton.IsEnabled ? PrepareButton : ChooseDiscButton;
}
