using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.VisualStudio.Threading;
using Netrix.Interops;
using Netrix.Models;
using Netrix.Utils;

namespace Netrix.Services;

/// <summary>
///     Downloads public block lists (hosts / domains / AdGuard syntax), keeps <c>data\adblock\domains.txt</c>
///     up to date and applies the result to the Windows hosts file and to the proxy.
/// </summary>
public static class AdBlockService
{
    private const string BeginMarker = "# >>> Netrix Ad Blocker >>>";
    private const string EndMarker = "# <<< Netrix Ad Blocker <<<";

    private static readonly char[] DomainSeparators = { '^', '$', '/', '#', ' ', '\t', '|' };

    /// <summary>
    ///     Upper bound for the block written into the Windows hosts file. The DNS client resolves every single
    ///     name through that file: with the ~82 000 domains of two merged public lists, a cache flush takes over
    ///     30 s and each fresh lookup hundreds of ms, so the whole machine behaves as if it has no network at
    ///     all. The proxy block has no such limit, so past this size only the proxy block is used.
    /// </summary>
    public const int MaxHostsDomains = 5000;

    private const int MinTimerSeconds = 30;

    /// <summary>
    ///     Wait before a source that failed at the connection level is downloaded again
    /// </summary>
    private const int RetryDelaySeconds = 8;

    private static readonly AsyncSemaphore UpdateLock = new(1);
    private static readonly object DomainsLock = new();
    private static readonly object HostsLock = new();
    private static readonly object TimerLock = new();

    private static HashSet<string> _domains = new(StringComparer.OrdinalIgnoreCase);
    private static DateTime _domainsWriteTime = DateTime.MinValue;
    private static bool _domainsLoaded;

    private static System.Threading.Timer? _timer;

    // failed downloads back off instead of retrying every 30 s and re-downloading megabytes all session long
    private static DateTime? _retryAtLocal;
    private static int _failures;

    public static string DataDirectory => Path.Combine(Global.NetrixDir, "data", "adblock");

    /// <summary>
    ///     Merged, one-domain-per-line list. Written by <see cref="UpdateAsync" />.
    /// </summary>
    public static string DomainsFile => Path.Combine(DataDirectory, "domains.txt");

    private static string BackupFile => Path.Combine(DataDirectory, "hosts.backup");

    /// <summary>
    ///     Windows hosts file
    /// </summary>
    public static string HostsFile => Path.Combine(Environment.SystemDirectory, "drivers", "etc", "hosts");

    public static AdBlockConfig Config => Global.Settings.AdBlock;

    /// <summary>
    ///     Domains of the current list, re-read when the file changes
    /// </summary>
    public static IReadOnlyCollection<string> Domains
    {
        get
        {
            lock (DomainsLock)
            {
                EnsureDomainsLoaded();
                return _domains;
            }
        }
    }

    /// <summary>
    ///     Domains to black-hole in the proxy, empty when proxy blocking is off
    /// </summary>
    public static IReadOnlyCollection<string> ProxyBlockDomains()
    {
        if (!Config.Enabled || !Config.BlockProxy)
            return Array.Empty<string>();

        var domains = Domains;
        return domains.Count == 0 ? Array.Empty<string>() : domains;
    }

    /// <summary>
    ///     List handed to aiodns, empty when DNS blocking is off. Unlike the hosts file, the .bin keeps the
    ///     names in a map and walks the labels of a query, so 200 000 entries cost the same as one.
    /// </summary>
    public static string DnsBlockPath()
    {
        return Config.Enabled && Config.BlockDns && File.Exists(DomainsFile) ? DomainsFile : string.Empty;
    }

