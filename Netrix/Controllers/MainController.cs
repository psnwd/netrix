using System.Diagnostics;
using System.Net;
using Microsoft.VisualStudio.Threading;
using Netrix.Interfaces;
using Netrix.Models;
using Netrix.Models.Modes;
using Netrix.Servers;
using Netrix.Services;
using Netrix.Utils;

namespace Netrix.Controllers;

public static class MainController
{
    public static Socks5Server? Socks5Server { get; private set; }

    public static Server? Server { get; private set; }

    public static Mode? Mode { get; private set; }

    public static IServerController? ServerController { get; private set; }

    public static IModeController? ModeController { get; private set; }

    private static readonly AsyncSemaphore Lock = new(1);

    public static async Task StartAsync(Server server, Mode mode)
    {
        using var releaser = await Lock.EnterAsync();

        Log.Information("Start MainController: {Server} {Mode}", $"{server.Type}", $"[{(int)mode.Type}]{mode.i18NRemark}");

        var sw = Stopwatch.StartNew();
        void Lap(string step) => Log.Information("Start step {Step}: {Ms} ms since click", step, sw.ElapsedMilliseconds);

        if (await LookupServerAsync(server.Hostname) == null)
            throw new MessageException(i18N.Translate("Lookup Server hostname failed"));
        Lap("server DNS lookup");

        // TODO Disable NAT Type Test setting
        // cache STUN Server ip to prevent "Wrong STUN Server"
        DnsUtils.LookupAsync(Global.Settings.STUN_Server).Forget();

        Server = server;
        Mode = mode;

        // Neither step is needed for the tunnel to carry traffic, and both can block for minutes on a sick machine:
        // the firewall library re-reads every rule through COM (1368 rules here took 160 s), and a DNS flush with
        // an oversized hosts file froze every lookup on the machine for 32 s. Run them in the background, with
        // their own timing, instead of holding up the start.
        RunBackground("firewall rules", Firewall.AddNetrixFwRules);
        Lap("background setup started");

        try
        {
            ModeController = ModeService.GetModeControllerByType(mode.Type, out var modePort, out var portName);

            if (modePort != null)
                TryReleaseTcpPort((ushort)modePort, portName);

            if (Server is Socks5Server socks5 && (!socks5.Auth() || ModeController.Features.HasFlag(ModeFeature.SupportSocks5Auth)) &&
                AdBlockService.ProxyBlockDomains().Count == 0)
            {
                Socks5Server = socks5;
            }
            else
            {
                // Start Server Controller to get a local socks5 server
                Log.Debug("Server Information: {Data}", $"{server.Type} {server.MaskedData()}");

                ServerController = new V2rayController();
                Global.MainForm.StatusText(i18N.TranslateFormat("Starting {0}", ServerController.Name));

                TryReleaseTcpPort(ServerController.Socks5LocalPort(), "Socks5");
                Socks5Server = await ServerController.StartAsync(server);
                Lap("server controller started");

                StatusPortInfoText.Socks5Port = Socks5Server.Port;
                StatusPortInfoText.UpdateShareLan();
            }

            // Start Mode Controller
            Global.MainForm.StatusText(i18N.TranslateFormat("Starting {0}", ModeController.Name));

            await ModeController.StartAsync(Socks5Server, mode);
            Lap("mode controller started");

            // the tunnel is up: the gaming helpers that only make sense while it runs start now
            GamingService.OnTunnelStarted();
        }
        catch (Exception e)
        {
            releaser.Dispose();
            await StopAsync();

            switch (e)
            {
                case DllNotFoundException:
                case FileNotFoundException:
                    throw new Exception(e.Message + "\n\n" + i18N.Translate("Missing File or runtime components"));
                case MessageException:
                    throw;
                default:
                    Log.Error(e, "Unhandled Exception When Start MainController");
                    Utils.Utils.Open(Constants.LogFile);
                    throw new MessageException($"{i18N.Translate("Unhandled Exception")}\n{e.Message}");
            }
        }
    }

    /// <summary>
    ///     The server hostname is often a dynamic DNS name whose first lookup is slow while the resolver goes upstream
    ///     (66 s was observed), and a single 3 s attempt just aborts the whole start. A timed out
    ///     <c>GetHostAddressesAsync</c> keeps running and fills the system cache, so the short retries that follow it
    ///     usually answer at once.
    /// </summary>
    private static async Task<IPAddress?> LookupServerAsync(string hostname)
    {
        // first attempt generous (covers a slow upstream), then cheap retries against the now warm cache
        int[] timeouts = [20_000, 5_000, 5_000];

        for (var attempt = 0; attempt < timeouts.Length; attempt++)
        {
            if (await DnsUtils.LookupAsync(hostname, timeout: timeouts[attempt]) is { } address)
                return address;

            if (attempt < timeouts.Length - 1)
            {
                Log.Warning("Lookup of server hostname {Hostname} timed out after {Ms} ms, retrying", hostname, timeouts[attempt]);
                await Task.Delay(1000);
            }
        }

        Log.Error("Server hostname {Hostname} could not be resolved", hostname);
        return null;
    }

