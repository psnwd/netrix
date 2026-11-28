namespace Netrix.Models;

/// <summary>
///     One "start this profile when this program runs" rule
/// </summary>
public class GamingRule
{
    /// <summary>
    ///     Process name, e.g. <c>cs2.exe</c>
    /// </summary>
    public string Process { get; set; } = string.Empty;

    /// <summary>
    ///     Name of a quick-start profile (Settings > Profiles), as shown in the main window
    /// </summary>
    public string Profile { get; set; } = string.Empty;
}

/// <summary>
///     Options for playing through the tunnel: path quality, watchdog, kill switch, auto profile.
///     Everything here is off or harmless by default; the ones that change how the machine behaves
///     (watchdog restart, kill switch, auto start) are opt-in.
/// </summary>
public class GamingConfig
{
    /// <summary>
    ///     Show the country of each server in the gaming window
    /// </summary>
    public bool ShowRegion { get; set; } = true;

    /// <summary>
    ///     Measure jitter and packet loss next to the round trip time
    /// </summary>
    public bool SampleJitter { get; set; } = true;

    /// <summary>
    ///     Probing starts automatically when the gaming window opens
    /// </summary>
    public bool AutoProbe { get; set; } = true;

    /// <summary>
    ///     Restart the tunnel when the watchdog cannot reach the server
    /// </summary>
    public bool Watchdog { get; set; } = false;

    /// <summary>
    ///     Seconds between watchdog checks
    /// </summary>
    public int WatchdogIntervalSeconds { get; set; } = 30;

    /// <summary>
    ///     MTU of the tunnel adapter. Lower it (1400) when game UDP fragments on mobile or CGNAT links
    /// </summary>
    public int TunMtu { get; set; } = 1500;

    /// <summary>
    ///     While the tunnel runs, only Netrix may reach the internet, so a tunnel that drops cannot leak the
    ///     real address. Off by default: it also blocks apps that a mode deliberately lets bypass the tunnel.
    /// </summary>
    public bool KillSwitch { get; set; } = false;

    /// <summary>
    ///     Start a profile when its game starts, and stop it when the game exits
    /// </summary>
    public bool AutoProfile { get; set; } = false;

    /// <summary>
    ///     Program to profile rules
    /// </summary>
    public List<GamingRule> AutoProfileRules { get; set; } = new();
}