    /// <summary>
    ///     Counters of the running DNS service: lookups answered, lookups refused, the names refused most often
    ///     and the most recent queries. Empty when the service never ran in this process.
    /// </summary>
    public static async Task<DnsStats?> ReadDnsStatsAsync()
    {
        try
        {
            var path = Path.Combine(DataDirectory, "dns-stats.json");
            Directory.CreateDirectory(DataDirectory);

            if (!AioDNS.Dial(AioDNS.NameList.TYPE_STATS, path))
                return null;

            // the write is synchronous inside the service, so the file is complete when Dial returns
            return File.Exists(path) ? DnsStats.Parse(await File.ReadAllTextAsync(path)) : null;
        }
        catch (Exception e)
        {
            Log.Warning(e, "Reading the DNS statistics failed");
            return null;
        }
    }

    /// <summary>
    ///     Start the counters again
    /// </summary>
    public static void ResetDnsStats()
    {
        try
        {
            AioDNS.Dial(AioDNS.NameList.TYPE_STATS_RESET, string.Empty);
        }
        catch (Exception e)
        {
            Log.Warning(e, "Resetting the DNS statistics failed");
        }
    }

    /// <summary>
    ///     Next automatic refresh in local time, <c>null</c> when auto update is off
    /// </summary>
    public static DateTime? NextUpdateLocal()
    {
        if (!Config.Enabled || !Config.AutoUpdate)
            return null;

        if (Config.DailyUpdate && TimeOnly.TryParse(Config.DailyUpdateTime, out var time))
        {
            var now = DateTime.Now;
            var next = now.Date + time.ToTimeSpan();
            if (next <= now)
                next = next.AddDays(1);

            return NotBefore(next);
        }

        var interval = TimeSpan.FromHours(Math.Clamp(Config.UpdateIntervalHours, 1, 720));
        return NotBefore(Config.LastUpdateUtc?.ToLocalTime().Add(interval) ?? DateTime.Now);
    }

    /// <summary>
    ///     A retry that follows a failed download pushes the next attempt out
    /// </summary>
    private static DateTime NotBefore(DateTime next)
    {
        lock (TimerLock)
            return _retryAtLocal is { } retry && retry > next ? retry : next;
    }

    /// <summary>
    ///     Call once when the main window is up. Applies the cached list and schedules the next refresh.
    /// </summary>
    public static void Start()
    {
        try
        {
            if (!Directory.Exists(DataDirectory))
                Directory.CreateDirectory(DataDirectory);
        }
        catch (Exception e)
        {
            Log.Warning(e, "Create the ad blocker data directory failed");
        }

        Task.Run(ApplyHostsFile).Forget();

        var missing = !File.Exists(DomainsFile);
        var due = Config.AutoUpdate && NextUpdateLocal() is { } next && next <= DateTime.Now;
        if (Config.Enabled && (Config.UpdateOnStart || missing || due))
            // The tunnel is still being built when the window opens, and until its adapter and DNS are up a
            // lookup can answer "no data"; the first refresh used to fail on that and lose a source.
            UpdateAfterAsync(TimeSpan.FromSeconds(10)).Forget();
        else
            Reschedule();
    }

    private static async Task UpdateAfterAsync(TimeSpan delay)
    {
        await Task.Delay(delay);
        UpdateInBackground();
    }

    /// <summary>
    ///     Refresh in the background, logging and rescheduling on failure
    /// </summary>
    public static void UpdateInBackground()
    {
        UpdateInBackgroundAsync().Forget();
    }

    /// <summary>
    ///     Re-arm the automatic refresh timer after the settings changed
    /// </summary>
    public static void Reschedule()
    {
        lock (TimerLock)
        {
            _timer?.Dispose();
            _timer = null;

            var next = NextUpdateLocal();
            if (next == null)
                return;

            var due = next.Value - DateTime.Now;
            if (due < TimeSpan.FromSeconds(MinTimerSeconds))
                due = TimeSpan.FromSeconds(MinTimerSeconds);

            _timer = new System.Threading.Timer(_ => UpdateInBackground(), null, due, Timeout.InfiniteTimeSpan);
            Log.Debug("Ad blocker next update: {Time}", next.Value);
        }
    }

