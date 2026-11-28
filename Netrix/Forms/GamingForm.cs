using Netrix.Models;
using Netrix.Properties;
using Netrix.Services;
using Netrix.Utils;

namespace Netrix.Forms;

/// <summary>
///     Gaming window: the servers with their country and delay history, the quality of the current path, and
///     the switches that change how the tunnel behaves while playing. Built in code on purpose — the layout is
///     one grid and one panel of options, so a designer file would only add noise.
/// </summary>
[Fody.ConfigureAwait(true)]
public class GamingForm : Form
{
    private readonly DataGridView _grid = new();
    private readonly Label _pathLabel = new();
    private readonly Label _statusLabel = new();
    private readonly Label _killStatusLabel = new();

    private readonly CheckBox _regionCheck = new();
    private readonly CheckBox _jitterCheck = new();
    private readonly CheckBox _autoProbeCheck = new();
    private readonly CheckBox _watchdogCheck = new();
    private readonly NumericUpDown _intervalBox = new();
    private readonly NumericUpDown _mtuBox = new();
    private readonly CheckBox _killSwitchCheck = new();
    private readonly CheckBox _autoProfileCheck = new();
    private readonly TextBox _rulesBox = new();

    private readonly Button _testPathButton = new();
    private readonly Button _useBestButton = new();
    private readonly Button _presetButton = new();
    private readonly Button _saveButton = new();
    private readonly Button _closeButton = new();

    private bool _busy;

    private static GamingConfig Config => Global.Settings.Gaming;

    public GamingForm()
    {
        InitializeComponent();
        Icon = Resources.icon;
        LoadServers();
        LoadSettings();

        if (Config.AutoProbe)
            _ = TestPathAsync();
    }

    #region Layout

