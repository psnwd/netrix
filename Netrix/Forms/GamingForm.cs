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
        ClientSize = new Size(880, 700);
        MinimumSize = new Size(760, 620);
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
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Server", HeaderText = "Server", FillWeight = 120 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Group", HeaderText = "Group", FillWeight = 50 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Country", HeaderText = "Country", FillWeight = 35 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Delay", HeaderText = "Delay (ms)", FillWeight = 45 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "History", HeaderText = "History", FillWeight = 60 });
        _grid.DoubleClick += (_, _) => UseSelected();

        // the whole options block is a table: fixed rows and two columns, so a longer label in one
        // language can never sit on top of a control in the other column
        var table = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 9,
            Margin = new Padding(0)
        };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55f));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45f));
        foreach (var height in new[] { 24, 20, 30, 30, 30, 30, 78, 30, 24 })
            table.RowStyles.Add(new RowStyle(SizeType.Absolute, height));

        _pathLabel.Dock = DockStyle.Fill;
        _pathLabel.Font = new Font("Segoe UI Semibold", 10f);
        _pathLabel.TextAlign = ContentAlignment.MiddleLeft;
        _pathLabel.Text = i18N.Translate("Current path: not measured");
        table.Controls.Add(_pathLabel, 0, 0);
        table.SetColumnSpan(_pathLabel, 2);

        _statusLabel.Dock = DockStyle.Fill;
        _statusLabel.ForeColor = SystemColors.GrayText;
        _statusLabel.Font = new Font("Segoe UI", 8.25f);
        _statusLabel.TextAlign = ContentAlignment.MiddleLeft;
        table.Controls.Add(_statusLabel, 0, 1);
        table.SetColumnSpan(_statusLabel, 2);

        _regionCheck.Text = i18N.Translate("Show the country of each server");
        _regionCheck.AutoSize = true;
        _regionCheck.Anchor = AnchorStyles.Left;
        table.Controls.Add(_regionCheck, 0, 2);

        var mtuLabel = new Label
        {
            Text = i18N.Translate("TUN MTU"),
            AutoSize = true,
            Anchor = AnchorStyles.Left,
            Margin = new Padding(0, 0, 8, 0)
        };
        _mtuBox.Width = 64;
        _mtuBox.Anchor = AnchorStyles.Left;
        _mtuBox.Minimum = 1280;
        _mtuBox.Maximum = 1500;
        _mtuBox.Increment = 10;
        var mtuPanel = Row(mtuLabel, _mtuBox);
        table.Controls.Add(mtuPanel, 1, 2);

        _jitterCheck.Text = i18N.Translate("Also read jitter and loss on every path test");
        _jitterCheck.AutoSize = true;
        _jitterCheck.Anchor = AnchorStyles.Left;
        table.Controls.Add(_jitterCheck, 0, 3);

        _autoProbeCheck.Text = i18N.Translate("Test the path when this window opens");
        _autoProbeCheck.AutoSize = true;
        _autoProbeCheck.Anchor = AnchorStyles.Left;
        table.Controls.Add(_autoProbeCheck, 0, 4);

        _watchdogCheck.Text = i18N.Translate("Watchdog: restart the tunnel when the server stops answering");
        _watchdogCheck.AutoSize = true;
        _watchdogCheck.Anchor = AnchorStyles.Left;
        table.Controls.Add(_watchdogCheck, 0, 5);

        var intervalLabel = new Label
        {
            Text = i18N.Translate("every (s)"),
            AutoSize = true,
            Anchor = AnchorStyles.Left,
            Margin = new Padding(0, 0, 8, 0)
        };
        _intervalBox.Width = 64;
        _intervalBox.Anchor = AnchorStyles.Left;
        _intervalBox.Minimum = 10;
        _intervalBox.Maximum = 600;
        table.Controls.Add(Row(intervalLabel, _intervalBox), 1, 5);

        _autoProfileCheck.Text = i18N.Translate("Start a profile when its game runs, stop it when the game exits");
        _autoProfileCheck.AutoSize = true;
        _autoProfileCheck.Anchor = AnchorStyles.Left;
        table.Controls.Add(_autoProfileCheck, 0, 6);

        var rulesLabel = new Label
        {
            Text = i18N.Translate("game.exe=Profile, one per line"),
            Dock = DockStyle.Top,
            Height = 18,
            Font = new Font("Segoe UI", 8.25f)
        };
        _rulesBox.Dock = DockStyle.Fill;
        _rulesBox.Multiline = true;
        _rulesBox.ScrollBars = ScrollBars.Vertical;
        var rulesPanel = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0, 2, 0, 2) };
        rulesPanel.Controls.Add(_rulesBox);
        rulesPanel.Controls.Add(rulesLabel);
        table.Controls.Add(rulesPanel, 1, 6);

        _killSwitchCheck.Text = i18N.Translate("Kill switch: while started, only Netrix may reach the internet");
        _killSwitchCheck.AutoSize = true;
        _killSwitchCheck.Anchor = AnchorStyles.Left;
        table.Controls.Add(_killSwitchCheck, 0, 7);
        table.SetColumnSpan(_killSwitchCheck, 2);

        _killStatusLabel.Dock = DockStyle.Fill;
        _killStatusLabel.ForeColor = SystemColors.GrayText;
        _killStatusLabel.Font = new Font("Segoe UI", 8.25f);
        _killStatusLabel.TextAlign = ContentAlignment.MiddleLeft;
        table.Controls.Add(_killStatusLabel, 0, 8);
        table.SetColumnSpan(_killStatusLabel, 2);

        var actions = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 42,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            Padding = new Padding(0, 6, 0, 0)
        };

        _testPathButton.Text = i18N.Translate("Test path");
        _testPathButton.AutoSize = true;
        _testPathButton.MinimumSize = new Size(96, 28);
        _testPathButton.Click += async (_, _) => await TestPathAsync();

        _useBestButton.Text = i18N.Translate("Use best");
        _useBestButton.AutoSize = true;
        _useBestButton.MinimumSize = new Size(96, 28);
        _useBestButton.Click += (_, _) => UseBest();

        _presetButton.Text = i18N.Translate("Gaming preset");
        _presetButton.AutoSize = true;
        _presetButton.MinimumSize = new Size(120, 28);
        _presetButton.Click += (_, _) => ApplyPreset();

        _saveButton.Text = i18N.Translate("Save");
        _saveButton.AutoSize = true;
        _saveButton.MinimumSize = new Size(96, 28);
        _saveButton.Click += async (_, _) => await SaveAsync();

        _closeButton.Text = i18N.Translate("Close");
        _closeButton.AutoSize = true;
        _closeButton.MinimumSize = new Size(96, 28);
        _closeButton.DialogResult = DialogResult.Cancel;

        // RightToLeft: the first one added ends up rightmost
        actions.Controls.Add(_closeButton);
        actions.Controls.Add(_saveButton);
        actions.Controls.Add(_presetButton);
        actions.Controls.Add(_useBestButton);
        actions.Controls.Add(_testPathButton);

        var options = new Panel { Dock = DockStyle.Bottom, Height = 344, Padding = new Padding(12, 6, 12, 8) };
        options.Controls.Add(table);
        options.Controls.Add(actions);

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

    /// <summary>
    ///     A label and a control side by side, filling one table cell
    /// </summary>
    private static FlowLayoutPanel Row(Control label, Control control)
    {
        var panel = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Margin = new Padding(0)
        };
        panel.Controls.Add(label);
        panel.Controls.Add(control);
        return panel;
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
