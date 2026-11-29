using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Netrix.Models.GitHubRelease;
using Netrix.Utils;

namespace Netrix.Controllers;

public static class UpdateChecker
{
    public const string Owner = @"psnwd";
    public const string Repo = @"Netrix";

    public const string Name = @"Netrix";
    public const string Copyright = @"Copyright © 2019 AmazingDM and Contributors; Netrix changes © 2026 psnwd";

    public const string AssemblyVersion = @"2.1.6";
    private const string Suffix = @"";

    public static readonly string Version = $"{AssemblyVersion}{(string.IsNullOrEmpty(Suffix) ? "" : $"-{Suffix}")}";

    public static Release LatestRelease = null!;

    public static string LatestVersionNumber => LatestRelease.tag_name;

    public static string LatestVersionUrl => LatestRelease.html_url;

    public static event EventHandler? NewVersionFound;

    public static event EventHandler? NewVersionFoundFailed;

    public static event EventHandler? NewVersionNotFound;

    /// <returns><c>false</c> when the check could not reach GitHub at all.</returns>
    public static async Task<bool> CheckAsync(bool isPreRelease)
    {
        try
        {
            var latest = await FetchLatestAsync(isPreRelease);
            if (latest == null)
            {
                Log.Information("No release published yet");
                NewVersionNotFound?.Invoke(null, EventArgs.Empty);
                return true;
            }

            LatestRelease = latest;
            Log.Information("Github latest release: {Version}", LatestRelease.tag_name);
            if (VersionUtil.CompareVersion(LatestRelease.tag_name, Version) > 0)
            {
                Log.Information("Found newer version");
                NewVersionFound?.Invoke(null, EventArgs.Empty);
            }
            else
            {
                Log.Information("Already the latest version");
                NewVersionNotFound?.Invoke(null, EventArgs.Empty);
            }

            return true;
        }
        catch (Exception e)
        {
            if (e is HttpRequestException or TaskCanceledException)
                Log.Warning(e, "Get releases failed");
            else
                Log.Error(e, "Get releases error");

            NewVersionFoundFailed?.Invoke(null, EventArgs.Empty);
            return false;
        }
    }

    /// <summary>
    ///     api.github.com is reachable in one moment and blackholed the next on some networks (and the app asks
    ///     before the tunnel is up), so a failed API call falls back to the release page redirect. That carries
    ///     the tag, which is all the "new version available" notification needs; installing updates still
    ///     requires the API, because only it has the asset list.
    /// </summary>
    private static async Task<Release?> FetchLatestAsync(bool isPreRelease)
    {
        try
        {
            var url = new GitHubRelease(Owner, Repo).AllReleaseUrl;
            var (_, json) = await WebUtil.DownloadStringAsync(WebUtil.CreateRequest(url, timeout: 15_000));
            var releases = JsonSerializer.Deserialize<List<Release>>(json)!;
            return GetLatestRelease(releases, isPreRelease);
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException)
        {
            Log.Warning(e, "Get releases through the API failed, trying the release page");
            return await FetchLatestFromReleasePageAsync();
        }
    }

    /// <summary>
    ///     github.com/releases/latest answers with a redirect to /releases/tag/{tag}; the page itself is not parsed.
    /// </summary>
    private static async Task<Release?> FetchLatestFromReleasePageAsync()
    {
        var url = $"https://github.com/{Owner}/{Repo}/releases/latest";
        var location = await WebUtil.GetRedirectLocationAsync(url, 10_000);
        if (location == null)
            return null;

        var segments = location.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (segments.Length < 2 || segments[^2] != "tag")
            // no release yet: the same URL redirects to /releases
            return null;

        return new Release
        {
            tag_name = segments[^1],
            html_url = location.ToString(),
            body = string.Empty,
            assets = Array.Empty<Asset>()
        };
    }

    public static (string fileName, string sha256) GetLatestUpdateFileNameAndHash(string? keyword = null)
    {
        var matches = Regex.Matches(LatestRelease.body, @"^\| (?<filename>.*) \| (?<sha256>.*) \|\r?$", RegexOptions.Multiline).Skip(2);
        /*
          Skip(2)
          
          | File | SHA256 |
          | :- | :- |
       */

        Match match = keyword == null ? matches.First() : matches.First(m => m.Groups["filename"].Value.Contains(keyword));

        return (match.Groups["filename"].Value, match.Groups["sha256"].Value);
    }

    public static string GetLatestReleaseContent()
    {
        var sb = new StringBuilder();
        foreach (string l in LatestRelease.body.GetLines(false).SkipWhile(l => l.FirstOrDefault() != '#'))
        {
            if (l.Contains("Checksums"))
                break;

            sb.AppendLine(l);
        }

        return sb.ToString();
    }

    internal static Release? GetLatestRelease(IEnumerable<Release> releases, bool isPreRelease)
    {
        if (!isPreRelease)
            releases = releases.Where(release => !release.prerelease);

        var ordered = releases.OrderByDescending(release => release.tag_name, new VersionUtil.VersionComparer());
        return ordered.FirstOrDefault();
    }
}