    /// <summary>
    ///     Fire and forget with its own duration in the log: a start must not wait for it, but a slow one has to be
    ///     visible instead of silently swallowing the time.
    /// </summary>
    private static void RunBackground(string name, Action action)
    {
        Task.Run(() =>
        {
            var sw = Stopwatch.StartNew();
            try
            {
                action();
                Log.Information("Background step {Step}: {Ms} ms", name, sw.ElapsedMilliseconds);
            }
            catch (Exception e)
            {
                Log.Warning(e, "Background step {Step} failed after {Ms} ms", name, sw.ElapsedMilliseconds);
            }
        }).Forget();
    }

    public static async Task StopAsync()
    {
        if (Lock.CurrentCount == 0)
        {
            (await Lock.EnterAsync()).Dispose();
            if (ServerController == null && ModeController == null)
                // stopped
                return;

            // else begin stop
        }

        using var _ = await Lock.EnterAsync();

        if (ServerController == null && ModeController == null)
            return;

        Log.Information("Stop Main Controller");
        StatusPortInfoText.Reset();

        // each part stops on its own: a part that throws or hangs (lost network, dead helper process) must not keep the app in "Stopping"
        await Task.WhenAll(StopPartAsync("server controller", () => ServerController?.StopAsync()),
            StopPartAsync("mode controller", () => ModeController?.StopAsync()));

        ServerController = null;
        ModeController = null;

        GamingService.OnTunnelStopped();
    }

    private static readonly TimeSpan StopTimeout = TimeSpan.FromSeconds(15);

    private static async Task StopPartAsync(string name, Func<Task?> stop)
    {
        try
        {
            // stop() itself may throw before it returns a task
            if (stop() is { } task)
                await task.WaitAsync(StopTimeout);
        }
        catch (TimeoutException)
        {
            Log.Warning("The {Name} did not stop within {Seconds} s, continuing", name, StopTimeout.TotalSeconds);
        }
        catch (Exception e)
        {
            Log.Error(e, "Stopping the {Name} failed", name);
        }
    }

    public static void PortCheck(ushort port, string portName, PortType portType = PortType.Both)
    {
        try
        {
            PortHelper.CheckPort(port, portType);
        }
        catch (PortInUseException)
        {
            throw new MessageException(i18N.TranslateFormat("The {0} port is in use.", $"{portName} ({port})"));
        }
        catch (PortReservedException)
        {
            throw new MessageException(i18N.TranslateFormat("The {0} port is reserved by system.", $"{portName} ({port})"));
        }
    }

    public static void TryReleaseTcpPort(ushort port, string portName)
    {
        foreach (var p in PortHelper.GetProcessByUsedTcpPort(port))
        {
            var fileName = p.MainModule?.FileName;
            if (fileName == null)
                continue;

            if (fileName.StartsWith(Global.NetrixDir))
            {
                p.Kill();
                p.WaitForExit();
            }
            else
            {
                throw new MessageException(i18N.TranslateFormat("The {0} port is used by {1}.", $"{portName} ({port})", $"({p.Id}){fileName}"));
            }
        }

        PortCheck(port, portName, PortType.TCP);
    }

    public static Task<NatTypeTestResult> DiscoveryNatTypeAsync(CancellationToken ctx = default)
    {
        Debug.Assert(Socks5Server != null, nameof(Socks5Server) + " != null");
        return Socks5ServerTestUtils.DiscoveryNatTypeAsync(Socks5Server, ctx);
    }

    public static Task<int?> HttpConnectAsync(CancellationToken ctx = default)
    {
        Debug.Assert(Socks5Server != null, nameof(Socks5Server) + " != null");
        try
        {
            return Socks5ServerTestUtils.HttpConnectAsync(Socks5Server, ctx);
        }
        catch (OperationCanceledException)
        {
            // ignored
        }
        catch (Exception e)
        {
            Log.Warning(e, "Unhandled Socks5ServerTestUtils.HttpConnectAsync Exception");
        }

        return Task.FromResult<int?>(null);
    }
}