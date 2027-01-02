using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace TopSpin4.Launcher.Core;

/// <summary>A heading of the release notes ("Added", "Fixed") and what stands under it, as plain text.</summary>
public sealed record ReleaseNotesSection(string Heading, IReadOnlyList<string> Items);

/// <summary>A release newer than this Launcher, with what installing it needs.</summary>
/// <param name="Sha256">The zip's hash as GitHub computed it when it was uploaded.</param>
public sealed record AvailableUpdate(Version Version, Uri ReleasePage, Uri Download, long Size, string Sha256,
    IReadOnlyList<ReleaseNotesSection> Notes)
{
    /// <summary>"1.1.0".</summary>
    public string Name => ReleaseVersion.Name(Version);
}

/// <summary>
/// Asks GitHub whether a newer release is out: one request when the Launcher opens (the player can turn it off), which
/// sends nothing but the Launcher's name and version. Adapted from WWE All Stars' UpdateCheck (ADR-0004).
/// </summary>
/// <param name="feed">The address of the "latest release" answer; only a test gives another than <see cref="ProjectFeed"/>.</param>
public sealed class UpdateChecker(HttpClient http, Version current, Uri? feed = null)
{
    private const string Repository = "shaneomac1337/Top-Spin-4-Recomp";

    public static readonly Uri ProjectFeed = new($"https://api.github.com/repos/{Repository}/releases/latest");

    /// <summary>Downloads come only from here, whatever the answer says.</summary>
    private const string DownloadPrefix = $"https://github.com/{Repository}/releases/";

    /// <summary>How long the check waits; the window never waits for it.</summary>
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    private readonly Uri _feed = feed ?? ProjectFeed;

    /// <summary>The newest release if it is newer than this one, else null.</summary>
    /// <exception cref="UpdateException">GitHub could not be asked. At start that is not worth a message; after "Check now" it is.</exception>
    public async Task<AvailableUpdate?> CheckAsync(CancellationToken cancel = default)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        deadline.CancelAfter(Timeout);
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, _feed);
            // GitHub refuses API requests without a User-Agent.
            request.Headers.UserAgent.Add(new ProductInfoHeaderValue("TopSpin4RecompLauncher", ReleaseVersion.Name(current)));
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
            using var response = await http.SendAsync(request, deadline.Token);
            if (!response.IsSuccessStatusCode)
                throw new UpdateException((int)response.StatusCode is 403 or 429
                    ? "GitHub is not answering more checks from your network right now. Try again in an hour."
                    : $"GitHub answered with an error ({(int)response.StatusCode}). Try again later.");
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(deadline.Token));
            return Read(json.RootElement);
        }
        catch (OperationCanceledException) when (!cancel.IsCancellationRequested)
        {
            throw new UpdateException("GitHub did not answer in time. Check your internet connection, then try again.");
        }
        catch (Exception error) when (error is HttpRequestException or IOException)
        {
            throw new UpdateException("GitHub could not be reached. Check your internet connection, then try again.", error);
        }
        catch (Exception error) when (error is JsonException or InvalidOperationException or KeyNotFoundException or FormatException)
        {
            throw new UpdateException("GitHub's answer could not be read. Try again later.", error);
        }
    }

    private AvailableUpdate? Read(JsonElement release)
    {
        if (ReleaseVersion.Parse(release.GetProperty("tag_name").GetString()!) is not { } latest
            || latest <= ReleaseVersion.Normalize(current)) return null;
        var page = new Uri(release.GetProperty("html_url").GetString()!);
        foreach (var asset in release.GetProperty("assets").EnumerateArray())
        {
            if (!string.Equals(asset.GetProperty("name").GetString(), $"TopSpin4Recomp-{ReleaseVersion.Name(latest)}.zip",
                    StringComparison.OrdinalIgnoreCase)) continue;
            var url = asset.GetProperty("browser_download_url").GetString()!;
            // Without GitHub's hash the download can't be checked, so it isn't offered.
            if (!asset.TryGetProperty("digest", out var digest) || digest.GetString() is not { } hash
                || !hash.StartsWith("sha256:", StringComparison.Ordinal) || hash.Length != 7 + 64) continue;
            if (_feed == ProjectFeed && (!url.StartsWith(DownloadPrefix, StringComparison.Ordinal)
                || !page.AbsoluteUri.StartsWith(DownloadPrefix, StringComparison.Ordinal))) continue;
            return new AvailableUpdate(latest, page, new Uri(url), asset.GetProperty("size").GetInt64(), hash[7..].ToLowerInvariant(),
                ReleaseNotes.Parse(release.TryGetProperty("body", out var body) ? body.GetString() : null));
        }
        // A release whose zip isn't up yet: the next start finds it.
        return null;
    }
}

/// <summary>Something went wrong with an update; the message is the player's.</summary>
public sealed class UpdateException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>Release tags such as <c>v1.0.6</c> as comparable versions.</summary>
public static class ReleaseVersion
{
    /// <summary>The tag's version with missing parts as zero, or null for a pre-release or anything else.</summary>
    public static Version? Parse(string tag)
    {
        var text = tag.StartsWith('v') || tag.StartsWith('V') ? tag[1..] : tag;
        return Version.TryParse(text, out var version) ? Normalize(version) : null;
    }

    /// <summary>The version in "1.0.6+85b27f6…" or the footer's "1.0.6 (85b27f6)"; 0.0.0 when there is none.</summary>
    public static Version OfBuild(string? informational) =>
        Parse((informational ?? "").Split('+', '-', ' ')[0]) ?? new Version(0, 0, 0);

    public static Version Normalize(Version version) => new(version.Major, version.Minor, Math.Max(version.Build, 0));

    public static string Name(Version version) => Normalize(version).ToString(3);
}

/// <summary>A GitHub release's text as the Launcher shows it: its "### Added" headings and the bullets under them.</summary>
public static partial class ReleaseNotes
{
    public static IReadOnlyList<ReleaseNotesSection> Parse(string? markdown)
    {
        var sections = new List<(string Heading, List<string> Items)>();
        // Only a bullet's own following lines belong to it; a paragraph after a blank line is for the release page.
        var inItem = false;
        foreach (var raw in (markdown ?? "").ReplaceLineEndings("\n").Split('\n'))
        {
            var line = raw.Trim();
            if (line.StartsWith('#'))
            {
                sections.Add((Plain(line.TrimStart('#')), []));
                inItem = false;
            }
            else if (sections.Count > 0 && (line.StartsWith("- ") || line.StartsWith("* ")))
            {
                sections[^1].Items.Add(Plain(line[2..]));
                inItem = true;
            }
            else if (line.Length == 0) inItem = false;
            else if (inItem) sections[^1].Items[^1] += " " + Plain(line);
        }
        return sections.Where(section => section.Items.Count > 0)
            .Select(section => new ReleaseNotesSection(section.Heading, section.Items)).ToList();
    }

    // Links keep their text; bold and code marks go; issue numbers such as " (#23, #25)" mean nothing to a player.
    private static string Plain(string text) =>
        IssueNumbers().Replace(Link().Replace(text, "$1").Replace("**", "").Replace("`", ""), "").Trim();

    [GeneratedRegex(@"\[([^\]]+)\]\([^)]+\)")]
    private static partial Regex Link();

    [GeneratedRegex(@" \((?:issues? )?#\d+(?:, #\d+)*\)")]
    private static partial Regex IssueNumbers();
}
