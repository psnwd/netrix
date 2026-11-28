using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.VisualStudio.Threading;
using Netrix.JsonConverter;
using Netrix.Models;
using Netrix.Services;

namespace Netrix.Utils;

public static class Configuration
{
    /// <summary>
    ///     Data directory
    /// </summary>
    public static string DataDirectoryFullName => Path.Combine(Global.NetrixDir, "data");

    public static string FileFullName => Path.Combine(DataDirectoryFullName, FileName);

    private static string BackupFileFullName => Path.Combine(DataDirectoryFullName, BackupFileName);

    private const string FileName = "settings.json";

    private const string BackupFileName = "settings.json.bak";

    private static readonly AsyncReaderWriterLock _lock = new(null);

    private static readonly JsonSerializerOptions JsonSerializerOptions = Global.NewCustomJsonSerializerOptions();

    static Configuration()
    {
        JsonSerializerOptions.Converters.Add(new ServerConverterWithTypeDiscriminator());
        JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
    }

    public static async Task LoadAsync()
    {
        try
        {
            if (!File.Exists(FileFullName))
            {
                await SaveAsync();
                return;
            }

            await using var _ = await _lock.ReadLockAsync();

            if (await LoadCoreAsync(FileFullName))
                return;

            Log.Information("Load backup configuration \"{FileName}\"", BackupFileFullName);
            await LoadCoreAsync(BackupFileFullName);
        }
        catch (Exception e)
        {
            Log.Error(e, "Load configuration failed");
            Environment.Exit(-1);
        }
    }

    private static async ValueTask<bool> LoadCoreAsync(string filename)
    {
        try
        {
            Setting settings;

            await using (var fs = new FileStream(filename, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, true))
            {
                settings = (await JsonSerializer.DeserializeAsync<Setting>(fs, JsonSerializerOptions))!;
            }

            CheckSetting(settings);
            Global.Settings = settings;
            return true;
        }
        catch (Exception e)
        {
            Log.Error(e, "Load configuration file \"{FileName}\" error ", filename);
            return false;
        }
    }

    private static void CheckSetting(Setting settings)
    {
        settings.Profiles.RemoveAll(p => p.ServerRemark == string.Empty || p.ModeRemark == string.Empty);

        if (settings.Profiles.Any(p => settings.Profiles.Any(p1 => p1 != p && p1.Index == p.Index)))
            for (var i = 0; i < settings.Profiles.Count; i++)
                settings.Profiles[i].Index = i;

        settings.AioDNS.ChinaDNS = DnsUtils.AppendPort(settings.AioDNS.ChinaDNS);
        settings.AioDNS.OtherDNS = DnsUtils.AppendPort(settings.AioDNS.OtherDNS);

        settings.AdBlock ??= new AdBlockConfig();
        settings.AdBlock.Sources ??= AdBlockConfig.CreateDefaultSources();
        settings.AdBlock.Sources.RemoveAll(s => string.IsNullOrWhiteSpace(s.Url));
        foreach (var source in settings.AdBlock.Sources)
        {
            source.Url = MigrateHageziUrl(source.Url.Trim());
            source.Name = string.IsNullOrWhiteSpace(source.Name) ? source.Url : source.Name.Trim();
        }

        settings.AdBlock.UpdateIntervalHours = Math.Clamp(settings.AdBlock.UpdateIntervalHours, 1, 720);
        if (!TimeOnly.TryParse(settings.AdBlock.DailyUpdateTime, out _))
            settings.AdBlock.DailyUpdateTime = "03:00";

        settings.AdBlock.Allow ??= new List<string>();
        var allow = new List<string>();
        foreach (var domain in settings.AdBlock.Allow)
            if (AdBlockService.NormalizeDomain(domain) is { } normalized &&
                !allow.Contains(normalized, StringComparer.OrdinalIgnoreCase))
                allow.Add(normalized);

        settings.AdBlock.Allow = allow;

        settings.Gaming ??= new GamingConfig();
        settings.Gaming.TunMtu = Math.Clamp(settings.Gaming.TunMtu, 1280, 1500);
        settings.Gaming.WatchdogIntervalSeconds = Math.Clamp(settings.Gaming.WatchdogIntervalSeconds, 10, 600);

        settings.Gaming.AutoProfileRules ??= new List<GamingRule>();
        settings.Gaming.AutoProfileRules.RemoveAll(r => string.IsNullOrWhiteSpace(r.Process));
        foreach (var rule in settings.Gaming.AutoProfileRules)
        {
            rule.Process = rule.Process.Trim();
            rule.Profile = rule.Profile.Trim();
        }
    }

    /// <summary>
    ///     hagezi moved the plain lists from <c>domains/name.txt</c> to <c>wildcard/name-onlydomains.txt</c>;
    ///     the old paths answer 404, so a saved source would fail on every update.
    /// </summary>
    internal static string MigrateHageziUrl(string url)
    {
        const string oldPrefix = "https://raw.githubusercontent.com/hagezi/dns-blocklists/main/domains/";
        const string newPrefix = "https://raw.githubusercontent.com/hagezi/dns-blocklists/main/wildcard/";
        if (!url.StartsWith(oldPrefix, StringComparison.OrdinalIgnoreCase))
            return url;

        var name = url[oldPrefix.Length..].Trim('/');
        if (name.EndsWith(".txt", StringComparison.OrdinalIgnoreCase))
            name = name[..^4];

        return newPrefix + name + "-onlydomains.txt";
    }

    /// <summary>
    ///     Save settings
    /// </summary>
    public static async Task SaveAsync()
    {
        if (_lock.IsWriteLockHeld)
            return;

        try
        {
            await using var _ = await _lock.WriteLockAsync();
            Log.Verbose("Save Configuration");

            if (!Directory.Exists(DataDirectoryFullName))
                Directory.CreateDirectory(DataDirectoryFullName);

            var tempFile = Path.Combine(DataDirectoryFullName, FileFullName + ".tmp");
            await using (var fileStream = new FileStream(tempFile, FileMode.Create, FileAccess.Write, FileShare.None, 4096, true))
            {
                await JsonSerializer.SerializeAsync(fileStream, Global.Settings, JsonSerializerOptions);
            }

            await EnsureConfigFileExistsAsync();

            File.Replace(tempFile, FileFullName, BackupFileFullName);
        }
        catch (Exception e)
        {
            Log.Error(e, "Save Configuration error");
        }
    }

    private static async ValueTask EnsureConfigFileExistsAsync()
    {
        if (!File.Exists(FileFullName))
        {
            await using var fs = new FileStream(FileFullName, FileMode.Create, FileAccess.ReadWrite, FileShare.None, 4096, true);
        }
    }
}