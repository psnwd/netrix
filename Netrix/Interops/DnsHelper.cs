using System.Runtime.InteropServices;

namespace Netrix.Interops;

/// <summary>
///     DNS servers through the IP Helper API.
///     The WMI route (<c>Win32_NetworkAdapterConfiguration.SetDNSServerSearchOrder</c>) is deprecated and blocks for
///     a minute or more on a fresh Wintun adapter, which is what made the route table step take over 100 s.
/// </summary>
public static class DnsHelper
{
    private const uint DnsInterfaceSettingsVersion1 = 1;
    private const ulong DnsSettingNameServer = 0x0002;

    [StructLayout(LayoutKind.Sequential)]
    private struct DNS_INTERFACE_SETTINGS
    {
        public uint Version;
        public ulong Flags;
        public IntPtr Domain;
        public IntPtr NameServer;
        public IntPtr SearchList;
        public uint RegistrationEnabled;
        public uint RegisterAdapterName;
        public uint EnableLLMNR;
        public IntPtr QueryAdapterName;
        public IntPtr ProfileNameServer;
    }

    [DllImport("iphlpapi.dll", ExactSpelling = true)]
    private static extern uint SetInterfaceDnsSettings(in Guid interfaceGuid, in DNS_INTERFACE_SETTINGS settings);

    /// <summary>
    ///     Set the DNS servers of the adapter with the given id (the GUID string of
    ///     <see cref="System.Net.NetworkInformation.NetworkInterface.Id" />).
    /// </summary>
    /// <returns><c>false</c> when the API is unavailable or rejected the settings; caller keeps its fallback.</returns>
    public static bool TrySet(string adapterId, string primaryDns, string? secondDns = null)
    {
        if (!Guid.TryParse(adapterId, out var id))
            return false;

        // SetInterfaceDnsSettings takes one comma separated list, as `netsh interface ip set dns` does
        var servers = string.IsNullOrEmpty(secondDns) ? primaryDns : $"{primaryDns},{secondDns}";
        var nameServer = Marshal.StringToHGlobalUni(servers);
        try
        {
            var settings = new DNS_INTERFACE_SETTINGS
            {
                Version = DnsInterfaceSettingsVersion1,
                Flags = DnsSettingNameServer,
                NameServer = nameServer
            };

            return SetInterfaceDnsSettings(id, settings) == 0;
        }
        catch (Exception e) when (e is DllNotFoundException or EntryPointNotFoundException)
        {
            // older Windows: no IP Helper DNS API, the caller falls back to WMI
            return false;
        }
        finally
        {
            Marshal.FreeHGlobal(nameServer);
        }
    }
}
