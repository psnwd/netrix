using System.Reflection;
using System.Text.Json;
using WindowsFirewallHelper;
using WindowsFirewallHelper.FirewallRules;

namespace Netrix.Utils;

/// <summary>
///     "Only the tunnel may reach the internet." While engaged, the default outbound action of every firewall
///     profile is Block and only Netrix's own programs are allowed, so traffic an app tries to send around the
///     tunnel is dropped instead of leaving with the real address.
///     <para>
///         The state is written to a marker before anything is changed and restored on stop, on exit and at the
///         next start: a Netrix that is killed while engaged must not leave the machine without outbound access.
///     </para>
/// </summary>
public static class KillSwitch
{
    private const string RulePrefix = "Netrix Kill Switch";

    private const string MarkerFile = "killswitch.json";

    // NET_FW_PROFILE2_*
    private static readonly int[] Profiles = { 1, 2, 4 };

    // NET_FW_ACTION_BLOCK / NET_FW_ACTION_ALLOW
    private const int ActionBlock = 0;

    public static bool IsEngaged { get; private set; }

    /// <summary>
    ///     Why the last engage attempt failed, so the window can say it instead of leaving a silent hole
    /// </summary>
    public static string? LastError { get; private set; }

    /// <summary>
    ///     The actions read before engaging. Kept in memory as well as on disk: if the marker is gone (hand
    ///     deleted, disk full) the switch must still be able to restore what it changed.
    /// </summary>
    private static Dictionary<int, int>? _original;

    private static string MarkerPath => Path.Combine(Global.NetrixDir, "data", MarkerFile);

    public static void Engage()
    {
        if (IsEngaged)
            return;

        try
        {
            var policy = CreatePolicy();
            var original = Profiles.ToDictionary(profile => profile, profile => GetDefaultOutbound(policy, profile));
            _original = original;
            SaveMarker(original);

            AddAllowRules();
            foreach (var profile in Profiles)
                SetDefaultOutbound(policy, profile, ActionBlock);

            IsEngaged = true;
            LastError = null;
            Log.Information("Kill switch engaged: outbound is blocked except Netrix");
        }
        catch (Exception e)
        {
            LastError = e.Message;
            Log.Error(e, "Kill switch could not be engaged, restoring the firewall");
            Disengage();
        }
    }

    public static void Disengage()
    {
        foreach (var rule in FirewallManager.Instance.Rules.Where(r => r.Name?.StartsWith(RulePrefix) == true))
            try
            {
                FirewallManager.Instance.Rules.Remove(rule);
            }
            catch (Exception e)
            {
                Log.Warning(e, "Kill switch: could not remove a rule");
            }

        var original = _original ?? ReadMarker();
        if (original == null)
        {
            Log.Warning("Kill switch: nothing to restore from, leaving the firewall as it is");
            IsEngaged = false;
            return;
        }

        try
        {
            var policy = CreatePolicy();
            foreach (var (profile, action) in original)
                SetDefaultOutbound(policy, profile, action);
        }
        catch (Exception e)
        {
            Log.Error(e, "Kill switch: could not restore the firewall default action");
        }
        finally
        {
            IsEngaged = false;
            _original = null;
            try
            {
                File.Delete(MarkerPath);
            }
            catch (Exception e)
            {
                Log.Warning(e, "Kill switch: could not delete the marker");
            }
        }

        Log.Information("Kill switch disengaged");
        LastError = null;
    }

    private static Dictionary<int, int>? ReadMarker()
    {
        try
        {
            return File.Exists(MarkerPath)
                ? JsonSerializer.Deserialize<Dictionary<int, int>>(File.ReadAllText(MarkerPath))
                : null;
        }
        catch (Exception e)
        {
            Log.Warning(e, "Kill switch: could not read the marker");
            return null;
        }
    }

    /// <summary>
    ///     Called once at start, before any tunnel work: a marker means the previous process died while engaged.
    /// </summary>
    public static void Recover()
    {
        if (!File.Exists(MarkerPath))
            return;

        Log.Warning("Kill switch was engaged when Netrix last stopped, restoring the firewall");
        Disengage();
    }

    private static void AddAllowRules()
    {
        var exes = Directory.GetFiles(Global.NetrixDir, "*.exe", SearchOption.AllDirectories)
            .Where(path => !Firewall.IsUnder(path, Path.Combine(Global.NetrixDir, "data")))
            .ToArray();

        foreach (var exe in exes)
            FirewallManager.Instance.Rules.Add(new FirewallWASRule($"{RulePrefix} {Path.GetFileName(exe)}",
                exe,
                FirewallAction.Allow,
                FirewallDirection.Outbound,
                FirewallProfiles.Domain | FirewallProfiles.Private | FirewallProfiles.Public));
    }

    private static object CreatePolicy()
    {
        var type = Type.GetTypeFromProgID("HNetCfg.FwPolicy2") ?? throw new InvalidOperationException("HNetCfg.FwPolicy2 is not available");
        return Activator.CreateInstance(type)!;
    }

    private static int GetDefaultOutbound(object policy, int profile)
    {
        return (int)policy.GetType()
            .InvokeMember("DefaultOutboundAction", BindingFlags.GetProperty, null, policy, new object[] { profile })!;
    }

    private static void SetDefaultOutbound(object policy, int profile, int action)
    {
        // parameterised COM property: DefaultOutboundAction(profile)
        policy.GetType()
            .InvokeMember("DefaultOutboundAction", BindingFlags.SetProperty, null, policy, new object[] { profile, action });
    }

    private static void SaveMarker(Dictionary<int, int> original)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(MarkerPath)!);
        File.WriteAllText(MarkerPath, JsonSerializer.Serialize(original));
    }
}