    /// <summary>
    ///     Remember a failed download: retry later, and later again on every further failure. A dead link used
    ///     to be retried every 30 s, which re-downloaded and re-parsed several megabytes for the whole session.
    /// </summary>
    public static void NoteFailure()
    {
        lock (TimerLock)
        {
            _failures = Math.Min(_failures + 1, 6);
            var minutes = Math.Min(5 * Math.Pow(2, _failures - 1), 120);
            _retryAtLocal = DateTime.Now.AddMinutes(minutes);
            Log.Debug("Ad blocker update failed {Failures} time(s), retry in {Minutes} min", _failures, minutes);
        }
    }

    private static void NoteSuccess()
    {
        lock (TimerLock)
        {
            _failures = 0;
            _retryAtLocal = null;
        }
    }

    private static async Task UpdateInBackgroundAsync()
    {
        try
        {
            await UpdateAsync(null);
        }
        catch (Exception e)
        {
            Log.Warning(e, "Ad blocker list update failed");
            NoteFailure();
        }
        finally
        {
            Reschedule();
        }
    }

    /// <summary>
    ///     Download every enabled source, merge it, write <see cref="DomainsFile" /> and apply it
    /// </summary>
    /// <returns>Number of rules</returns>
    public static async Task<int> UpdateAsync(IProgress<string>? progress)
    {
        using var _ = await UpdateLock.EnterAsync();

        var sources = Config.Sources.Where(s => s.Enabled && !string.IsNullOrWhiteSpace(s.Url)).ToList();
        if (sources.Count == 0)
            throw new MessageException(i18N.Translate("No blocklist source is enabled"));

        var domains = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var allowed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var errors = new List<string>();
        var cache = LoadCache();

        // the user's own exceptions win over every list, like the '@@' lines inside a list
        foreach (var domain in Config.Allow)
            if (NormalizeDomain(domain) is { } exception)
                allowed.Add(exception);

        foreach (var source in sources)
        {
            progress?.Report(i18N.TranslateFormat("Downloading {0}...", source.Name));
            cache.TryGetValue(source.Url, out var entry);
            var cachedFile = CachedSourceFile(source.Url);

            try
            {
                // validators are only meaningful together with the local copy they describe
                var hasCache = File.Exists(cachedFile);
                var (status, text, etag, lastModified) = await DownloadSourceAsync(source,
                    hasCache ? entry?.ETag : null,
                    hasCache ? entry?.LastModified : null);

                if (status == HttpStatusCode.NotModified && hasCache)
                {
                    // the file is unchanged, its domains come from the local copy instead of 5 MB again
                    source.LastCount = ReadCachedSource(cachedFile, domains, allowed);
                    Log.Information("Ad block source {Name} not modified since {Time}", source.Name, entry?.FetchedUtc);
                }
                else
                {
                    var sourceDomains = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    var sourceAllowed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    using (var reader = new StringReader(text))
                        ParseInto(reader, sourceDomains, sourceAllowed);

                    sourceDomains.ExceptWith(sourceAllowed);
                    domains.UnionWith(sourceDomains);
                    allowed.UnionWith(sourceAllowed);

                    WriteCachedSource(cachedFile, sourceDomains, sourceAllowed);
                    cache[source.Url] = new SourceCache(etag, lastModified, DateTime.UtcNow);
                    source.LastCount = sourceDomains.Count;
                }

                source.LastSuccessUtc = DateTime.UtcNow;
                source.LastError = null;
            }
            catch (Exception e)
            {
                Log.Warning(e, "Download ad block source {Name} ({Url}) failed", source.Name, source.Url);
                source.LastError = e.Message;

                // a flaky link must not silently shrink the list: reuse the last copy of this source
                if (File.Exists(cachedFile))
                {
                    source.LastCount = ReadCachedSource(cachedFile, domains, allowed);
                    Log.Warning("Using the cached copy of {Name}", source.Name);
                }
                else
                {
                    errors.Add($"{source.Name}: {e.Message}");
                }
            }
        }

        SaveCache(cache);

        RemoveAllowed(domains, allowed);

        if (domains.Count == 0)
            throw new MessageException(errors.Count > 0
                ? string.Join(Constants.EOF, errors)
                : i18N.Translate("The downloaded block lists are empty"));

        WriteDomains(domains);
        InvalidateDomains();

        // the running DNS service holds the list in memory; hand it the new one instead of waiting for a restart
        ReloadDnsBlockList();

        // writing the hosts file is disk bound and can take a moment with large lists; it also fills
        // LastNotice, which has to be saved together with the counts below
        await Task.Run(ApplyHostsFile);

        Config.LastUpdateUtc = DateTime.UtcNow;
        Config.LastRuleCount = domains.Count;
        Config.LastError = errors.Count > 0 ? string.Join("; ", errors) : null;
        await Configuration.SaveAsync();

        progress?.Report(i18N.TranslateFormat("Updated {0} rules", domains.Count));

        NoteSuccess();
        return domains.Count;
    }

