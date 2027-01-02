namespace TopSpin4.Launcher.Core;

/// <summary>
/// The Launcher's command line. Without arguments it opens its window on the install it sits in. <c>--cache</c>,
/// <c>--game-exe</c> and <c>--user-data</c> point scripts and tests at other folders. <c>--setup</c> and <c>--play</c> are
/// for another launcher (<see cref="EasySetup"/>) and open no window of ours to click through. A value follows its option as
/// the next argument or after <c>=</c>; another launcher leaves out the whole argument when the player gave no file.
/// </summary>
public sealed record LauncherOptions(string? CacheRoot = null, string? GameExe = null, string? UserDataRoot = null, string? NotSetUp = null)
{
    public const string Usage =
        "Usage: topspin4-launcher [--cache <folder>] [--game-exe <topspin4.exe>] [--user-data <folder>] [--not-set-up <reason>]\n" +
        "       topspin4-launcher --setup [--iso=<image.iso>] [--title-update=<file>]\n" +
        "       topspin4-launcher --play [--safe]";

    /// <summary>Prepare the game from <see cref="Iso"/> and <see cref="TitleUpdate"/>, then exit.</summary>
    public bool Setup { get; init; }
    public string? Iso { get; init; }
    public string? TitleUpdate { get; init; }

    /// <summary>Start the game straight away and exit when it does.</summary>
    public bool Play { get; init; }

    /// <summary><see cref="Play"/> on every setting's original value, leaving the Settings file alone.</summary>
    public bool Safe { get; init; }

    /// <summary>RecompLauncher started this, and it keeps the game up to date: no update check of ours.</summary>
    public bool Managed { get; init; }

    /// <summary>Play was pressed in RecompLauncher's Big Picture mode, on a TV or a handheld.</summary>
    public bool BigPicture { get; init; }

    /// <summary>The update being finished: the Launcher restarted itself after it (<see cref="UpdateInstaller"/>).</summary>
    public string? Updated { get; init; }

    /// <summary>For tests: where to ask for the newest release instead of GitHub.</summary>
    public string? UpdateFeed { get; init; }

    /// <param name="environment">Reads an environment variable; null reads none.</param>
    public static LauncherOptions Parse(IReadOnlyList<string> args, Func<string, string?>? environment = null)
    {
        var options = new LauncherOptions
        {
            Managed = environment?.Invoke("RECOMPLAUNCHER") == "1",
            BigPicture = environment?.Invoke("RECOMPLAUNCHER_MODE") == "bigpicture",
        };
        for (var i = 0; i < args.Count; i++)
        {
            var name = args[i];
            string? value = null;
            if (name.StartsWith("--", StringComparison.Ordinal) && name.IndexOf('=') is > 0 and var equals)
                (name, value) = (name[..equals], name[(equals + 1)..]);
            var joined = value is not null;

            string Value() => value is { Length: > 0 } ? value
                : !joined && i + 1 < args.Count ? args[++i]
                : throw new ArgumentException($"{name} needs a value.\n{Usage}");

            options = name switch
            {
                "--cache" => options with { CacheRoot = Value() },
                "--game-exe" => options with { GameExe = Value() },
                "--user-data" => options with { UserDataRoot = Value() },
                // The game started without setup done (src/not_set_up.h) says why.
                "--not-set-up" => options with { NotSetUp = Value() },
                "--iso" => options with { Iso = Value() },
                "--title-update" => options with { TitleUpdate = Value() },
                "--updated" => options with { Updated = Value() },
                "--update-feed" => options with { UpdateFeed = Value() },
                "--setup" when !joined => options with { Setup = true },
                "--play" when !joined => options with { Play = true },
                "--safe" when !joined => options with { Safe = true },
                _ => throw new ArgumentException($"Unknown option: {args[i]}\n{Usage}"),
            };
        }
        return options;
    }
}
