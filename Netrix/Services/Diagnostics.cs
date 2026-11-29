using System.Diagnostics;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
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
    public sealed record Result(string Name, bool Ok, string Detail, long Milliseconds);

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
            var blocked = await DnsUtils.LookupAsync("doubleclick.net", timeout: 5000);
            var config = AdBlockService.Config;

            if (!config.Enabled || !config.BlockDns)
                // name the flag that is off: "off" alone left no way to tell which switch to look at
                return (true, $"not in effect (enabled={config.Enabled}, dns={config.BlockDns})");

            return blocked != null
                ? (false, $"doubleclick.net still resolves to {blocked}")
                : (true, $"doubleclick.net is blocked, {config.LastRuleCount:N0} rules");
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
            // no proxy argument and the system proxy bypassed: this rides the route and DNS of the tunnel,
            // which is what the apps should get, not whatever the WinINET proxy happens to be
            var (status, _) = await WebUtil.DownloadStringDirectAsync(WebUtil.CreateRequest(ProbeUrl, 15000));
            return status == System.Net.HttpStatusCode.OK
                ? (true, $"{ProbeUrl} answered {(int)status}")
                : (false, $"{ProbeUrl} answered {(int)status}");
        }));

        return results;
    }

    /// <summary>
    ///     Console entry point for <c>Netrix.exe --diagnostics</c>: prints the same four checks into the
    ///     caller's console and into <c>logging\diagnostics.txt</c>. Returns the process exit code.
    /// </summary>
    public static async Task<int> RunCliAsync(string logDirectory)
    {
        AttachToParentConsole();

        var results = await RunAsync();
        var text = Format(results);

        Console.WriteLine($"Netrix {UpdateChecker.Version} diagnostics, {DateTime.Now:g}");
        Console.WriteLine(text);

        var file = Path.Combine(logDirectory, "diagnostics.txt");
        try
        {
            Directory.CreateDirectory(logDirectory);
            File.WriteAllText(file, text, new UTF8Encoding(false));
            Console.WriteLine($"Saved to {file}");
        }
        catch (Exception e)
        {
            Console.WriteLine($"Could not write {file}: {e.Message}");
        }

        return results.All(result => result.Ok) ? 0 : 1;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool AttachConsole(int processId);

    /// <summary>
    ///     A WinExe has no console of its own; attach to the shell that started it so the text is visible.
    ///     When there is none (started from Explorer) the file is the only output.
    /// </summary>
    private static void AttachToParentConsole()
    {
        try
        {
            var attachedToParent = -1;
            if (!AttachConsole(attachedToParent))
                return;

            var stdout = Console.OpenStandardOutput();
            Console.SetOut(new StreamWriter(stdout) { AutoFlush = true });
        }
        catch (Exception)
        {
            // no console: the file still gets the result
        }
    }

    private static async Task<Result> CheckAsync(string name, Func<Task<(bool Ok, string Detail)>> check)
    {
        var timer = Stopwatch.StartNew();
        try
        {
            var (ok, detail) = await check();
            timer.Stop();
            var result = new Result(name, ok, detail, timer.ElapsedMilliseconds);
            Log.Information("Diagnostics {Name}: {Ok} {Detail} ({Ms} ms)", name, ok ? "OK" : "FAILED", detail,
                result.Milliseconds);
            return result;
        }
        catch (Exception e)
        {
            timer.Stop();
            var result = new Result(name, false, e.Message, timer.ElapsedMilliseconds);
            Log.Warning(e, "Diagnostics {Name} failed", name);
            return result;
        }
    }

    public static string Format(IReadOnlyList<Result> results)
    {
        var lines = new List<string>();
        foreach (var result in results)
            lines.Add($"{(result.Ok ? "OK  " : "FAIL")}  {result.Name}: {result.Detail} ({result.Milliseconds} ms)");

        return string.Join(Environment.NewLine, lines);
    }
}
