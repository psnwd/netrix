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
                if (IsOwnedByThisInstall(rule.ApplicationName))
                    return;

                RemoveNetrixFwRules();
            }

            // only the program itself and the bundled helpers: data\, logging\ and mode\ are the folders a
            // user writes to, and every exe dropped there used to get an inbound allow rule
            var paths = Directory.GetFiles(Global.NetrixDir, "*.exe", SearchOption.AllDirectories)
                .Where(path => !IsUnder(path, Path.Combine(Global.NetrixDir, "data")) &&
                               !IsUnder(path, Path.Combine(Global.NetrixDir, "logging")) &&
                               !IsUnder(path, Path.Combine(Global.NetrixDir, "mode")))
                .ToArray();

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
                         => IsOwnedByThisInstall(r.ApplicationName) || r.Name == Netrix))
                FirewallManager.Instance.Rules.Remove(rule);
        }
        catch (Exception e)
        {
            Log.Warning(e, "Remove Netrix Firewall rules error");
        }
    }

    #region Wrappers

    /// <summary>
    ///     A rule belongs to this install only when its file is inside the install directory: a plain
    ///     <c>StartsWith</c> also matched a sibling such as <c>Netrix-old</c>, so one build removed the rules
    ///     of another.
    /// </summary>
    private static bool IsOwnedByThisInstall(string? applicationName)
    {
        return IsUnder(applicationName, Global.NetrixDir);
    }

    /// <summary>
    ///     Path comparison on a directory boundary, case insensitive like Windows itself
    /// </summary>
    internal static bool IsUnder(string? path, string directory)
    {
        if (string.IsNullOrEmpty(path) || string.IsNullOrEmpty(directory))
            return false;

        try
        {
            var root = Path.GetFullPath(directory);
            if (!root.EndsWith(Path.DirectorySeparatorChar))
                root += Path.DirectorySeparatorChar;

            return path.StartsWith(root, StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception)
        {
            // an unparsable path is not ours
            return false;
        }
    }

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