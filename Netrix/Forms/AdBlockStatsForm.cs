using Netrix.Properties;
using Netrix.Services;
using Netrix.Utils;

namespace Netrix.Forms;

/// <summary>
///     What the DNS service actually refused: totals, the names refused most often and the most recent
///     lookups. The devices on the hotspot resolve through the same service, so their traffic shows up here
///     too, without a way to tell which device asked (the forwarder presents them as loopback).
/// </summary>
[Fody.ConfigureAwait(true)]
public class AdBlockStatsForm : Form
{
    private readonly Label _summary = new();
    private readonly Label _detail = new();

    private readonly DataGridView _domains = new();
    private readonly DataGridView _recent = new();

    private readonly Button _refreshButton = new();
    private readonly Button _resetButton = new();
    private readonly Button _copyButton = new();
    private readonly Button _closeButton = new();
    private readonly CheckBox _autoCheck = new();

    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 2000 };

    private DnsStats? _stats;
    private bool _busy;

    public AdBlockStatsForm()
    {
        Text = i18N.Translate("DNS statistics");
        Icon = Resources.icon;
        ShowIcon = false;
        StartPosition = FormStartPosition.CenterParent;
        MinimumSize = new Size(560, 380);
        ClientSize = new Size(780, 520);

        var area = Screen.FromControl(this).WorkingArea;
        Size = new Size(Math.Min(860, area.Width - 80), Math.Min(600, area.Height - 80));

        _summary.Dock = DockStyle.Top;
        _summary.Height = 26;
        _summary.Font = new Font("Segoe UI Semibold", 11f);
        _summary.Text = i18N.Translate("Reading the counters...");

        _detail.Dock = DockStyle.Top;
        _detail.Height = 20;
        _detail.ForeColor = SystemColors.GrayText;
        _detail.Font = new Font("Segoe UI", 8.25f);
        _detail.Text = i18N.Translate("Counters start with the tunnel. The hotspot's devices resolve through the same service.");

        var header = new Panel { Dock = DockStyle.Top, Height = 56, Padding = new Padding(14, 8, 14, 4) };
        header.Controls.Add(_detail);
        header.Controls.Add(_summary);

        _domains.Dock = DockStyle.Fill;
        _domains.ReadOnly = true;
        _domains.AllowUserToAddRows = false;
        _domains.AllowUserToDeleteRows = false;
        _domains.AllowUserToResizeRows = false;
        _domains.RowHeadersVisible = false;
        _domains.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        _domains.MultiSelect = false;
        _domains.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        _domains.Columns.Add(new DataGridViewTextBoxColumn { Name = "Domain", HeaderText = i18N.Translate("Refused domain"), FillWeight = 100 });
        _domains.Columns.Add(new DataGridViewTextBoxColumn { Name = "Count", HeaderText = i18N.Translate("Times"), FillWeight = 18 });

        _recent.Dock = DockStyle.Fill;
        _recent.ReadOnly = true;
        _recent.AllowUserToAddRows = false;
        _recent.AllowUserToDeleteRows = false;
        _recent.AllowUserToResizeRows = false;
        _recent.RowHeadersVisible = false;
        _recent.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        _recent.MultiSelect = false;
        _recent.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        _recent.Columns.Add(new DataGridViewTextBoxColumn { Name = "Time", HeaderText = i18N.Translate("Time"), FillWeight = 20 });
        _recent.Columns.Add(new DataGridViewTextBoxColumn { Name = "Query", HeaderText = i18N.Translate("Lookup"), FillWeight = 100 });
        _recent.Columns.Add(new DataGridViewTextBoxColumn { Name = "Status", HeaderText = i18N.Translate("Result"), FillWeight = 25 });

        var tables = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Padding = new Padding(14, 0, 14, 8) };
        tables.RowStyles.Add(new RowStyle(SizeType.Percent, 58f));
        tables.RowStyles.Add(new RowStyle(SizeType.Percent, 42f));
        tables.Controls.Add(_domains, 0, 0);
        tables.Controls.Add(_recent, 0, 1);

        _refreshButton.Text = i18N.Translate("Refresh");
        _refreshButton.AutoSize = true;
        _refreshButton.MinimumSize = new Size(100, 28);
        _refreshButton.Click += async (_, _) => await RefreshAsync();

        _resetButton.Text = i18N.Translate("Reset counters");
        _resetButton.AutoSize = true;
        _resetButton.MinimumSize = new Size(120, 28);
        _resetButton.Click += async (_, _) =>
        {
            AdBlockService.ResetDnsStats();
            await RefreshAsync();
        };

        _copyButton.Text = i18N.Translate("Copy");
        _copyButton.AutoSize = true;
        _copyButton.MinimumSize = new Size(90, 28);
        _copyButton.Click += (_, _) => Copy();

        _closeButton.Text = i18N.Translate("Close");
        _closeButton.AutoSize = true;
        _closeButton.MinimumSize = new Size(90, 28);
        _closeButton.DialogResult = DialogResult.Cancel;

        _autoCheck.Text = i18N.Translate("Auto");
        _autoCheck.AutoSize = true;
        _autoCheck.Margin = new Padding(8, 8, 8, 0);
        _autoCheck.CheckedChanged += (_, _) => _timer.Enabled = _autoCheck.Checked;

        var actions = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 46,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            Padding = new Padding(14, 10, 14, 8)
        };
        actions.Controls.Add(_closeButton);
        actions.Controls.Add(_copyButton);
        actions.Controls.Add(_resetButton);
        actions.Controls.Add(_refreshButton);
        actions.Controls.Add(_autoCheck);

        Controls.Add(tables);
        Controls.Add(actions);
        Controls.Add(header);
        CancelButton = _closeButton;

        Tips.Create(this,
            (_domains, "Names the DNS service refused, most frequent first. A device on the hotspot shows up here too, without its own address: the tunnel forwards every lookup from loopback."),
            (_recent, "Newest first. Refused lookups are marked; the rest were answered through the tunnel's resolver."),
            (_autoCheck, "Refresh every two seconds while this window is open."),
            (_resetButton, "Set the counters back to zero, for example before testing one device."));

        _timer.Tick += async (_, _) => await RefreshAsync();
        Load += async (_, _) => await RefreshAsync();
        FormClosed += (_, _) => _timer.Dispose();
    }

    private async Task RefreshAsync()
    {
        if (_busy || IsDisposed)
            return;

        _busy = true;
        _refreshButton.Enabled = false;

        try
        {
            _stats = await AdBlockService.ReadDnsStatsAsync();

            // the window can be closed while the snapshot is being written
            if (!IsDisposed)
                Render();
        }
        finally
        {
            _busy = false;

            if (!IsDisposed)
                _refreshButton.Enabled = true;
        }
    }

    private void Render()
    {
        var stats = _stats;
        if (stats == null)
        {
            _summary.Text = i18N.Translate("The DNS service has not run in this process yet, start the tunnel");
            _summary.ForeColor = Color.Firebrick;
            _domains.Rows.Clear();
            _recent.Rows.Clear();
            return;
        }

        _summary.ForeColor = stats.Total == 0 ? SystemColors.ControlText : Color.SeaGreen;
        _summary.Text = stats.Total == 0
            ? i18N.Translate("No lookup answered in this session, start the tunnel if it is stopped")
            : i18N.TranslateFormat("{0:N0} lookups, {1:N0} refused ({2:0.0} %)", stats.Total, stats.Blocked,
                stats.BlockedPercent);

        _detail.Text = i18N.TranslateFormat("Since {0} · {1:N0} rules in the list",
            FormatTime(stats.Started), AdBlockService.Config.LastRuleCount);

        _domains.Rows.Clear();
        foreach (var domain in stats.Domains)
            _domains.Rows.Add(domain.Name, domain.Count.ToString("N0"));

        _recent.Rows.Clear();
        foreach (var query in stats.Recent.AsEnumerable().Reverse().Take(300))
        {
            var index = _recent.Rows.Add(FormatTime(query.Time), query.Name,
                query.Blocked ? i18N.Translate("refused") : i18N.Translate("answered"));
            _recent.Rows[index].Cells["Status"].Style.ForeColor = query.Blocked ? Color.Firebrick : Color.SeaGreen;
        }
    }

    private static string FormatTime(string value)
    {
        return DateTime.TryParse(value, out var parsed)
            ? parsed.ToLocalTime().ToString("HH:mm:ss")
            : value;
    }

    private void Copy()
    {
        if (_stats == null)
            return;

        var text = new System.Text.StringBuilder();
        text.AppendLine(_summary.Text);
        text.AppendLine(_detail.Text);
        text.AppendLine();

        foreach (var domain in _stats.Domains)
            text.AppendLine($"{domain.Count,6}  {domain.Name}");

        try
        {
            Clipboard.SetText(text.ToString());
        }
        catch (Exception)
        {
            // the clipboard can be locked by another process
        }
    }
}
