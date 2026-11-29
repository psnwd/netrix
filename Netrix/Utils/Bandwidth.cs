using System.Diagnostics;
using Microsoft.Diagnostics.Tracing.Parsers;
using Microsoft.Diagnostics.Tracing.Session;
using Microsoft.VisualStudio.Threading;
using Netrix.Controllers;
using Netrix.Enums;

namespace Netrix.Utils;

public static class Bandwidth
{
    public static ulong received;
    public static ulong sent;
    public static TraceEventSession? tSession;

    /// <summary>
    ///     Bumped on every start and stop. A counter loop checks it, so a start that follows a stop within the
    ///     one-second sleep cannot leave the previous loop (and its ETW session) running.
    /// </summary>
    private static int _generation;

    private static readonly string[] Suffix = { "B", "KiB", "MiB", "GiB", "TiB", "PiB", "EiB" };

    /// <summary>
    ///     Format a traffic amount
    /// </summary>
    /// <param name="d"></param>
    /// <returns>Traffic string with unit</returns>
    public static string Compute(ulong d)
    {
        const double step = 1024.00;

        byte level = 0;
        double size = d;

        while (size >= step && level < Suffix.Length - 1)
        {
            level++;
            size /= step;
        }

        return $@"{size:0.##} {Suffix[level]}";
    }

    /// <summary>
    ///     Count traffic until the tunnel stops. Each mode reads the counters that see its own traffic: the tunnel
    ///     (TUN, including the devices of a shared Wi-Fi hotspot), pcap2socks (Share) or an ETW trace of the helper
    ///     processes that carry the proxied connections.
    /// </summary>
    public static void NetTraffic()
    {
        if (!Flags.IsWindows10Upper)
            return;

        var generation = Interlocked.Increment(ref _generation);
        bool Running() => Volatile.Read(ref _generation) == generation && Global.MainForm.State == State.Started;

        switch (MainController.ModeController)
        {
            case TUNController:
                // tun2socks counts what really crossed the tunnel (no ETW trace, no PID filter)
                Global.MainForm.BandwidthState(true);

                (ulong Download, ulong Upload)? hotspotLast = null;
                ulong hotspotDownload = 0;
                ulong hotspotUpload = 0;

                while (Running())
                {
                    Thread.Sleep(1000);
                    if (!Running())
                        return;

                    Global.MainForm.OnBandwidthUpdated(Interops.tun2socks.tun_getDL(), Interops.tun2socks.tun_getUP());

                    // Devices on the hotspot are counted from its access point adapter: Windows' sharing service
                    // forwards their traffic, which does not always cross the tunnel with them. Deltas are added up
                    // so the value stays monotonic when the access point is restarted and its counters begin at zero.
                    if (HotspotSharing.Traffic() is { } hotspot)
                    {
                        if (hotspotLast is { } previous)
                        {
                            if (hotspot.Download >= previous.Download)
                                hotspotDownload += hotspot.Download - previous.Download;

                            if (hotspot.Upload >= previous.Upload)
                                hotspotUpload += hotspot.Upload - previous.Upload;
                        }

                        hotspotLast = hotspot;
                        Global.MainForm.OnHotspotBandwidthUpdated(hotspotDownload, hotspotUpload);
                    }
                    else
                    {
                        // the access point went away; the total of this run stays as it is
                        hotspotLast = null;
                    }
                }

                return;
            case PcapController pcap:
                // Share mode: devices reach the proxy through pcap2socks. Its own sockets are the proxied
                // connections to the local SOCKS5 server, which is loopback traffic ETW never reports (and it is
                // plain pcap frames, not kernel TCP/IP events), so the helper reports its counters instead.
                Global.MainForm.BandwidthState(true);

                while (Running())
                {
                    Thread.Sleep(1000);
                    if (!Running())
                        return;

                    if (pcap.Traffic is { } traffic)
                        Global.MainForm.OnBandwidthUpdated(traffic.Download, traffic.Upload);
                }

                return;
        }

        var counterLock = new object();

        var processes = new List<Process>();
        switch (MainController.ServerController)
        {
            case null:
                break;
            case Guard guard:
                processes.Add(guard.Instance);
                break;
        }

        if (!processes.Any())
            switch (MainController.ModeController)
            {
                case null:
                    break;
                case NFController or TUNController:
                    processes.Add(Process.GetCurrentProcess());
                    break;
                case Guard guard:
                    processes.Add(guard.Instance);
                    break;
            }

        var pidHastSet = processes.Select(instance => instance.Id).ToHashSet();

        Log.Information("Net traffic processes: {Processes}", string.Join(',', processes.Select(v => $"({v.Id}){v.ProcessName}")));

        received = 0;
        sent = 0;

        if (!processes.Any())
            return;

        Global.MainForm.BandwidthState(true);

        Task.Run(() =>
            {
                var session = new TraceEventSession("KernelAndClrEventsSession");

                // a Stop that arrives while this thread was still starting must not leave the session behind:
                // the next start would find its name taken and stop counting
                if (Volatile.Read(ref _generation) != generation)
                {
                    session.Dispose();
                    return;
                }

                tSession = session;
                session.EnableKernelProvider(KernelTraceEventParser.Keywords.NetworkTCPIP);

                session.Source.Kernel.TcpIpRecv += data =>
                {
                    if (pidHastSet.Contains(data.ProcessID))
                        lock (counterLock)
                            received += (ulong)data.size;

                    // Debug.WriteLine($"TcpIpRecv: {ToByteSize(data.size)}");
                };

                session.Source.Kernel.TcpIpSend += data =>
                {
                    if (pidHastSet.Contains(data.ProcessID))
                        lock (counterLock)
                            sent += (ulong)data.size;
                };

                session.Source.Kernel.UdpIpRecv += data =>
                {
                    if (pidHastSet.Contains(data.ProcessID))
                        lock (counterLock)
                            received += (ulong)data.size;

                    // Debug.WriteLine($"UdpIpRecv: {ToByteSize(data.size)}");
                };

                session.Source.Kernel.UdpIpSend += data =>
                {
                    if (pidHastSet.Contains(data.ProcessID))
                        lock (counterLock)
                            sent += (ulong)data.size;
                };

                session.Source.Process();
            })
            .Forget();

        while (Running())
        {
            Thread.Sleep(1000);
            if (!Running())
                return;

            lock (counterLock)
                Global.MainForm.OnBandwidthUpdated(received, sent);
        }
    }

    public static void Stop()
    {
        Interlocked.Increment(ref _generation);

        tSession?.Dispose();
        tSession = null;
        received = 0;
        sent = 0;
    }
}
