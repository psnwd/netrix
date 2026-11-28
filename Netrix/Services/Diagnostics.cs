using System.Diagnostics;
using System.Net.Sockets;
using Netrix.Controllers;
using Netrix.Models;
using Netrix.Utils;

namespace Netrix.Services;

/// <summary>
///     The checks a user needs when "the tunnel is up but nothing loads": whether names resolve, whether the
///     blocker answers, whether the server takes a connection and whether a real HTTPS request gets through.
///     Each check reports its own duration, so the slow layer is visible instead of guessed from the log.
/// </summary>
public static class Diagnostics
{
    public sealed record Result(string Name, bool Ok, string Detail);

    private const string ProbeHost = "www.gstatic.com";

    /// <summary>
    ///     Endpoint used for a plain HTTPS round trip: small, no auth, no cache
    /// </summary>
    private const string ProbeUrl = "https://api.github.com/zen";

    public static async Task<IReadOnlyList<Result>> RunAsync()
    {
        var results = new List<Result>();
        var server = MainController.Server ?? Global.Settings.Server.FirstOrDefault();

        results.Add(await CheckAsync("DNS lookup", async () =>
        {
            var address = await DnsUtils.LookupAsync(ProbeHost, timeout: 5000);
            return address == null
                ? (false, $"{ProbeHost} did not resolve")
                : (true, $"{ProbeHost} -> {address}");
        }));

        results.Add(await CheckAsync("Ad blocker (DNS)", async () =>
        {
            // a blocked name must answer nothing; a name that resolves means the list is not in effect
            var blocked = await DnsUtils.LookupAsync("doubleclick.net", timeout: 5000);
            var enabled = AdBlockService.Config.Enabled && AdBlockService.Config.BlockDns;
            if (!enabled)
                return (true, "off in the ad blocker settings");

            return blocked != null
                ? (false, $"doubleclick.net still resolves to {blocked}")
                : (true, $"doubleclick.net is blocked, {AdBlockService.Config.LastRuleCount:N0} rules");
        }));

        results.Add(await CheckAsync("Server connection", async () =>
        {
            if (server == null)
                return (false, "no server selected");

            var address = await DnsUtils.LookupAsync(server.Hostname, timeout: 5000);
            if (address == null)
                return (false, $"{server.Hostname} did not resolve");

            using var client = new TcpClient();
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            try
            {
                await client.ConnectAsync(address, (int)server.Port, cts.Token);
                return (true, $"{server.Hostname}:{server.Port} accepted a connection");
            }
            catch (Exception e)
            {
                return (false, $"{server.Hostname}:{server.Port} refused: {e.Message}");
            }
        }));

        results.Add(await CheckAsync("HTTPS through Netrix", async () =>
        {
            // no proxy argument: this rides the system route and DNS, which is what the tunnel should carry
            var (status, _) = await WebUtil.DownloadStringAsync(WebUtil.CreateRequest(ProbeUrl, 15000));
            return status == System.Net.HttpStatusCode.OK
                ? (true, $"{ProbeUrl} answered {(int)status}")
                : (false, $"{ProbeUrl} answered {(int)status}");
        }));

        return results;
    }

    private static async Task<Result> CheckAsync(string name, Func<Task<(bool Ok, string Detail)>> check)
    {
        var timer = Stopwatch.StartNew();
        try
        {
            var (ok, detail) = await check();
            timer.Stop();
            var result = new Result(name, ok, $"{detail} ({timer.ElapsedMilliseconds} ms)");
            Log.Information("Diagnostics {Name}: {Ok} {Detail}", name, ok ? "OK" : "FAILED", result.Detail);
            return result;
        }
        catch (Exception e)
        {
            timer.Stop();
            var result = new Result(name, false, $"{e.Message} ({timer.ElapsedMilliseconds} ms)");
            Log.Warning(e, "Diagnostics {Name} failed", name);
            return result;
        }
    }

    public static string Format(IReadOnlyList<Result> results)
    {
        var lines = new List<string>();
        foreach (var result in results)
            lines.Add($"{(result.Ok ? "OK  " : "FAIL")}  {result.Name}: {result.Detail}");

        return string.Join(Environment.NewLine, lines);
    }
}
