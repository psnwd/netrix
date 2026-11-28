using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using Netrix.Controllers;
using Netrix.Models;
using Netrix.Utils;

namespace Netrix.Services;

/// <summary>
///     Round trip, jitter and loss of the current path. Games feel jitter and loss long before they feel the
///     average round trip, so the gaming window reports all three.
/// </summary>
public sealed record PathSample(int Min, int Average, int Jitter, int LossPercent, int Attempts, bool Ok);

/// <summary>
///     Everything the gaming window and the background helpers need: path sampling, the latency history, the
///     watchdog, the kill switch and the "start my profile when the game starts" watcher.
/// </summary>
public static class GamingService
{
    /// <summary>
    ///     Probes are numeric and outside the ad blocker's reach on purpose: a DNS outage must show up as the
    ///     tunnel failing, not as packet loss.
    /// </summary>
    private static readonly (string Host, int Port)[] Probes = { ("1.1.1.1", 443), ("9.9.9.9", 443) };

    private const int HistoryLength = 20;

    private static readonly object HistoryLock = new();
    private static readonly Dictionary<string, Queue<int>> History = new();

    private static CancellationTokenSource? _watchdog;
    private static CancellationTokenSource? _autoProfile;
    private static int _watchdogFailures;
    private static string? _autoStartedProfile;

    private static GamingConfig Config => Global.Settings.Gaming;

    #region Path quality

    /// <summary>
    ///     Connect a few times through whatever route is current (the tunnel while it runs) and summarise.
    /// </summary>
    public static async Task<PathSample> MeasureAsync(int attempts = 10, CancellationToken token = default)
    {
        var rtts = new List<int>(attempts);

        for (var i = 0; i < attempts && !token.IsCancellationRequested; i++)
        {
            var probe = Probes[i % Probes.Length];
            var rtt = await ProbeAsync(probe.Host, probe.Port, 1500, token);
            if (rtt >= 0)
                rtts.Add(rtt);
        }

        return Summarize(rtts, attempts);
    }

    /// <summary>
    ///     Mean absolute difference between consecutive samples: the number players call jitter
    /// </summary>
    internal static PathSample Summarize(IReadOnlyList<int> rtts, int attempts)
    {
        if (rtts.Count == 0)
            return new PathSample(0, 0, 0, attempts == 0 ? 0 : 100, attempts, false);

        var jitter = 0;
        if (rtts.Count > 1)
        {
            var differences = 0;
            for (var i = 1; i < rtts.Count; i++)
                differences += Math.Abs(rtts[i] - rtts[i - 1]);

            jitter = (int)Math.Round((double)differences / (rtts.Count - 1));
        }

        var loss = attempts == 0 ? 0 : (int)Math.Round(100.0 * (attempts - rtts.Count) / attempts);
        return new PathSample(rtts.Min(), (int)Math.Round(rtts.Average()), jitter, loss, attempts, true);
    }

    private static async Task<int> ProbeAsync(string host, int port, int timeout, CancellationToken token)
    {
        var timer = Stopwatch.StartNew();
        try
        {
            using var client = new TcpClient();
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(token);
            cts.CancelAfter(timeout);
            await client.ConnectAsync(IPAddress.Parse(host), port, cts.Token);
            timer.Stop();
            return (int)timer.ElapsedMilliseconds;
        }
        catch (Exception)
        {
            return -1;
        }
    }

    #endregion

    #region History and regions

    private static string KeyOf(Server server)
    {
        return $"{server.Remark}|{server.Hostname}:{server.Port}";
    }

    public static IReadOnlyList<int> HistoryOf(Server server)
    {
        lock (HistoryLock)
        {
            return History.TryGetValue(KeyOf(server), out var samples) ? samples.ToArray() : Array.Empty<int>();
        }
    }

    private static void Remember(Server server, PathSample sample)
    {
        if (!sample.Ok)
            return;

        lock (HistoryLock)
        {
            if (!History.TryGetValue(KeyOf(server), out var samples))
                History[KeyOf(server)] = samples = new Queue<int>();

            samples.Enqueue(sample.Average);
            while (samples.Count > HistoryLength)
                samples.Dequeue();
        }
    }

    /// <summary>
    ///     Measure one server and keep the sample in its history
    /// </summary>
    public static async Task<PathSample> MeasureAsync(Server server, int attempts = 10, CancellationToken token = default)
    {
        var sample = await MeasureAsync(attempts, token);
        Remember(server, sample);
        return sample;
    }

    /// <summary>
    ///     Country of the server host, from the bundled GeoLite2 database
    /// </summary>
    public static async Task<string> CountryAsync(Server server)
    {
        try
        {
            return await Utils.Utils.GetCityCodeAsync(server.Hostname);
        }
        catch (Exception)
        {
            return "?";
        }
    }

    /// <summary>
    ///     Sparkline of the recorded samples, one character per sample
    /// </summary>
    public static string Sparkline(IEnumerable<int> samples)
    {
        const string blocks = "▁▂▃▄▅▆▇█";

        var values = samples.ToArray();
        if (values.Length == 0)
            return string.Empty;

        var min = values.Min();
        var max = values.Max();
        var range = max - min;

        return string.Concat(values.Select(value =>
            blocks[range == 0 ? 0 : Math.Clamp((value - min) * (blocks.Length - 1) / range, 0, blocks.Length - 1)]));
    }

