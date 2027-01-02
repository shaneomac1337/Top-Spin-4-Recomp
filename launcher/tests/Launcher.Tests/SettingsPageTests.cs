using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using TopSpin4.Launcher.Core;
using TopSpin4.Launcher.Pages;

namespace TopSpin4.Launcher.Tests;

/// <summary>The drawn Settings page with a real mouse and keyboard, on Avalonia's headless platform (no window opens).</summary>
public sealed class SettingsPageTests : IDisposable
{
    private static readonly HeadlessUnitTestSession Session = HeadlessUnitTestSession.StartNew(typeof(Platform));

    // Real text layout: the Launcher's own font does not load with the platform's drawing stub.
    private static class Platform
    {
        public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>().UseSkia()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
    }

    private static readonly string Export = ExportFixture.Json([
        .. ExportFixture.GameSettings,
        ExportFixture.Setting("ts4_gamertag", "text", "User", [], "next_start", "both", "Profile", "Gamertag", 10, "Gamertag help"),
        ExportFixture.Setting("ts4_language", "choice", "english", ["english", "german", "spanish"], "next_start", "both", "Profile",
            "Language", 20, "Language help", ["English", "Deutsch", "Español"])]);

    private readonly string _folder = Directory.CreateTempSubdirectory("ts4-page-").FullName;

    private string SettingsFile => Path.Combine(_folder, "topspin4.settings.toml");

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public Task A_language_clicked_while_a_new_gamertag_is_in_its_box_is_saved_with_it() => OnProfile((window, page) =>
    {
        Type(window, page, "Ace");
        Click(window, Radio(page, "Deutsch"));

        Assert.Equal(("Ace", "german"), Saved());
        Assert.StartsWith("Gamertag saved", Text(page, "StatusText").Text);
        Assert.True(Radio(page, "Deutsch").IsChecked);
    });

    [Fact]
    public Task A_language_clicked_after_a_gamertag_the_game_refuses_is_saved_and_the_reason_stays() => OnProfile((window, page) =>
    {
        Type(window, page, "9Lives");
        Click(window, Radio(page, "Español"));

        Assert.Equal((null, "spanish"), Saved());
        Assert.Equal("9Lives", Box(page).Text);
        Assert.True(Text(page, "ErrorText").IsVisible);
    });

    [Fact]
    public Task Tab_from_a_new_gamertag_saves_it_and_leads_to_the_language() => OnProfile((window, page) =>
    {
        Type(window, page, "Ace");
        window.KeyPressQwerty(PhysicalKey.Tab, RawInputModifiers.None);
        Settle();

        Assert.Equal("Ace", Saved().Gamertag);
        Assert.True(Text(page, "StatusText").IsVisible);
        Assert.IsType<RadioButton>(window.FocusManager!.GetFocusedElement());
    });

    [Fact]
    public Task Enter_saves_the_gamertag_and_stays_in_the_box_and_it_can_be_changed_back() => OnProfile((window, page) =>
    {
        Type(window, page, "Ace");
        window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
        Settle();
        Assert.Equal("Ace", Saved().Gamertag);
        Assert.Same(Box(page), window.FocusManager!.GetFocusedElement());

        Type(window, page, "User");
        window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
        Settle();
        Assert.Equal("User", Saved().Gamertag);
    });

    [Fact]
    public Task A_gamertag_that_could_not_be_written_is_saved_on_the_next_try() => OnProfile((window, page) =>
    {
        Directory.CreateDirectory(SettingsFile);   // in the file's place, so the write fails
        Type(window, page, "Ace");
        window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
        Settle();
        Assert.True(Text(page, "ErrorText").IsVisible);

        Directory.Delete(SettingsFile);
        window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
        Settle();
        Assert.Equal("Ace", Saved().Gamertag);
        Assert.False(Text(page, "ErrorText").IsVisible);
    });

    [Fact]
    public Task A_message_shows_once_a_scroll_has_taken_the_pointer() => OnProfile((window, page) =>
    {
        var at = Radio(page, "Deutsch").TranslatePoint(new Point(5, 5), window)!.Value;
        IPointer? pointer = null;
        window.AddHandler(InputElement.PointerPressedEvent, (_, e) => pointer = e.Pointer, RoutingStrategies.Tunnel, handledEventsToo: true);
        window.MouseDown(at, MouseButton.Left);
        pointer!.Capture(null);   // as the scroll gesture does; the release never comes
        Type(window, page, "9Lives");
        window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
        Settle();

        Assert.True(Text(page, "ErrorText").IsVisible);
    });

    [Theory]
    [InlineData("Ace")]
    [InlineData("9Lives")]
    public Task Reset_to_defaults_right_after_typing_a_gamertag_leaves_no_message_about_it(string typed) => OnProfile((window, page) =>
    {
        Type(window, page, typed);
        Click(window, page.FindControl<Button>("ResetButton")!);

        Assert.Equal("User", Box(page).Text);
        Assert.False(Text(page, "StatusText").IsVisible);
        Assert.False(Text(page, "ErrorText").IsVisible);
    });

    private Task OnProfile(Action<Window, SettingsPage> test) => Session.Dispatch(async () =>
    {
        var page = new SettingsPage(() => Task.FromResult(SettingsPageModel.From(SettingsSchema.Parse(Export), SettingsFile)));
        var window = new Window { Width = 1280, Height = 720, Content = page };
        window.Show();
        await page.OpenAsync();
        page.FindControl<TabControl>("Tabs")!.SelectedIndex = 2;
        Settle();
        try { test(window, page); }
        finally { window.Close(); }
        return true;
    }, TestContext.Current.CancellationToken);

    private (string? Gamertag, string? Language) Saved()
    {
        var page = SettingsPageModel.From(SettingsSchema.Parse(Export), SettingsFile);
        var text = File.Exists(SettingsFile) ? File.ReadAllText(SettingsFile) : "";
        string? Value(string key) => text.Contains(key) ? page.Tabs.SelectMany(tab => tab.Rows).Single(row => row.Key == key).Value : null;
        return (Value("ts4_gamertag"), Value("ts4_language"));
    }

    private static void Type(Window window, SettingsPage page, string text)
    {
        Box(page).Focus();
        Box(page).SelectAll();
        window.KeyTextInput(text);
        Settle();
    }

    // The button goes down and up at one place, as a hand does it, whatever the page does in between.
    private static void Click(Window window, Control control)
    {
        var at = control.TranslatePoint(new Point(control.Bounds.Width / 2, control.Bounds.Height / 2), window)!.Value;
        window.MouseMove(at);
        window.MouseDown(at, MouseButton.Left);
        Settle();
        window.MouseUp(at, MouseButton.Left);
        Settle();
    }

    private static void Settle() => Dispatcher.UIThread.RunJobs();

    private static TextBox Box(SettingsPage page) => page.GetVisualDescendants().OfType<TextBox>().Single();

    private static TextBlock Text(SettingsPage page, string name) => page.FindControl<TextBlock>(name)!;

    private static RadioButton Radio(SettingsPage page, string label) =>
        page.GetVisualDescendants().OfType<RadioButton>().Single(radio => radio.Content as string == label);
}