    private void InitializeComponent()
    {
        Text = i18N.Translate("Gaming");
        ClientSize = new Size(820, 600);
        MinimumSize = new Size(700, 520);
        StartPosition = FormStartPosition.CenterParent;

        _grid.Dock = DockStyle.Fill;
        _grid.AllowUserToAddRows = false;
        _grid.AllowUserToDeleteRows = false;
        _grid.AllowUserToResizeRows = false;
        _grid.ReadOnly = true;
        _grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        _grid.MultiSelect = false;
        _grid.RowHeadersVisible = false;
        _grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Server", HeaderText = "Server" });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Group", HeaderText = "Group", FillWeight = 40 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Country", HeaderText = "Country", FillWeight = 30 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Delay", HeaderText = "Delay (ms)", FillWeight = 35 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "History", HeaderText = "History", FillWeight = 45 });
        _grid.DoubleClick += (_, _) => UseSelected();

        var options = new Panel { Dock = DockStyle.Bottom, Height = 232, Padding = new Padding(12, 8, 12, 8) };

        _pathLabel.Location = new Point(12, 8);
        _pathLabel.Size = new Size(540, 20);
        _pathLabel.Font = new Font("Segoe UI Semibold", 10f);
        _pathLabel.Text = i18N.Translate("Current path: not measured");

        _statusLabel.Location = new Point(12, 30);
        _statusLabel.Size = new Size(540, 18);
        _statusLabel.ForeColor = SystemColors.GrayText;
        _statusLabel.Font = new Font("Segoe UI", 8.25f);

        _killStatusLabel.Location = new Point(12, 202);
        _killStatusLabel.Size = new Size(580, 18);
        _killStatusLabel.ForeColor = SystemColors.GrayText;
        _killStatusLabel.Font = new Font("Segoe UI", 8.25f);

        _regionCheck.Text = i18N.Translate("Show the country of each server");
        _regionCheck.AutoSize = true;
        _regionCheck.Location = new Point(12, 56);

        _jitterCheck.Text = i18N.Translate("Also read jitter and loss on every path test");
        _jitterCheck.AutoSize = true;
        _jitterCheck.Location = new Point(12, 80);

        _autoProbeCheck.Text = i18N.Translate("Test the path when this window opens");
        _autoProbeCheck.AutoSize = true;
        _autoProbeCheck.Location = new Point(12, 104);

        _watchdogCheck.Text = i18N.Translate("Watchdog: restart the tunnel when the server stops answering");
        _watchdogCheck.AutoSize = true;
        _watchdogCheck.Location = new Point(12, 128);

        _intervalBox.Location = new Point(470, 127);
        _intervalBox.Size = new Size(60, 23);
        _intervalBox.Minimum = 10;
        _intervalBox.Maximum = 600;
        var intervalLabel = new Label { Text = i18N.Translate("every (s)"), AutoSize = true, Location = new Point(534, 130) };

        _mtuBox.Location = new Point(470, 55);
        _mtuBox.Size = new Size(60, 23);
        _mtuBox.Minimum = 1280;
        _mtuBox.Maximum = 1500;
        _mtuBox.Increment = 10;
        var mtuLabel = new Label { Text = i18N.Translate("TUN MTU"), AutoSize = true, Location = new Point(400, 58) };

        _killSwitchCheck.Text = i18N.Translate("Kill switch: while started, only Netrix may reach the internet");
        _killSwitchCheck.AutoSize = true;
        _killSwitchCheck.Location = new Point(12, 152);

        _autoProfileCheck.Text = i18N.Translate("Start a profile when its game runs, stop it when the game exits");
        _autoProfileCheck.AutoSize = true;
        _autoProfileCheck.Location = new Point(12, 176);

        _rulesBox.Location = new Point(400, 150);
        _rulesBox.Size = new Size(200, 46);
        _rulesBox.Multiline = true;
        _rulesBox.ScrollBars = ScrollBars.Vertical;

        var rulesLabel = new Label
        {
            Text = i18N.Translate("game.exe=Profile, one per line"),
            AutoSize = true,
            Location = new Point(400, 130),
            Font = new Font("Segoe UI", 8.25f)
        };

        _testPathButton.Text = i18N.Translate("Test path");
        _testPathButton.Location = new Point(610, 8);
        _testPathButton.Size = new Size(90, 26);
        _testPathButton.Click += async (_, _) => await TestPathAsync();

        _useBestButton.Text = i18N.Translate("Use best");
        _useBestButton.Location = new Point(706, 8);
        _useBestButton.Size = new Size(90, 26);
        _useBestButton.Click += (_, _) => UseBest();

        _presetButton.Text = i18N.Translate("Gaming preset");
        _presetButton.Location = new Point(610, 42);
        _presetButton.Size = new Size(186, 26);
        _presetButton.Click += (_, _) => ApplyPreset();

        _saveButton.Text = i18N.Translate("Save");
        _saveButton.Location = new Point(610, 168);
        _saveButton.Size = new Size(90, 28);
        _saveButton.Click += async (_, _) => await SaveAsync();

        _closeButton.Text = i18N.Translate("Close");
        _closeButton.Location = new Point(706, 168);
        _closeButton.Size = new Size(90, 28);
        _closeButton.DialogResult = DialogResult.Cancel;

        options.Controls.AddRange(new Control[]
        {
            _pathLabel, _statusLabel, _regionCheck, _jitterCheck, _autoProbeCheck, _watchdogCheck, _intervalBox,
            intervalLabel, _mtuBox, mtuLabel, _killSwitchCheck, _autoProfileCheck, _rulesBox, rulesLabel,
            _testPathButton, _useBestButton, _presetButton, _saveButton, _closeButton
        });

        Controls.Add(_grid);
        Controls.Add(options);
        CancelButton = _closeButton;

        Tips.Create(this,
            (_regionCheck, "Look the server host up in the bundled GeoLite2 database. Off: the column stays empty."),
            (_jitterCheck, "A path test connects a few times and reports the average round trip, the mean difference between samples (jitter) and how many attempts never answered (loss)."),
            (_autoProbeCheck, "Run a path test when the window opens, so the numbers are current."),
            (_watchdogCheck, "While the tunnel runs, check that the server still answers every N seconds. After two failures the tunnel is restarted."),
            (_killSwitchCheck, "Set the firewall's outbound default to block and allow only Netrix, so traffic that would bypass a dead tunnel is dropped instead of leaking the real address. It also blocks apps a mode deliberately lets bypass the tunnel. Restored on Stop and at the next start."),
            (_autoProfileCheck, "Watch for the configured game processes and start the matching profile, then stop it when the game exits."),
            (_rulesBox, "One rule per line, game executable then the profile name: cs2.exe=CS2 Europe"),
            (_mtuBox, "Tunnel adapter MTU. 1500 is the default; lower it to 1400 when game UDP fragments on mobile or CGNAT links."),
            (_useBestButton, "Select the server with the lowest delay in the main window."),
            (_presetButton, "Set the MTU to 1400, enable the watchdog and the path test. Nothing is saved until you press Save."));

        i18N.TranslateForm(this);
    }

    #endregion

    #region Data

    private void LoadServers()
    {
        _grid.Rows.Clear();

        foreach (var server in Global.Settings.Server)
        {
            var index = _grid.Rows.Add(server.Remark, server.Group, string.Empty,
                server.Delay >= 0 ? server.Delay.ToString() : "-", string.Empty);
            _grid.Rows[index].Tag = server;
        }

        if (_regionCheck.Checked)
            _ = RefreshCountriesAsync();

        RefreshHistory();
    }

    private async Task RefreshCountriesAsync()
    {
        foreach (DataGridViewRow row in _grid.Rows)
        {
            if (row.Tag is not Server server)
                continue;

            var country = await GamingService.CountryAsync(server);
            if (row.Index >= 0 && row.Index < _grid.Rows.Count)
                _grid.Rows[row.Index].Cells["Country"].Value = country;
        }
    }

    private void RefreshHistory()
    {
        foreach (DataGridViewRow row in _grid.Rows)
        {
            if (row.Tag is not Server server)
                continue;

            row.Cells["History"].Value = GamingService.Sparkline(GamingService.HistoryOf(server));
            row.Cells["Delay"].Value = server.Delay >= 0 ? server.Delay.ToString() : "-";
        }
    }

    #endregion

    #region Settings

    private void LoadSettings()
    {
        _regionCheck.Checked = Config.ShowRegion;
        _jitterCheck.Checked = Config.SampleJitter;
        _autoProbeCheck.Checked = Config.AutoProbe;
        _watchdogCheck.Checked = Config.Watchdog;
        _intervalBox.Value = Math.Clamp(Config.WatchdogIntervalSeconds, 10, 600);
        _mtuBox.Value = Math.Clamp(Config.TunMtu, 1280, 1500);
        _killSwitchCheck.Checked = Config.KillSwitch;
        _autoProfileCheck.Checked = Config.AutoProfile;
        _rulesBox.Lines = Config.AutoProfileRules
            .Select(rule => $"{rule.Process}={rule.Profile}")
            .ToArray();

        UpdateKillSwitchStatus();
    }

    private bool ReadRules(out List<GamingRule> rules)
    {
        rules = new List<GamingRule>();

        foreach (var line in _rulesBox.Lines)
        {
            if (string.IsNullOrWhiteSpace(line))
                continue;

            var split = line.IndexOf('=');
            if (split <= 0 || split == line.Length - 1)
            {
                MessageBoxX.Show(i18N.TranslateFormat("The rule \"{0}\" must be game.exe=Profile", line.Trim()),
                    Enums.LogLevel.WARNING);
                return false;
            }

            rules.Add(new GamingRule
            {
                Process = line[..split].Trim(),
                Profile = line[(split + 1)..].Trim()
            });
        }

        return true;
    }

    private async Task SaveAsync()
    {
        if (!ReadRules(out var rules))
            return;

        Config.ShowRegion = _regionCheck.Checked;
        Config.SampleJitter = _jitterCheck.Checked;
        Config.AutoProbe = _autoProbeCheck.Checked;
        Config.Watchdog = _watchdogCheck.Checked;
        Config.WatchdogIntervalSeconds = (int)_intervalBox.Value;
        Config.TunMtu = (int)_mtuBox.Value;
        Config.AutoProfile = _autoProfileCheck.Checked;
        Config.AutoProfileRules = rules;

        await Configuration.SaveAsync();
        GamingService.Apply();

        Log.Information("Gaming settings saved: mtu={Mtu}, watchdog={Watchdog}, killSwitch={Kill}, autoProfile={Auto}",
            Config.TunMtu, Config.Watchdog, Config.KillSwitch, Config.AutoProfile);

        MessageBoxX.Show(i18N.Translate("Saved. The MTU is applied to the running tunnel when it is up."));
    }

    /// <summary>
    ///     Say what the kill switch is doing: engaged, waiting for the next Start, unavailable because of the
    ///     hotspot, or failed with a reason. Silence was the previous behaviour and it hid a real hole.
    /// </summary>
    private void UpdateKillSwitchStatus()
    {
        if (!Config.KillSwitch)
            _killStatusLabel.Text = i18N.Translate("Kill switch: off");
        else if (GamingService.KillSwitchSkipReason is { } reason)
            _killStatusLabel.Text = i18N.TranslateFormat("Kill switch: unavailable ({0})", reason);
        else if (KillSwitch.IsEngaged)
            _killStatusLabel.Text = i18N.Translate("Kill switch: engaged");
        else if (KillSwitch.LastError is { } error)
            _killStatusLabel.Text = i18N.TranslateFormat("Kill switch: not engaged ({0})", error);
        else
            _killStatusLabel.Text = i18N.Translate("Kill switch: on, engages on the next Start");
    }

    private void ApplyPreset()
    {
        _mtuBox.Value = 1400;
        _watchdogCheck.Checked = true;
        _intervalBox.Value = 30;
        _jitterCheck.Checked = true;
        _autoProbeCheck.Checked = true;

        MessageBoxX.Show(i18N.Translate(
            "MTU 1400, watchdog every 30 s, path test with jitter: the usual stable configuration for game traffic. Press Save to keep it."));
    }

    #endregion

    #region Actions

    private async Task TestPathAsync()
    {
        if (_busy)
            return;

        _busy = true;
        _testPathButton.Enabled = false;
        _pathLabel.Text = i18N.Translate("Testing the path...");

        try
        {
            var attempts = Config.SampleJitter ? 12 : 4;
            var sample = await GamingService.MeasureAsync(attempts);

            _pathLabel.Text = sample.Ok
                ? i18N.TranslateFormat("Current path: {0} ms average, {1} ms jitter, {2}% loss ({3} probes)",
                    sample.Average, sample.Jitter, sample.LossPercent, sample.Attempts)
                : i18N.Translate("Current path: no probe answered");

            _statusLabel.Text = sample.Ok
                ? i18N.TranslateFormat("Fastest probe {0} ms. Measured while the tunnel is {1}.", sample.Min,
                    MainControllerIsUp() ? i18N.Translate("up") : i18N.Translate("down"))
                : string.Empty;
        }
        finally
        {
            _busy = false;
            _testPathButton.Enabled = true;
        }
    }

    private static bool MainControllerIsUp()
    {
        return Controllers.MainController.ModeController != null || Controllers.MainController.ServerController != null;
    }

    private void UseSelected()
    {
        if (_grid.CurrentRow?.Tag is Server server)
            Global.MainForm.SelectServerFromGaming(server);
    }

    private void UseBest()
    {
        var best = GamingService.PickBest(Global.Settings.Server);
        if (best == null)
        {
            MessageBoxX.Show(i18N.Translate("Test the servers first, the delay column is empty"));
            return;
        }

        Global.MainForm.SelectServerFromGaming(best);
        MessageBoxX.Show(i18N.TranslateFormat("Selected {0}", best.Remark));
    }

    #endregion

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        base.OnFormClosed(e);
        GamingService.Apply();
    }
}
