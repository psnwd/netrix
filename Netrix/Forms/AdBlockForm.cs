using Netrix.Enums;
using Netrix.Models;
using Netrix.Properties;
using Netrix.Services;
using Netrix.Utils;

namespace Netrix.Forms;

[Fody.ConfigureAwait(true)]
public partial class AdBlockForm : Form
{
    private sealed class SourceItem
    {
        public SourceItem(AdBlockSource source)
        {
            Source = source;
        }

        public AdBlockSource Source { get; }

        public override string ToString()
        {
            var text = Source.Name;

            if (Source.LastCount > 0)
                text += $" — {Source.LastCount:N0} rules";

            if (Source.LastSuccessUtc is { } success)
                text += $", {success.ToLocalTime():g}";

            if (!string.IsNullOrEmpty(Source.LastError))
            {
                var error = Source.LastError!.Length > 60 ? Source.LastError[..60] + "…" : Source.LastError;
                text += $" — failed: {error}";
            }

            return text;
        }
    }

    private bool _loadingSources;
    private bool _applied;
    private bool _busy;

    public AdBlockForm()
    {
        InitializeComponent();
        Icon = Resources.icon;
        i18N.TranslateForm(this);

        // statistics live next to "open list folder": both are about the list, not about the settings
        var statsButton = new Button
        {
            Name = "StatisticsButton",
            Text = i18N.Translate("Statistics..."),
            Location = new Point(156, 680),
            Size = new Size(130, 28),
            TabIndex = 9
        };
        statsButton.Click += (_, _) =>
        {
            using var form = new AdBlockStatsForm();
            form.ShowDialog(this);
        };
        Controls.Add(statsButton);

        Tips.Create(this,
            (EnabledCheckBox, "Master switch for the built-in ad blocker."),
            (ProxyScopeCheckBox, "Block ad domains for programs that use Netrix's local SOCKS5 proxy (host:port). Takes effect on the next Start."),
            (DnsScopeCheckBox, "Answer NXDOMAIN in Netrix's DNS service, so every app whose lookups go through the tunnel is covered. No size limit. Takes effect on the next Start."),
            (HostsScopeCheckBox, "Write the blocked domains to the Windows hosts file (0.0.0.0). This covers every program on this PC and needs administrator rights. Skipped past 5000 domains, because a bigger hosts file slows every lookup on the machine."),
            (SourcesCheckedListBox, "Tick the block lists to merge. The list on the left is downloaded and combines all ticked sources."),
            (SourceNameTextBox, "A name for your own list."),
            (SourceUrlTextBox, "URL of a hosts, plain-domain or AdGuard style list."),
            (AddSourceButton, "Add the list, or update the list with the same URL."),
            (RemoveSourceButton, "Remove the selected list."),
            (ResetSourcesButton, "Put the built-in popular GitHub lists back."),
            (AllowTextBox, "Domains that are never blocked, one per line. Subdomains are covered. Applied on the next update; Save triggers one."),
            (UpdateNowButton, "Download the ticked lists now and apply them."),
            (AutoUpdateCheckBox, "Refresh the block list in the background while Netrix is open."),
            (UpdateOnStartCheckBox, "Download the ticked lists each time Netrix opens."),
            (IntervalHoursTextBox, "Refresh every N hours (1-720)."),
            (DailyUpdateCheckBox, "Refresh once a day at the time on the right (HH:mm). Overrides the interval."),
            (DailyTimeTextBox, "Refresh once a day at this time, HH:mm."),
            (OpenFolderButton, "Open data\\adblock, where domains.txt and a hosts backup are kept."),
            (statsButton, "What the DNS service refused: totals, the names refused most often and the last lookups."),
            (SaveButton, "Save, rewrite the hosts file and re-arm the timer."));

        LoadSources();
        LoadSettings();
        UpdateStatus();


    }

    private static AdBlockConfig Config => Global.Settings.AdBlock;

    #region Load / Save

    private void LoadSettings()
    {
        EnabledCheckBox.Checked = Config.Enabled;
        ProxyScopeCheckBox.Checked = Config.BlockProxy;
        DnsScopeCheckBox.Checked = Config.BlockDns;
        HostsScopeCheckBox.Checked = Config.BlockHosts;
        AllowTextBox.Text = string.Join(Environment.NewLine, Config.Allow);
        AutoUpdateCheckBox.Checked = Config.AutoUpdate;
        UpdateOnStartCheckBox.Checked = Config.UpdateOnStart;
        IntervalHoursTextBox.Text = Config.UpdateIntervalHours.ToString();
        DailyUpdateCheckBox.Checked = Config.DailyUpdate;
        DailyTimeTextBox.Text = Config.DailyUpdateTime;
    }

