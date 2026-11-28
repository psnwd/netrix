using WindowsFirewallHelper;
using WindowsFirewallHelper.FirewallRules;

namespace Netrix.Utils;

public static class Firewall
{
    private const string Netrix = "Netrix";

    // Enumeration goes through COM and costs seconds to minutes on a machine with many rules, and the rule set
    // does not change while Netrix runs, so one pass per process is enough even though every start asks for it.
    private static int _added;

    /// <summary>
    ///     Add firewall rules for Netrix's bundled programs
    /// </summary>
    public static void AddNetrixFwRules()
    {
        if (Interlocked.Exchange(ref _added, 1) == 1)
            return;

        if (!FirewallWAS.IsLocallySupported)
        {
            Log.Warning("Windows Firewall Locally Unsupported");
            return;
        }

        try
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var rules = FirewallManager.Instance.Rules;
            var rule = rules.FirstOrDefault(r => r.Name == Netrix);
            Log.Debug("Firewall rules enumerated in {Ms} ms", sw.ElapsedMilliseconds);

            if (rule != null)
            {
                if (rule.ApplicationName.StartsWith(Global.NetrixDir))
                    return;

                RemoveNetrixFwRules();
            }

            var paths = Directory.GetFiles(Global.NetrixDir, "*.exe", SearchOption.AllDirectories);
            Log.Debug("Adding {Count} firewall rules", paths.Length);
            foreach (var path in paths)
                AddFwRule(Netrix, path);
        }
        catch (Exception e)
        {
            Log.Warning(e, "Create Netrix Firewall rules error");
        }
    }

    /// <summary>
    ///     Remove the firewall rules (Netrix's bundled programs)
    /// </summary>
    public static void RemoveNetrixFwRules()
    {
        if (!FirewallWAS.IsLocallySupported)
            return;

        try
        {
            foreach (var rule in FirewallManager.Instance.Rules.Where(r
                         => r.ApplicationName?.StartsWith(Global.NetrixDir, StringComparison.OrdinalIgnoreCase) ?? r.Name == Netrix))
                FirewallManager.Instance.Rules.Remove(rule);
        }
        catch (Exception e)
        {
            Log.Warning(e, "Remove Netrix Firewall rules error");
        }
    }

    #region Wrappers

    private static void AddFwRule(string ruleName, string exeFullPath)
    {
        var rule = new FirewallWASRule(ruleName,
            exeFullPath,
            FirewallAction.Allow,
            FirewallDirection.Inbound,
            FirewallProfiles.Private | FirewallProfiles.Public | FirewallProfiles.Domain);

        FirewallManager.Instance.Rules.Add(rule);
    }

    #endregion
}