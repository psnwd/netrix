using System.ComponentModel;
using Windows.Win32.NetworkManagement.IpHelper;
using Windows.Win32.Networking.WinSock;
using System.Diagnostics;
using System.Management;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using Windows.Win32;
using Netrix.Interops;
using Netrix.Models;

namespace Netrix.Utils;

public static class NetworkInterfaceUtils
{
    public static NetworkInterface GetBest(AddressFamily addressFamily = AddressFamily.InterNetwork)
    {
        string ipAddress;
        switch (addressFamily)
        {
            case AddressFamily.InterNetwork:
                ipAddress = "114.114.114.114";
                break;
            case AddressFamily.InterNetworkV6:
                throw new NotImplementedException();
            default:
                throw new InvalidOperationException();
        }

        if (PInvoke.GetBestRoute(BitConverter.ToUInt32(IPAddress.Parse(ipAddress).GetAddressBytes(), 0), 0, out var route) != 0)
            throw new MessageException("GetBestRoute found no route");

        return Get((int)route.dwForwardIfIndex);
    }

    public static NetworkInterface Get(int interfaceIndex)
    {
        return NetworkInterface.GetAllNetworkInterfaces().First(n => n.GetIndex() == interfaceIndex);
    }

    public static NetworkInterface Get(Func<NetworkInterface, bool> expression)
    {
        return NetworkInterface.GetAllNetworkInterfaces().First(expression);
    }

    /// <summary>
    ///     IPv4 resolvers that do not go through the tunnel: the DNS servers of the physical adapters
    ///     (minus the ones the tunnel routes to itself) followed by their gateways. This is the last
    ///     resort of the DNS service, so a tunnel that cannot carry traffic no longer takes the
    ///     machine's name resolution down with it.
    /// </summary>
    public static IReadOnlyList<string> FallbackResolvers(params string[] excluded)
    {
        var skip = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "127.0.0.1", "::1", "0.0.0.0" };
        foreach (var address in excluded)
            if (!address.IsNullOrEmpty())
                skip.Add(address);

        var resolvers = new List<string>();
        var gateways = new List<string>();

        void Add(List<string> list, string value)
        {
            if (!list.Contains(value, StringComparer.OrdinalIgnoreCase) && skip.Add(value))
                list.Add(value);
        }

        foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (ni.OperationalStatus != OperationalStatus.Up)
                continue;

            if (ni.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel)
                continue;

            // the tunnel's own servers and gateway would send the query straight back into it
            if (ni.Name.Contains("netrix", StringComparison.OrdinalIgnoreCase) ||
                ni.Description.Contains("Wintun", StringComparison.OrdinalIgnoreCase))
                continue;

            var properties = ni.GetIPProperties();

            foreach (var dns in properties.DnsAddresses)
                if (dns.AddressFamily == AddressFamily.InterNetwork && !dns.ToString().StartsWith("169.254."))
                    Add(resolvers, dns.ToString());

            foreach (var gateway in properties.GatewayAddresses)
                if (gateway.Address.AddressFamily == AddressFamily.InterNetwork &&
                    !gateway.Address.ToString().StartsWith("169.254."))
                    Add(gateways, gateway.Address.ToString());
        }

        resolvers.AddRange(gateways);
        return resolvers;
    }

    /// <summary>IPv4 interface metric through the IP Helper API (what `netsh interface ip set interface` does); null = automatic.</summary>
    public static void SetInterfaceMetric(int interfaceIndex, int? metric = null)
    {
        var row = new MIB_IPINTERFACE_ROW { Family = ADDRESS_FAMILY.AF_INET, InterfaceIndex = (uint)interfaceIndex };
        var error = PInvoke.GetIpInterfaceEntry(ref row);
        if (error != 0)
            throw new Win32Exception((int)error);

        // Set fails on IPv4 rows with a non-zero SitePrefixLength
        row.SitePrefixLength = 0;
        row.UseAutomaticMetric = metric == null;
        if (metric != null)
            row.Metric = (uint)metric;

        error = PInvoke.SetIpInterfaceEntry(ref row);
        if (error != 0)
            throw new Win32Exception((int)error);
    }
}

public static class NetworkInterfaceExtension
{
    public static int GetIndex(this NetworkInterface ni)
    {
        var ipProperties = ni.GetIPProperties();
        if (ni.Supports(NetworkInterfaceComponent.IPv4))
            return ipProperties.GetIPv4Properties().Index;

        if (ni.Supports(NetworkInterfaceComponent.IPv6))
            return ipProperties.GetIPv6Properties().Index;

        throw new Exception();
    }

    public static void SetDns(this NetworkInterface ni, string primaryDns, string? secondDns = null)
    {
        static string VerifyDns(string s, string name)
        {
            var trimmed = s.Trim();
            return trimmed.IsNullOrEmpty()
                ? throw new ArgumentException("DNS format invalid", name)
                : trimmed;
        }

        primaryDns = VerifyDns(primaryDns, nameof(primaryDns));
        if (secondDns != null)
            secondDns = VerifyDns(secondDns, nameof(secondDns));

        // the IP Helper API is instant; WMI can block for a minute on a freshly created tunnel adapter
        if (DnsHelper.TrySet(ni.Id, primaryDns, secondDns))
            return;

        SetDnsWmi(ni, primaryDns, secondDns);
    }

    private static void SetDnsWmi(NetworkInterface ni, string primaryDns, string? secondDns)
    {
        var wmi = new ManagementClass("Win32_NetworkAdapterConfiguration");
        var mos = wmi.GetInstances().Cast<ManagementObject>().ToList();

        // Wintun adapters all share one description, so match the index first: otherwise this lands on
        // another client's tunnel that happens to be installed on the same machine
        var index = ni.GetIndex();
        var mo = mos.FirstOrDefault(m => Convert.ToInt64(m["InterfaceIndex"] ?? -1) == index)
                 ?? mos.First(m => m["Description"].ToString() == ni.Description);

        var dns = new[] { primaryDns };
        if (secondDns != null)
            dns = dns.Append(secondDns).ToArray();

        var inPar = mo.GetMethodParameters("SetDNSServerSearchOrder");
        inPar["DNSServerSearchOrder"] = dns;

        mo.InvokeMethod("SetDNSServerSearchOrder", inPar, null);
    }
}