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
    private static int _restarts;
    private static string? _autoStartedProfile;

    private static GamingConfig Config => Global.Settings.Gaming;

    #region Path quality

    /// <summary>
    ///     Connect a few times through whatever route is current (the tunnel while it runs) and summarise.
    ///     The target is chosen once per run: mixing two hosts would count the difference between them as
    ///     jitter, and a host that is blocked on this network would look like packet loss.
    /// </summary>
    public static async Task<PathSample> MeasureAsync(int attempts = 10, CancellationToken token = default)
    {
        var (host, port) = await ChooseTargetAsync(token);
        var rtts = new List<int>(attempts);

        for (var i = 0; i < attempts && !token.IsCancellationRequested; i++)
        {
            var rtt = await ProbeAsync(host, port, 1500, token);
            if (rtt >= 0)
                rtts.Add(rtt);
        }

        return Summarize(rtts, attempts);
    }

    private static async Task<(string Host, int Port)> ChooseTargetAsync(CancellationToken token)
    {
        foreach (var probe in Probes)
            if (await ProbeAsync(probe.Host, probe.Port, 1500, token) >= 0)
                return probe;

        return Probes[0];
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
        {
            if (KillSwitchSkipReason is { } reason)
                Log.Warning("Kill switch not engaged: {Reason}", reason);
            else
                KillSwitch.Engage();
        }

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
    ///     Why the kill switch cannot be used with the current settings, empty when it can. The hotspot is the
    ///     one conflict: forwarded device traffic is sent by a system service, which a program scoped allow
    ///     list would have to open up completely.
    /// </summary>
    public static string? KillSwitchSkipReason
    {
        get
        {
            if (!Global.Settings.ShareOverHotspot)
                return null;

            return i18N.Translate("the hotspot forwards device traffic as a system service, which the kill switch cannot allow without opening every service");
        }
    }

    /// <summary>
    ///     Re-apply the settings that live outside the dialog. Saving the dialog while the tunnel runs has to
    ///     reconcile the kill switch and the watchdog with the new switches, not just the auto profile watcher:
    ///     otherwise unticking the kill switch left outbound blocked until the next Stop.
    /// </summary>
    public static void Apply()
    {
        var tunnelUp = IsTunnelUp();

        if (Config.KillSwitch && tunnelUp)
        {
            if (KillSwitchSkipReason is { } reason)
                Log.Warning("Kill switch not engaged: {Reason}", reason);
            else
                KillSwitch.Engage();
        }
        else if (KillSwitch.IsEngaged)
        {
            KillSwitch.Disengage();
        }

        if (Config.Watchdog && tunnelUp)
            StartWatchdog();
        else
            StopWatchdog();

        // an MTU change can be applied to the running adapter instead of waiting for the next Start
        if (tunnelUp)
            _ = ApplyMtuAsync();

        StopAutoProfile();
        if (Config.AutoProfile)
        {
            var cts = new CancellationTokenSource();
            _autoProfile = cts;
            _ = AutoProfileLoopAsync(cts.Token);
        }
    }

    internal static bool IsTunnelUp()
    {
        return MainController.ModeController != null || MainController.ServerController != null;
    }

    /// <summary>
    ///     Set the MTU on the adapter that is already running, so a change does not have to wait for a restart.
    ///     The adapter name is the one the TUN controller creates (see TUNController.interfaceName).
    /// </summary>
    public static async Task ApplyMtuAsync()
    {
        try
        {
            var mtu = Math.Clamp(Config.TunMtu, 1280, 1500).ToString();
            using var process = Process.Start(new ProcessStartInfo("netsh.exe",
                $"interface ipv4 set subinterface \"{TunAdapterName}\" mtu={mtu} store=active")
            {
                CreateNoWindow = true,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            });

            if (process == null)
                return;

            await process.WaitForExitAsync();
            Log.Information("Tunnel MTU set to {Mtu} on the running adapter (exit {Code})", mtu, process.ExitCode);
        }
        catch (Exception e)
        {
            Log.Warning(e, "Setting the MTU on the running adapter failed");
        }
    }

    private const string TunAdapterName = "netrix";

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
                // a server that stays down should not be hammered with a restart every interval
                var interval = _restarts >= 3
                    ? Math.Max(Config.WatchdogIntervalSeconds, 300)
                    : Config.WatchdogIntervalSeconds;

                await Task.Delay(TimeSpan.FromSeconds(interval), token);

                var server = MainController.Server;
                if (server == null)
                    return;

                if (await ReachableAsync(server, token))
                {
                    _watchdogFailures = 0;
                    _restarts = 0;
                    continue;
                }

                _watchdogFailures++;
                Log.Warning("Watchdog: {Host}:{Port} did not answer ({Failures}/2)", server.Hostname, server.Port,
                    _watchdogFailures);

                if (_watchdogFailures < 2)
                    continue;

                _watchdogFailures = 0;
                _restarts++;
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

                // only remember it once the profile really resolved; otherwise a rule pointing at a renamed
                // profile would set this flag and block every later attempt
                if (Global.MainForm.StartProfileFromAutoProfile(profile))
                    _autoStartedProfile = profile.ProfileName;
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