    /// <summary>
    ///     Download one source, retrying a connection level failure once: the resolver can answer "no data"
    ///     while the tunnel is coming up, and a plain re-download a few seconds later succeeds. Conditional
    ///     headers make an unchanged list a 304 with no body instead of several megabytes.
    /// </summary>
    private static async Task<(HttpStatusCode Status, string Text, string? ETag, string? LastModified)>
        DownloadSourceAsync(AdBlockSource source, string? etag, string? lastModified)
    {
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                return await WebUtil.DownloadStringConditionalAsync(source.Url, etag, lastModified, 120000);
            }
            catch (Exception e) when (attempt == 0 && e is HttpRequestException or TaskCanceledException)
            {
                Log.Warning("Download of {Name} failed, retrying in {Seconds} s: {Message}",
                    source.Name, RetryDelaySeconds, e.Message);
                await Task.Delay(TimeSpan.FromSeconds(RetryDelaySeconds));
            }
        }
    }

    #region Per source cache

    private sealed class SourceCache
    {
        public SourceCache()
        {
        }

        public SourceCache(string? etag, string? lastModified, DateTime fetchedUtc)
        {
            ETag = etag;
            LastModified = lastModified;
            FetchedUtc = fetchedUtc;
        }

        public string? ETag { get; set; }

        public string? LastModified { get; set; }

        public DateTime FetchedUtc { get; set; }
    }

    private static string CacheDirectory => Path.Combine(DataDirectory, "cache");

    private static string CacheIndexFile => Path.Combine(CacheDirectory, "index.json");

    /// <summary>
    ///     File holding the parsed result of one source, named after the URL so a rename keeps the entry
    /// </summary>
    private static string CachedSourceFile(string url)
    {
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(url))).ToLowerInvariant();
        return Path.Combine(CacheDirectory, hash[..16] + ".txt");
    }

    private static Dictionary<string, SourceCache> LoadCache()
    {
        try
        {
            if (File.Exists(CacheIndexFile))
                return JsonSerializer.Deserialize<Dictionary<string, SourceCache>>(File.ReadAllText(CacheIndexFile))
                       ?? new Dictionary<string, SourceCache>();
        }
        catch (Exception e)
        {
            Log.Warning(e, "Read the ad blocker cache index failed");
        }

        return new Dictionary<string, SourceCache>();
    }

    private static void SaveCache(Dictionary<string, SourceCache> cache)
    {
        try
        {
            Directory.CreateDirectory(CacheDirectory);
            var temp = CacheIndexFile + ".tmp";
            File.WriteAllText(temp, JsonSerializer.Serialize(cache), new UTF8Encoding(false));
            File.Move(temp, CacheIndexFile, true);
        }
        catch (Exception e)
        {
            Log.Warning(e, "Write the ad blocker cache index failed");
        }
    }

    /// <summary>
    ///     Domains of one source as written by <see cref="WriteCachedSource" />; allow entries start with '!'
    /// </summary>
    private static int ReadCachedSource(string path, ISet<string> domains, ISet<string> allowed)
    {
        var count = 0;
        try
        {
            foreach (var line in File.ReadLines(path))
            {
                var value = line.Trim();
                if (value.Length < 2)
                    continue;

                if (value[0] == '!')
                {
                    allowed.Add(value[1..]);
                    continue;
                }

                domains.Add(value);
                count++;
            }
        }
        catch (Exception e)
        {
            Log.Warning(e, "Read the cached ad block source {Path} failed", path);
        }

        return count;
    }

    private static void WriteCachedSource(string path, IEnumerable<string> domains, IEnumerable<string> allowed)
    {
        try
        {
            Directory.CreateDirectory(CacheDirectory);
            var temp = path + ".tmp";
            using (var writer = new StreamWriter(temp, false, new UTF8Encoding(false)))
            {
                foreach (var domain in domains)
                    writer.WriteLine(domain);

                foreach (var domain in allowed)
                    writer.WriteLine("!" + domain);
            }

            File.Move(temp, path, true);
        }
        catch (Exception e)
        {
            Log.Warning(e, "Write the cached ad block source {Path} failed", path);
        }
    }

    #endregion

    /// <summary>
    ///     Hand the freshly written list to the DNS service when it is running, so an update does not need a
    ///     stop/start of the tunnel to take effect.
    /// </summary>
    private static void ReloadDnsBlockList()
    {
        try
        {
            AioDNS.Dial(AioDNS.NameList.TYPE_RELOAD, string.Empty);
        }
        catch (Exception e)
        {
            // the service may not have been started in this process; the next Start picks the list up
            Log.Debug(e, "Reload the DNS block list failed");
        }
    }

    /// <summary>
    ///     Replace the Netrix block in the Windows hosts file, or remove it when PC blocking is off
    /// </summary>
    public static void ApplyHostsFile()
    {
        lock (HostsLock)
        {
            try
            {
                if (!File.Exists(HostsFile))
                    return;

                var original = File.ReadAllText(HostsFile);
                var cleaned = RemoveHostsSection(original);

                IReadOnlyCollection<string>? domains = null;
                if (Config.Enabled && Config.BlockHosts && File.Exists(DomainsFile))
                {
                    var list = Domains;
                    if (list.Count > MaxHostsDomains)
                    {
                        // writing this would take the machine's DNS down; keep the proxy block and take any
                        // block this or an older build left in the file back out
                        Config.LastNotice = i18N.TranslateFormat(
                            "The list has {0} domains and the hosts file cannot hold more than {1} without slowing every lookup on this PC, so this PC blocking is off. The proxy and DNS blocks still apply.",
                            list.Count, MaxHostsDomains);
                        Log.Warning("Ad blocker hosts block skipped: {Count} domains, limit is {Limit}",
                            list.Count, MaxHostsDomains);
                    }
                    else
                    {
                        domains = list;
                        Config.LastNotice = null;
                    }
                }
                else
                {
                    Config.LastNotice = null;
                }

                var result = domains is { Count: > 0 } ? BuildHostsContent(cleaned, domains) : cleaned;

                if (result == original)
                    return;

                if (!Directory.Exists(DataDirectory))
                    Directory.CreateDirectory(DataDirectory);

                if (!File.Exists(BackupFile))
                    File.Copy(HostsFile, BackupFile, true);

                File.WriteAllText(HostsFile, result, new UTF8Encoding(false));
                NativeMethods.RefreshDNSCache();

                Log.Information("Ad blocker hosts entries: {Count}", domains?.Count ?? 0);
            }
            catch (Exception e)
            {
                Config.LastError = e.Message;
                Log.Error(e, "Writing the hosts file for the ad blocker failed");
            }
        }
    }

    /// <summary>
    ///     Drop every entry an exception covers. Blocking matches suffixes (aiodns walks the labels of a
    ///     query, the proxy rule uses <c>domain:</c>), so an allowed parent has to take its descendants with
    ///     it: removing only the exact name left <c>pagead2.example.com</c> blocked after allowing
    ///     <c>example.com</c>.
    /// </summary>
    internal static void RemoveAllowed(HashSet<string> domains, IReadOnlySet<string> allowed)
    {
        if (allowed.Count > 0)
            domains.RemoveWhere(domain => IsAllowed(domain, allowed));
    }

    /// <summary>
    ///     True when the domain, or any name it is under, is in the exception list
    /// </summary>
    internal static bool IsAllowed(string domain, IReadOnlySet<string> allowed)
    {
        if (allowed.Count == 0)
            return false;

        var current = domain;
        while (true)
        {
            if (allowed.Contains(current))
                return true;

            var dot = current.IndexOf('.');
            if (dot < 0)
                return false;

            current = current[(dot + 1)..];
        }
    }

    /// <summary>
    ///     Parse hosts, plain domain and AdGuard style lines into <paramref name="domains" />
    /// </summary>
    internal static void ParseInto(TextReader reader, ISet<string> domains, ISet<string> allowed)
    {
        string? line;
        while ((line = reader.ReadLine()) != null)
        {
            line = line.Trim();
            if (line.Length == 0 || line[0] is '#' or '!' or ';')
                continue;

            // cosmetic filters have no address to block
            if (line.Contains("##", StringComparison.Ordinal) || line.Contains("#@#", StringComparison.Ordinal) ||
                line.Contains("#$#", StringComparison.Ordinal) || line.Contains("#?#", StringComparison.Ordinal))
                continue;

            // @@||example.com^ is an allowlist entry
            if (line.StartsWith("@@", StringComparison.Ordinal))
            {
                var allow = ExtractDomain(line[2..]);
                if (allow != null)
                    allowed.Add(allow);

                continue;
            }

            var domain = ExtractDomain(line);
            if (domain != null)
                domains.Add(domain);
        }
    }

    internal static string? ExtractDomain(string line)
    {
        if (line.Contains("://", StringComparison.Ordinal))
            return null;

        if (line.StartsWith("address=/", StringComparison.Ordinal))
        {
            // dnsmasq: address=/example.com/0.0.0.0
            var end = line.IndexOf('/', 9);
            line = end > 9 ? line[9..end] : line[9..];
        }
        else if (line.StartsWith("||", StringComparison.Ordinal))
        {
            line = line[2..];
        }
        else
        {
            var parts = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0)
                return null;

            line = parts.Length >= 2 && IPAddress.TryParse(parts[0], out _) ? parts[1] : parts[0];
        }

        var cut = line.IndexOfAny(DomainSeparators);
        if (cut >= 0)
            line = line[..cut];

        line = line.Trim().TrimStart('*').TrimStart('.');
        return NormalizeDomain(line);
    }

    internal static string? NormalizeDomain(string value)
    {
        value = value.Trim().Trim('.');
        if (value.Length is 0 or > 253)
            return null;

        if (!value.Contains('.') || IPAddress.TryParse(value, out _))
            return null;

        foreach (var c in value)
            if (!char.IsAsciiLetterOrDigit(c) && c is not ('-' or '.' or '_'))
                return null;

        if (value.StartsWith('-') || value.EndsWith('-') || value.StartsWith('.') || value.EndsWith('.') ||
            value.Contains("..", StringComparison.Ordinal))
            return null;

        foreach (var label in value.Split('.'))
        {
            if (label.Length is 0 or > 63)
                return null;

            if (label.StartsWith('-') || label.EndsWith('-'))
                return null;
        }

        return value.ToLowerInvariant();
    }

    /// <summary>
    ///     Remove the marker block, keeping everything the user put in the hosts file
    /// </summary>
    internal static string RemoveHostsSection(string text)
    {
        var begin = text.IndexOf(BeginMarker, StringComparison.Ordinal);
        if (begin < 0)
            return text;

        var end = text.IndexOf(EndMarker, begin, StringComparison.Ordinal);
        var stop = end < 0 ? text.Length : end + EndMarker.Length;
        while (stop < text.Length && text[stop] is not ('\r' or '\n'))
            stop++;
        if (stop < text.Length && text[stop] == '\r')
            stop++;
        if (stop < text.Length && text[stop] == '\n')
            stop++;

        var head = text[..begin].TrimEnd('\r', '\n', ' ', '\t');
        var tail = text[stop..].TrimStart('\r', '\n');
        if (head.Length == 0)
            return tail.Length == 0 ? string.Empty : tail.TrimEnd() + Constants.EOF;

        return head + Constants.EOF + Constants.EOF + (tail.Length == 0 ? string.Empty : tail.TrimEnd() + Constants.EOF);
    }

    internal static string BuildHostsContent(string cleaned, IReadOnlyCollection<string> domains)
    {
        var builder = new StringBuilder(domains.Count * 20 + 256);
        builder.Append(cleaned.TrimEnd()).Append(Constants.EOF).Append(Constants.EOF);
        builder.Append(BeginMarker).Append(Constants.EOF);
        builder.Append("# ").Append(domains.Count).Append(" domains, managed by Netrix. Remove this block to disable.").Append(Constants.EOF);

        foreach (var domain in domains.OrderBy(d => d, StringComparer.Ordinal))
            builder.Append("0.0.0.0 ").Append(domain).Append(Constants.EOF);

        builder.Append(EndMarker).Append(Constants.EOF);
        return builder.ToString();
    }

    private static void WriteDomains(IEnumerable<string> domains)
    {
        if (!Directory.Exists(DataDirectory))
            Directory.CreateDirectory(DataDirectory);

        var temp = DomainsFile + ".tmp";
        using (var writer = new StreamWriter(temp, false, new UTF8Encoding(false)))
        {
            writer.WriteLine($"# Netrix ad blocker list, updated {DateTime.UtcNow:u}");
            writer.WriteLine("# One domain per line. Lines starting with # are ignored.");
            foreach (var domain in domains.OrderBy(d => d, StringComparer.Ordinal))
                writer.WriteLine(domain);
        }

        lock (DomainsLock)
        {
            File.Move(temp, DomainsFile, true);
        }
    }

    private static void EnsureDomainsLoaded()
    {
        if (!File.Exists(DomainsFile))
        {
            if (!_domainsLoaded)
            {
                _domains = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                _domainsLoaded = true;
            }

            return;
        }

        var writeTime = File.GetLastWriteTimeUtc(DomainsFile);
        if (_domainsLoaded && writeTime == _domainsWriteTime)
            return;

        var domains = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var dropped = 0;
        try
        {
            foreach (var line in File.ReadLines(DomainsFile))
            {
                var value = line.Trim();
                if (value.Length == 0 || value[0] == '#')
                    continue;

                // the file is documented as editable and these lines end up in the hosts file as
                // administrator, so never copy a line that is not a bare domain
                if (NormalizeDomain(value) is { } domain)
                    domains.Add(domain);
                else
                    dropped++;
            }
        }
        catch (Exception e)
        {
            Log.Warning(e, "Read the ad blocker list failed");
        }

        if (dropped > 0)
            Log.Warning("Ad blocker list: {Count} invalid line(s) ignored", dropped);

        _domains = domains;
        _domainsWriteTime = writeTime;
        _domainsLoaded = true;
    }

    private static void InvalidateDomains()
    {
        lock (DomainsLock)
        {
            _domainsLoaded = false;
            _domainsWriteTime = DateTime.MinValue;
        }
    }
}
