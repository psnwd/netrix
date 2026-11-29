namespace Netrix.Models;

/// <summary>
///     Built-in ad blocker: downloads public block lists and applies them to traffic through the proxy
///     and/or to the Windows hosts file.
/// </summary>
public class AdBlockConfig
{
    /// <summary>
    ///     Master switch
    /// </summary>
    public bool Enabled { get; set; } = false;

    /// <summary>
    ///     Block domains that are resolved through the local proxy (host:port)
    /// </summary>
    public bool BlockProxy { get; set; } = true;

    /// <summary>
    ///     Block domains in Netrix's own DNS service (aiodns). Every app whose DNS goes through the tunnel
    ///     gets an NXDOMAIN for a blocked name. The list is a map lookup there, so its size costs nothing.
    /// </summary>
    public bool BlockDns { get; set; } = true;

    /// <summary>
    ///     Block domains for every program on this PC through the Windows hosts file. Off by default: public
    ///     lists are far too big for the hosts file, and past <see cref="Services.AdBlockService.MaxHostsDomains" />
    ///     entries Windows slows every lookup on the machine.
    /// </summary>
    public bool BlockHosts { get; set; } = false;

    /// <summary>
    ///     Refresh the list once when Netrix opens
    /// </summary>
    public bool UpdateOnStart { get; set; } = true;

    /// <summary>
    ///     Refresh the list automatically
    /// </summary>
    public bool AutoUpdate { get; set; } = true;

    /// <summary>
    ///     Refresh interval in hours when <see cref="DailyUpdate" /> is off
    /// </summary>
    public int UpdateIntervalHours { get; set; } = 24;

    /// <summary>
    ///     Refresh once a day at <see cref="DailyUpdateTime" /> instead of every N hours
    /// </summary>
    public bool DailyUpdate { get; set; } = false;

    /// <summary>
    ///     Time of the daily refresh, HH:mm in local time
    /// </summary>
    public string DailyUpdateTime { get; set; } = "03:00";

    /// <summary>
    ///     Last successful download, UTC
    /// </summary>
    public DateTime? LastUpdateUtc { get; set; }

    /// <summary>
    ///     Number of domains in the last successful download
    /// </summary>
    public int LastRuleCount { get; set; }

    /// <summary>
    ///     Last download or hosts write error, empty when everything worked
    /// </summary>
    public string? LastError { get; set; }

    /// <summary>
    ///     Non-fatal note, e.g. why blocking through this PC is off while the proxy block still runs
    /// </summary>
    public string? LastNotice { get; set; }

    /// <summary>
    ///     Block list sources
    /// </summary>
    public List<AdBlockSource> Sources { get; set; } = CreateDefaultSources();

    /// <summary>
    ///     Domains that are never blocked, whatever the lists say (a store checkout, a login, ...)
    /// </summary>
    public List<string> Allow { get; set; } = new();

    public static List<AdBlockSource> CreateDefaultSources()
    {
        return new List<AdBlockSource>
        {
            new()
            {
                Name = "StevenBlack Unified",
                Url = "https://raw.githubusercontent.com/StevenBlack/hosts/master/hosts",
                Enabled = true
            },
            new()
            {
                Name = "AdAway",
                Url = "https://adaway.org/hosts.txt",
                Enabled = true
            },
            new()
            {
                Name = "hagezi Light",
                // hagezi publishes DNS-server formats; -onlydomains is the plain one-domain-per-line list
                Url = "https://raw.githubusercontent.com/hagezi/dns-blocklists/main/wildcard/light-onlydomains.txt",
                Enabled = false
            },
            new()
            {
                Name = "hagezi Pro",
                Url = "https://raw.githubusercontent.com/hagezi/dns-blocklists/main/wildcard/pro-onlydomains.txt",
                Enabled = false
            },
            new()
            {
                // a device that uses its own DNS-over-HTTPS resolver never asks Netrix, so its tracking
                // bypasses every list; refusing the well-known DoH endpoints pushes it back onto this resolver
                Name = "hagezi DoH (stops DoH bypass)",
                Url = "https://raw.githubusercontent.com/hagezi/dns-blocklists/main/wildcard/doh-onlydomains.txt",
                Enabled = false
            },
            new()
            {
                Name = "1Hosts Lite",
                Url = "https://raw.githubusercontent.com/1Hosts/Lite/master/hosts.txt",
                Enabled = false
            },
            new()
            {
                Name = "Badd-Boyz Hosts",
                Url = "https://raw.githubusercontent.com/mitchellkrogza/Badd-Boyz-Hosts/master/hosts",
                Enabled = false
            },
            new()
            {
                Name = "KADhosts",
                Url = "https://raw.githubusercontent.com/PolishFiltersTeam/KADhosts/master/KADhosts.txt",
                Enabled = false
            },
            new()
            {
                Name = "hostsVN",
                Url = "https://raw.githubusercontent.com/bigdargon/hostsVN/master/Extended/hosts",
                Enabled = false
            }
        };
    }
}

public class AdBlockSource
{
    public string Name { get; set; } = string.Empty;

    public string Url { get; set; } = string.Empty;

    public bool Enabled { get; set; } = true;

    /// <summary>
    ///     Rules this source contributed on the last update
    /// </summary>
    public int LastCount { get; set; }

    /// <summary>
    ///     Last successful download of this source, UTC
    /// </summary>
    public DateTime? LastSuccessUtc { get; set; }

    /// <summary>
    ///     Why the last download failed; empty when it worked or the cached copy was used
    /// </summary>
    public string? LastError { get; set; }
}
