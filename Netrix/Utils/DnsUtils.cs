using System.Collections;
using System.Net;
using System.Net.Sockets;
using Microsoft.VisualStudio.Threading;

namespace Netrix.Utils;

public static class DnsUtils
{
    /// <summary>
    ///     How long an answer is reused. Server hostnames are often dynamic DNS names, so a cache without an
    ///     expiry kept dialling the address the name had at launch for the rest of the process lifetime.
    /// </summary>
    internal static int TtlSeconds { get; set; } = 60;

    private readonly record struct CacheEntry(IPAddress Address, DateTime ExpiresUtc);

    private static readonly AsyncSemaphore Lock = new(1);

    /// <summary>
    ///     Cache
    /// </summary>
    private static readonly Hashtable Cache = new();
    private static readonly Hashtable Cache6 = new();

    public static async Task<IPAddress?> LookupAsync(string hostname, AddressFamily inet = AddressFamily.Unspecified, int timeout = 3000)
    {
        using var _ = await Lock.EnterAsync();
        try
        {
            var hit = inet switch
            {
                AddressFamily.Unspecified => Cache[hostname] ?? Cache6[hostname],
                AddressFamily.InterNetwork => Cache[hostname],
                AddressFamily.InterNetworkV6 => Cache6[hostname],
                _ => throw new ArgumentOutOfRangeException()
            };

            if (hit is CacheEntry entry && entry.ExpiresUtc > DateTime.UtcNow)
                return entry.Address;

            return await LookupNoCacheAsync(hostname, inet, timeout);
        }
        catch (Exception e)
        {
            Log.Verbose(e, "Lookup hostname {Hostname} failed", hostname);
            return null;
        }
    }

    private static async Task<IPAddress?> LookupNoCacheAsync(string hostname, AddressFamily inet = AddressFamily.Unspecified, int timeout = 3000)
    {
        using var task = Dns.GetHostAddressesAsync(hostname);
        using var resTask = await Task.WhenAny(task, Task.Delay(timeout));

        if (resTask == task)
        {
            var addresses = await task;

            var result = addresses.FirstOrDefault(i => inet == AddressFamily.Unspecified || inet == i.AddressFamily);
            if (result == null)
                return null;

            switch (result.AddressFamily)
            {
                case AddressFamily.InterNetwork:
                    Cache[hostname] = new CacheEntry(result, DateTime.UtcNow.AddSeconds(TtlSeconds));
                    break;
                case AddressFamily.InterNetworkV6:
                    Cache6[hostname] = new CacheEntry(result, DateTime.UtcNow.AddSeconds(TtlSeconds));
                    break;
                default:
                    throw new ArgumentOutOfRangeException();
            }

            return result;
        }

        return null;
    }

    /// <summary>
    ///     Place an answer in the cache with its own expiry, so tests do not have to wait a minute
    /// </summary>
    internal static void SeedCache(string hostname, IPAddress address, DateTime expiresUtc)
    {
        if (address.AddressFamily == AddressFamily.InterNetworkV6)
            Cache6[hostname] = new CacheEntry(address, expiresUtc);
        else
            Cache[hostname] = new CacheEntry(address, expiresUtc);
    }
    public static void ClearCache()
    {
        Cache.Clear();
        Cache6.Clear();
    }

    public static string AppendPort(string host, ushort port = 53)
    {
        if (!host.Contains(':'))
            return host + $":{port}";

        return host;
    }
}