    /// <summary>
    ///     Server with the lowest score: measured round trip first, then the delay test's number
    /// </summary>
    public static Server? PickBest(IEnumerable<Server> servers, Func<Server, double>? score = null)
    {
        var scoring = score ?? DefaultScore;

        return servers
            .Select(server => (server, value: scoring(server)))
            .Where(pair => pair.value < double.MaxValue)
            .OrderBy(pair => pair.value)
            .Select(pair => pair.server)
            .FirstOrDefault();
    }

    private static double DefaultScore(Server server)
    {
        var history = HistoryOf(server);
        return history.Count > 0 ? history.Average() : server.Delay >= 0 ? server.Delay : double.MaxValue;
    }

    #endregion

    #region Tunnel hooks

    public static void OnTunnelStarted()
    {
        if (Config.KillSwitch)
            KillSwitch.Engage();

        if (Config.Watchdog)
            StartWatchdog();
    }

    public static void OnTunnelStopped()
    {
        StopWatchdog();

        if (KillSwitch.IsEngaged)
            KillSwitch.Disengage();
    }

    /// <summary>
    ///     Re-apply the settings that live outside the dialog: the auto profile watcher.
    /// </summary>
    public static void Apply()
    {
        StopAutoProfile();
        if (Config.AutoProfile)
        {
            var cts = new CancellationTokenSource();
            _autoProfile = cts;
            _ = AutoProfileLoopAsync(cts.Token);
        }
    }

    #endregion

    #region Watchdog

    private static void StartWatchdog()
    {
        StopWatchdog();
        _watchdogFailures = 0;

        var cts = new CancellationTokenSource();
        _watchdog = cts;
        _ = WatchdogLoopAsync(cts.Token);
    }

    private static void StopWatchdog()
    {
        // cancel only: the loop may still be inside its delay, and disposing the source under it would throw
        _watchdog?.Cancel();
        _watchdog = null;
        _watchdogFailures = 0;
    }

    private static async Task WatchdogLoopAsync(CancellationToken token)
    {
        try
        {
            while (!token.IsCancellationRequested)
            {
                await Task.Delay(TimeSpan.FromSeconds(Config.WatchdogIntervalSeconds), token);

                var server = MainController.Server;
                if (server == null)
                    return;

                if (await ReachableAsync(server, token))
                {
                    _watchdogFailures = 0;
                    continue;
                }

                _watchdogFailures++;
                Log.Warning("Watchdog: {Host}:{Port} did not answer ({Failures}/2)", server.Hostname, server.Port,
                    _watchdogFailures);

                if (_watchdogFailures < 2)
                    continue;

                _watchdogFailures = 0;
                Global.MainForm.RestartTunnelFromWatchdog();
            }
        }
        catch (OperationCanceledException)
        {
            // stopping
        }
        catch (Exception e)
        {
            Log.Error(e, "Watchdog stopped");
        }
    }

    private static async Task<bool> ReachableAsync(Server server, CancellationToken token)
    {
        var address = await DnsUtils.LookupAsync(server.Hostname, timeout: 5000);
        if (address == null)
            return false;

        try
        {
            using var client = new TcpClient();
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(token);
            cts.CancelAfter(TimeSpan.FromSeconds(5));
            await client.ConnectAsync(address, server.Port, cts.Token);
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    #endregion

    #region Auto profile

    private static void StopAutoProfile()
    {
        // same as the watchdog: cancel, do not dispose, the loop may still be running
        _autoProfile?.Cancel();
        _autoProfile = null;
        _autoStartedProfile = null;
    }

    /// <summary>
    ///     First rule whose program is running, resolved against the configured profiles
    /// </summary>
    internal static Profile? MatchProfile(IEnumerable<GamingRule> rules, IEnumerable<string> runningProcesses,
        IEnumerable<Profile> profiles)
    {
        var running = new HashSet<string>(runningProcesses, StringComparer.OrdinalIgnoreCase);

        foreach (var rule in rules)
        {
            var process = Path.GetFileName(rule.Process.Trim());
            if (process.Length == 0 || !running.Contains(process))
                continue;

            var profile = profiles.FirstOrDefault(p =>
                string.Equals(p.ProfileName, rule.Profile, StringComparison.OrdinalIgnoreCase));
            if (profile != null)
                return profile;
        }

        return null;
    }

    private static async Task AutoProfileLoopAsync(CancellationToken token)
    {
        try
        {
            while (!token.IsCancellationRequested)
            {
                await Task.Delay(TimeSpan.FromSeconds(2), token);

                if (!Config.AutoProfile)
                    return;

                var running = Process.GetProcesses().Select(p => p.ProcessName + ".exe").ToArray();
                var profile = MatchProfile(Config.AutoProfileRules, running, Global.Settings.Profiles);

                var tunnelUp = MainController.ModeController != null || MainController.ServerController != null;

                if (profile == null)
                {
                    if (_autoStartedProfile != null && tunnelUp)
                    {
                        Log.Information("Auto profile: the game exited, stopping");
                        _autoStartedProfile = null;
                        Global.MainForm.StopTunnelFromAutoProfile();
                    }

                    continue;
                }

                if (tunnelUp || _autoStartedProfile != null)
                    continue;

                Log.Information("Auto profile: starting {Profile}", profile.ProfileName);
                _autoStartedProfile = profile.ProfileName;
                Global.MainForm.StartProfileFromAutoProfile(profile);
            }
        }
        catch (OperationCanceledException)
        {
            // disabled or closing
        }
        catch (Exception e)
        {
            Log.Error(e, "Auto profile watcher stopped");
        }
    }

    #endregion
}
