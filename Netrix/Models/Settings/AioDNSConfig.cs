using System.Text.Json.Serialization;

namespace Netrix.Models;

public class AioDNSConfig
{
    public string ChinaDNS { get; set; } = $"tcp://{Constants.DefaultCNPrimaryDNS}:53";

    public string OtherDNS { get; set; } = $"tcp://{Constants.DefaultPrimaryDNS}:53";

    [JsonIgnore]
    public ushort ListenPort { get; set; } = 53;

    /// <summary>
    ///     Never fall back to the resolver of the physical adapter: fail the lookup instead of leaking it
    /// </summary>
    public bool Strict { get; set; }
}