    private bool TryReadSettings()
    {
        if (!int.TryParse(IntervalHoursTextBox.Text.Trim(), out var hours) || hours is < 1 or > 720)
        {
            MessageBoxX.Show(i18N.Translate("The update interval must be a whole number between 1 and 720 hours"));
            IntervalHoursTextBox.Focus();
            return false;
        }

        if (DailyUpdateCheckBox.Checked && !TimeOnly.TryParse(DailyTimeTextBox.Text.Trim(), out _))
        {
            MessageBoxX.Show(i18N.Translate("The daily update time must be HH:mm, for example 03:00"));
            DailyTimeTextBox.Focus();
            return false;
        }

        if (EnabledCheckBox.Checked && !ProxyScopeCheckBox.Checked && !DnsScopeCheckBox.Checked &&
            !HostsScopeCheckBox.Checked)
        {
            MessageBoxX.Show(i18N.Translate("Pick where the ad blocker applies: the proxy, Netrix DNS, the hosts file, or a mix"));
            return false;
        }

        Config.Enabled = EnabledCheckBox.Checked;
        Config.BlockProxy = ProxyScopeCheckBox.Checked;
        Config.BlockDns = DnsScopeCheckBox.Checked;
        Config.BlockHosts = HostsScopeCheckBox.Checked;
        Config.Allow = ReadAllowList();
        Config.AutoUpdate = AutoUpdateCheckBox.Checked;
        Config.UpdateOnStart = UpdateOnStartCheckBox.Checked;
        Config.UpdateIntervalHours = hours;
        Config.DailyUpdate = DailyUpdateCheckBox.Checked;
        Config.DailyUpdateTime = DailyTimeTextBox.Text.Trim();
        return true;
    }

    /// <summary>
    ///     One domain per line; blanks and duplicates are dropped, anything that is not a domain is ignored
    /// </summary>
    private List<string> ReadAllowList()
    {
        var result = new List<string>();
        foreach (var line in AllowTextBox.Lines)
        {
            if (AdBlockService.NormalizeDomain(line) is not { } domain)
                continue;

            if (!result.Contains(domain, StringComparer.OrdinalIgnoreCase))
                result.Add(domain);
        }

        return result;
    }

    private void LoadSources()
    {
        _loadingSources = true;
        try
        {
            SourcesCheckedListBox.Items.Clear();
            foreach (var source in Config.Sources)
            {
                var index = SourcesCheckedListBox.Items.Add(new SourceItem(source));
                SourcesCheckedListBox.SetItemChecked(index, source.Enabled);
            }
        }
        finally
        {
            _loadingSources = false;
        }
    }

    private async Task ApplyAsync()
    {
        await Configuration.SaveAsync();

        var hostsScope = Config.Enabled && Config.BlockHosts;
        await Task.Run(AdBlockService.ApplyHostsFile);

        if (Config.Enabled && hostsScope && !Config.BlockDns && Config.LastRuleCount > AdBlockService.MaxHostsDomains)
            MessageBoxX.Show(i18N.TranslateFormat(
                "The list has {0} domains. Windows slows every lookup past {1} entries in the hosts file, so blocking through this PC stays off and only the proxy block is used.",
                Config.LastRuleCount, AdBlockService.MaxHostsDomains), LogLevel.WARNING);

        if (Config.Enabled && !File.Exists(AdBlockService.DomainsFile))
        {
            Log.Information("Ad blocker list is missing, starting the first download");
            AdBlockService.UpdateInBackground();
        }
        else if (Config.Enabled)
        {
            // re-merge the cached lists so a new exception, source or scope applies now (a 304 is cheap)
            AdBlockService.UpdateInBackground();
        }

        AdBlockService.Reschedule();
        Log.Information("Ad blocker settings saved: enabled={Enabled}, proxy={Proxy}, dns={Dns}, hosts={Hosts}, autoUpdate={AutoUpdate}",
            Config.Enabled, Config.BlockProxy, Config.BlockDns, hostsScope, Config.AutoUpdate);
    }

    private void UpdateStatus()
    {
        var last = Config.LastUpdateUtc?.ToLocalTime().ToString("g") ?? i18N.Translate("never");
        var next = AdBlockService.NextUpdateLocal();

        var lines = new List<string>
        {
            i18N.TranslateFormat("Rules: {0}", Config.LastRuleCount),
            i18N.TranslateFormat("Last update: {0}", last),
            next is null
                ? i18N.Translate("Auto update is off")
                : i18N.TranslateFormat("Next update: {0}", next.Value.ToString("g")),
            i18N.TranslateFormat("List file: {0}", AdBlockService.DomainsFile)
        };

        if (!string.IsNullOrEmpty(Config.LastError))
            lines.Add(i18N.TranslateFormat("Last error: {0}", Config.LastError));

        if (!string.IsNullOrEmpty(Config.LastNotice))
            lines.Add(Config.LastNotice);

        StatusLabel.Text = string.Join(Environment.NewLine, lines);
        NextUpdateLabel.Text = next is null
            ? i18N.Translate("Auto update is off")
            : i18N.TranslateFormat("Next update: {0}", next.Value.ToString("g"));
    }

    private void SetBusy(bool busy)
    {
        _busy = busy;
        SaveButton.Enabled = !busy;
        UpdateNowButton.Enabled = !busy;
        RemoveSourceButton.Enabled = !busy;
        ResetSourcesButton.Enabled = !busy;
        AddSourceButton.Enabled = !busy;
        CloseButton.Enabled = !busy;
        UseWaitCursor = busy;
    }

