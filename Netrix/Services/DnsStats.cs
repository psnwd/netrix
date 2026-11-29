using System.Text.Json;

namespace Netrix.Services;

/// <summary>
///     One line of the recent-query log. <see cref="Time" /> is RFC 3339 as written by the DNS service.
/// </summary>
public sealed record DnsQueryStat(string Name, bool Blocked, string Time);

/// <summary>
///     How often a name was refused, highest first
/// </summary>
public sealed record DnsDomainStat(string Name, ulong Count);

/// <summary>
///     Snapshot of the counters the DNS service keeps in memory, written to a file on request.
/// </summary>
public sealed record DnsStats(
    string Started,
    ulong Total,
    ulong Blocked,
    List<DnsDomainStat> Domains,
    List<DnsQueryStat> Recent)
{
    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    /// <summary>
    ///     Share of the lookups that were refused, 0 when the service answered nothing yet
    /// </summary>
    public double BlockedPercent => Total == 0 ? 0 : 100.0 * Blocked / Total;

    internal static DnsStats? Parse(string json)
    {
        try
        {
            var stats = JsonSerializer.Deserialize<DnsStats>(json, Json);
            if (stats == null)
                return null;

            // a truncated or hand-edited snapshot can carry null arrays; the window iterates them
            return stats with
            {
                Domains = stats.Domains ?? new List<DnsDomainStat>(),
                Recent = stats.Recent ?? new List<DnsQueryStat>()
            };
        }
        catch (Exception e)
        {
            Log.Warning(e, "Parsing the DNS statistics failed");
            return null;
        }
    }
}
