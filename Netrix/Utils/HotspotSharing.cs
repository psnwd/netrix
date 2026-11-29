using System.Net.NetworkInformation;
using System.Net.Sockets;
using Microsoft.Win32;
using Windows.Networking.Connectivity;
using Windows.Networking.NetworkOperators;

namespace Netrix.Utils;

/// <summary>
///     The Windows hotspot can only share a connection that the Settings page offers, and that list never
///     contains a Wintun adapter. Starting tethering from the tunnel's own connection profile does work, so
///     devices that join the hotspot are routed through the proxy instead of the physical adapter.
/// </summary>
public static class HotspotSharing
{
    private static NetworkOperatorTetheringManager? _manager;

    // a manager that is only used to ask whether tethering is on; set even when the user started the hotspot
    private static NetworkOperatorTetheringManager? _stateManager;

    // set while a start is wanted: the start takes a while, and Stop may arrive during it
    private static volatile bool _wanted;

    private const string IcsKey = @"SYSTEM\CurrentControlSet\Services\icssvc\Settings";

    // the public interface the settings page had selected before the tunnel took over, put back on stop
    private static byte[]? _previousPreference;

    /// <summary>
    ///     Tethering started from a connection profile still uses whatever the settings page had picked, so the
    ///     tunnel has to be written as the preferred public interface first. That value is the connection's GUID
    ///     in the byte order <see cref="Guid.ToByteArray" /> produces.
    /// </summary>
    private static void PreferAsPublicInterface(Guid adapterId)
    {
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(IcsKey, true);
            if (key == null)
            {
                Log.Warning("Hotspot: icssvc settings key not found");
                return;
            }

            _previousPreference ??= key.GetValue("PreferredPublicInterface") as byte[];
            key.SetValue("PreferredPublicInterface", adapterId.ToByteArray(), RegistryValueKind.Binary);
        }
        catch (Exception e)
        {
            Log.Warning(e, "Hotspot: could not set the public interface");
        }
    }

    /// <summary>
    ///     A Netrix that was killed leaves <c>PreferredPublicInterface</c> pointing at a Wintun adapter that no
    ///     longer exists, so the next hotspot start shares a dead interface and the devices lose their network.
    ///     Drop the value when the adapter it names is gone; Windows then falls back to what it would pick itself.
    /// </summary>
    public static void RecoverStalePreference()
    {
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(IcsKey, true);
            if (key?.GetValue("PreferredPublicInterface") is not byte[] { Length: 16 } bytes)
                return;

            var id = new Guid(bytes);
            var present = NetworkInterface.GetAllNetworkInterfaces()
                .Any(n => string.Equals(n.Id, id.ToString(), StringComparison.OrdinalIgnoreCase));
            if (present)
                return;

            key.DeleteValue("PreferredPublicInterface", false);
            Log.Warning("Hotspot: dropped a stale public interface preference ({Adapter})", id);
        }
        catch (Exception e)
        {
            Log.Debug(e, "Hotspot: stale public interface check failed");
        }
    }

    private static void RestorePublicInterface()
    {
        if (_previousPreference is not { Length: 16 })
            return;

        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(IcsKey, true);
            key?.SetValue("PreferredPublicInterface", _previousPreference, RegistryValueKind.Binary);
        }
        catch (Exception e)
        {
            Log.Warning(e, "Hotspot: could not restore the public interface");
        }
        finally
        {
            _previousPreference = null;
        }
    }

    /// <summary>
    ///     Start the hotspot for the tunnel adapter. The connection profile only shows up once Windows has
    ///     registered the adapter, so retry briefly after the tunnel is up. Callers do not wait for this:
    ///     Windows takes seconds to bring the access point up.
    /// </summary>
    public static async Task StartAsync(int interfaceIndex)
    {
        _wanted = true;

        for (var attempt = 0; attempt < 5; attempt++)
        {
            try
            {
                var adapterId = new Guid(NetworkInterfaceUtils.Get(interfaceIndex).Id);
                var profile = NetworkInformation.GetConnectionProfiles()
                    .FirstOrDefault(p => p.NetworkAdapter?.NetworkAdapterId == adapterId);
                if (profile == null)
                {
                    await Task.Delay(1000);
                    continue;
                }

                var manager = NetworkOperatorTetheringManager.CreateFromConnectionProfile(profile);
                _stateManager = manager;

                if (manager.TetheringOperationalState == TetheringOperationalState.On)
                {
                    Log.Information("Hotspot is already running");
                    return;
                }

                PreferAsPublicInterface(adapterId);

                // the WinRT projection of the tethering call can hand back an object that is not awaitable at
                // all (awaiting it throws a NullReferenceException from the awaiter), so go through a Task
                Task<NetworkOperatorTetheringOperationResult> start;
                try
                {
                    start = manager.StartTetheringAsync().AsTask();
                }
                catch (Exception e)
                {
                    Log.Warning(e, "Hotspot start failed: the tethering operation could not be created");
                    return;
                }

                var result = await start;
                if (result == null)
                {
                    Log.Warning("Hotspot start failed: no result from the tethering operation");
                    return;
                }

                if (result.Status != TetheringOperationStatus.Success)
                {
                    Log.Warning("Hotspot start failed: {Status} {Message}", result.Status, result.AdditionalErrorMessage);
                    return;
                }

                // the tunnel may have been stopped while Windows was starting the access point
                if (!_wanted)
                {
                    if (manager.StopTetheringAsync()?.AsTask() is { } stop)
                        await stop;
                    return;
                }

                _manager = manager;
                Log.Information("Hotspot started from the tunnel");
                return;
            }
            catch (Exception e)
            {
                Log.Warning(e, "Hotspot start failed");
                return;
            }
        }

        Log.Warning("Hotspot start skipped: the tunnel has no connection profile yet");
    }

    /// <summary>
    ///     Bytes of the devices on the hotspot, read from the virtual access point adapter: what was sent to them is
    ///     their download, what they sent is their upload. Null when tethering is off or no access point adapter is
    ///     up. These counters are used because the forwarded traffic is sent by Windows' sharing service and may not
    ///     cross the tunnel, so the tunnel counters alone do not always show it.
    /// </summary>
    public static (ulong Download, ulong Upload)? Traffic()
    {
        try
        {
            // The access point adapter stays up when the hotspot is off, so ask the service whether it is on
            if (_stateManager?.TetheringOperationalState != TetheringOperationalState.On)
                return null;
        }
        catch (Exception e)
        {
            Log.Debug(e, "Hotspot: the tethering state could not be read");
            return null;
        }

        ulong download = 0;
        ulong upload = 0;
        var found = false;

        foreach (var adapter in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (!IsAccessPoint(adapter))
                continue;

            try
            {
                var statistics = adapter.GetIPv4Statistics();
                download += (ulong)statistics.BytesSent;
                upload += (ulong)statistics.BytesReceived;
                found = true;
            }
            catch (NetworkInformationException e)
            {
                Log.Debug(e, "Hotspot: reading the traffic of {Adapter} failed", adapter.Name);
            }
        }

        return found ? (download, upload) : null;
    }

    private static bool IsAccessPoint(NetworkInterface adapter)
    {
        if (adapter.OperationalStatus != OperationalStatus.Up || adapter.NetworkInterfaceType != NetworkInterfaceType.Wireless80211)
            return false;

        try
        {
            var properties = adapter.GetIPProperties();

            // The filter interfaces Windows lists for every adapter ("...-WFP Native MAC Layer ...", "...-QoS Packet
            // Scheduler...") repeat the same description and counters but have no address: only the real adapter counts
            if (!properties.UnicastAddresses.Any(a => a.Address.AddressFamily == AddressFamily.InterNetwork))
                return false;

            // Windows Mobile hotspot runs on "Microsoft Wi-Fi Direct Virtual Adapter" (and "#2")
            if (adapter.Description.Contains("Wi-Fi Direct", StringComparison.OrdinalIgnoreCase) ||
                adapter.Description.Contains("Hosted Network", StringComparison.OrdinalIgnoreCase))
                return true;

            // Its description is not localised on every Windows install: a wireless adapter with its own IPv4
            // address and no gateway is the access point, while the physical Wi-Fi always has a gateway
            return !properties.GatewayAddresses.Any(g => g.Address.AddressFamily == AddressFamily.InterNetwork);
        }
        catch (NetworkInformationException)
        {
            return false;
        }
    }

    /// <summary>
    ///     Stop the hotspot only when this instance started it; a hotspot the user turned on stays on.
    /// </summary>
    public static async Task StopAsync()
    {
        _wanted = false;
        _stateManager = null;

        var manager = _manager;
        if (manager == null)
        {
            RestorePublicInterface();
            return;
        }

        _manager = null;
        try
        {
            // same broken projection as StartTetheringAsync: a direct await throws from the awaiter
            if (manager.StopTetheringAsync()?.AsTask() is { } operation)
                await operation;
            Log.Information("Hotspot stopped");
        }
        catch (Exception e)
        {
            Log.Warning(e, "Hotspot stop failed");
        }
        finally
        {
            RestorePublicInterface();
        }
    }
}