    #endregion

    #region EventHandler

    private void SourcesCheckedListBox_ItemCheck(object? sender, ItemCheckEventArgs e)
    {
        if (_loadingSources)
            return;

        if (e.Index < 0 || e.Index >= SourcesCheckedListBox.Items.Count)
            return;

        if (SourcesCheckedListBox.Items[e.Index] is SourceItem item)
            item.Source.Enabled = e.NewValue == CheckState.Checked;
    }

    private void AddSourceButton_Click(object? sender, EventArgs e)
    {
        var url = SourceUrlTextBox.Text.Trim();
        var name = SourceNameTextBox.Text.Trim();

        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            MessageBoxX.Show(i18N.Translate("The list URL must start with http:// or https://"));
            SourceUrlTextBox.Focus();
            return;
        }

        if (string.IsNullOrWhiteSpace(name))
            name = uri.Host;

        var existing = Config.Sources.FirstOrDefault(s => string.Equals(s.Url, url, StringComparison.OrdinalIgnoreCase));
        if (existing != null)
        {
            existing.Name = name;
            existing.Enabled = true;
        }
        else
        {
            Config.Sources.Add(new AdBlockSource
            {
                Name = name,
                Url = url,
                Enabled = true
            });
        }

        SourceNameTextBox.Clear();
        SourceUrlTextBox.Clear();
        LoadSources();
    }

    private void RemoveSourceButton_Click(object? sender, EventArgs e)
    {
        if (SourcesCheckedListBox.SelectedIndex < 0)
            return;

        if (SourcesCheckedListBox.SelectedItem is not SourceItem item)
            return;

        if (MessageBoxX.Show(i18N.TranslateFormat("Remove the block list \"{0}\" ?", item.Source.Name), confirm: true) !=
            DialogResult.OK)
            return;

        Config.Sources.Remove(item.Source);
        LoadSources();
    }

    private void ResetSourcesButton_Click(object? sender, EventArgs e)
    {
        if (MessageBoxX.Show(i18N.Translate("Replace the list with the built-in popular GitHub lists?"), confirm: true) !=
            DialogResult.OK)
            return;

        Config.Sources = AdBlockConfig.CreateDefaultSources();
        LoadSources();
    }

    private async void UpdateNowButton_Click(object? sender, EventArgs e)
    {
        if (!TryReadSettings())
            return;

        SetBusy(true);
        try
        {
            var progress = new Progress<string>(text => StatusLabel.Text = text);
            var count = await AdBlockService.UpdateAsync(progress);
            LoadSources();
            UpdateStatus();
            MessageBoxX.Show(i18N.TranslateFormat("Updated {0} rules", count));
        }
        catch (Exception ex)
        {
            AdBlockService.NoteFailure();
            UpdateStatus();
            MessageBoxX.Show(ex.Message, LogLevel.ERROR);
        }
        finally
        {
            AdBlockService.Reschedule();
            SetBusy(false);
        }
    }

    private void OpenFolderButton_Click(object? sender, EventArgs e)
    {
        if (!Directory.Exists(AdBlockService.DataDirectory))
            Directory.CreateDirectory(AdBlockService.DataDirectory);

        Utils.Utils.Open(AdBlockService.DataDirectory);
    }

    private async void SaveButton_Click(object? sender, EventArgs e)
    {
        if (!TryReadSettings())
            return;

        SetBusy(true);
        try
        {
            await ApplyAsync();
        }
        catch (Exception ex)
        {
            SetBusy(false);
            MessageBoxX.Show(ex.Message, LogLevel.ERROR);
            return;
        }

        _applied = true;
        SetBusy(false);
        Close();
    }

    private async void AdBlockForm_FormClosing(object? sender, FormClosingEventArgs e)
    {
        if (_busy)
        {
            e.Cancel = true;
            return;
        }

        if (_applied)
            return;

        _applied = true;

        // closing with X keeps the choices, like the subscription window
        if (!int.TryParse(IntervalHoursTextBox.Text.Trim(), out var hours) || hours is < 1 or > 720)
            hours = Config.UpdateIntervalHours;

        Config.Enabled = EnabledCheckBox.Checked;
        Config.BlockProxy = ProxyScopeCheckBox.Checked;
        Config.BlockDns = DnsScopeCheckBox.Checked;
        Config.BlockHosts = HostsScopeCheckBox.Checked;
        Config.Allow = ReadAllowList();
        Config.AutoUpdate = AutoUpdateCheckBox.Checked;
        Config.UpdateOnStart = UpdateOnStartCheckBox.Checked;
        Config.UpdateIntervalHours = hours;
        Config.DailyUpdate = DailyUpdateCheckBox.Checked;
        if (TimeOnly.TryParse(DailyTimeTextBox.Text.Trim(), out _))
            Config.DailyUpdateTime = DailyTimeTextBox.Text.Trim();

        await Configuration.SaveAsync();
        await Task.Run(AdBlockService.ApplyHostsFile);
        AdBlockService.Reschedule();
    }

    #endregion
}
