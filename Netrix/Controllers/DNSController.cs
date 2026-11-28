using Netrix.Interfaces;
using Netrix.Models;
using Netrix.Services;
using Netrix.Utils;
using static Netrix.Interops.AioDNS;

namespace Netrix.Controllers;

public class DNSController : IController
{
    public string Name => "DNS Service";

    public async Task StartAsync()
    {
        var aioDnsConfig = Global.Settings.AioDNS;

        Dial(NameList.TYPE_REST, "");
        Dial(NameList.TYPE_LIST, Path.GetFullPath(Constants.AioDnsRuleFile));
        // blocking is served from the same merged list the proxy rule uses; unreadable or empty is not fatal
        Dial(NameList.TYPE_BLKC, AdBlockService.DnsBlockPath());
        // TODO remove ListenPort setting
        Dial(NameList.TYPE_LISN, $"127.0.0.1:{aioDnsConfig.ListenPort}");
        Dial(NameList.TYPE_CDNS, $"{aioDnsConfig.ChinaDNS}");
        Dial(NameList.TYPE_ODNS, $"{aioDnsConfig.OtherDNS}");

        // The upstreams above usually go through the tunnel. When it cannot carry traffic, every lookup
        // used to time out and the machine lost DNS completely; the resolvers of the physical adapters
        // are not routed into the tunnel, so they still answer. Strict mode refuses that leak.
        var viaTunnel = new[]
        {
            Utils.Utils.GetHostFromUri(aioDnsConfig.ChinaDNS),
            Utils.Utils.GetHostFromUri(aioDnsConfig.OtherDNS)
        };
        Dial(NameList.TYPE_FDNS, aioDnsConfig.Strict
            ? string.Empty
            : string.Join(',', NetworkInterfaceUtils.FallbackResolvers(viaTunnel)));

        if (!await InitAsync())
            throw new MessageException("AioDNS start failed.");
    }

    public Task StopAsync()
    {
        return FreeAsync();
    }
}