using Diag = Netrix.Services.Diagnostics;
using Netrix.Properties;
using Netrix.Services;
using Netrix.Utils;

namespace Netrix.Forms;

/// <summary>
///     The four checks with their result and duration, in a window that can be read, copied and re-run. The
///     message box it replaces wrapped the lines and had no way to get the text out.
/// </summary>
[Fody.ConfigureAwait(true)]
public class DiagnosticsForm : Form
{
    private readonly DataGridView _grid = new();
    private readonly Label _summary = new();
    private readonly Label _hint = new();

    private readonly Button _runButton = new();
    private readonly Button _copyButton = new();
    private readonly Button _closeButton = new();

    private IReadOnlyList<Diag.Result> _results = Array.Empty<Diag.Result>();
    private bool _running;

    public DiagnosticsForm()
    {
        Text = i18N.Translate("Diagnostics");
        Icon = Resources.icon;
        ShowIcon = false;
        StartPosition = FormStartPosition.CenterParent;
        MinimumSize = new Size(520, 300);
        ClientSize = new Size(760, 360);

        var area = Screen.FromControl(this).WorkingArea;
        Size = new Size(Math.Min(820, area.Width - 80), Math.Min(420, area.Height - 80));

        _grid.Dock = DockStyle.Fill;
        _grid.ReadOnly = true;
        _grid.AllowUserToAddRows = false;
        _grid.AllowUserToDeleteRows = false;
        _grid.AllowUserToResizeRows = false;
        _grid.RowHeadersVisible = false;
        _grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        _grid.MultiSelect = false;
        _grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        _grid.ColumnHeadersVisible = false;
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Status", FillWeight = 22 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Check", FillWeight = 50 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Detail", FillWeight = 120 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Time", FillWeight = 18 });
        _grid.CellDoubleClick += (_, e) =>
        {
            if (e.RowIndex >= 0)
                _ = CopyAsync();
        };

        var header = new Panel { Dock = DockStyle.Top, Height = 62, Padding = new Padding(14, 8, 14, 4) };

        _summary.AutoSize = false;
        _summary.Dock = DockStyle.Top;
        _summary.Height = 26;
        _summary.Font = new Font("Segoe UI Semibold", 11f);
        _summary.Text = i18N.Translate("Running the checks...");

        _hint.Dock = DockStyle.Top;
        _hint.Height = 20;
        _hint.ForeColor = SystemColors.GrayText;
        _hint.Font = new Font("Segoe UI", 8.25f);
        _hint.Text = i18N.Translate("DNS, ad blocker, server connection and a real HTTPS request, each with its duration.");

        header.Controls.Add(_hint);
        header.Controls.Add(_summary);

        _runButton.Text = i18N.Translate("Run again");
        _runButton.AutoSize = true;
        _runButton.MinimumSize = new Size(100, 28);
        _runButton.Click += async (_, _) => await RunAsync();

        _copyButton.Text = i18N.Translate("Copy");
        _copyButton.AutoSize = true;
        _copyButton.MinimumSize = new Size(90, 28);
        _copyButton.Click += async (_, _) => await CopyAsync();

        _closeButton.Text = i18N.Translate("Close");
        _closeButton.AutoSize = true;
        _closeButton.MinimumSize = new Size(90, 28);
        _closeButton.DialogResult = DialogResult.Cancel;

        var actions = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 44,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            Padding = new Padding(14, 8, 14, 8)
        };
        actions.Controls.Add(_closeButton);
        actions.Controls.Add(_copyButton);
        actions.Controls.Add(_runButton);

        var body = new Panel { Dock = DockStyle.Fill, Padding = new Padding(14, 0, 14, 8) };
        body.Controls.Add(_grid);

        Controls.Add(body);
        Controls.Add(actions);
        Controls.Add(header);
        CancelButton = _closeButton;

        Tips.Create(this,
            (_runButton, "Run the four checks again, for example after changing the server or the DNS settings."),
            (_copyButton, "Copy the results as text, for a support request or an issue."),
            (_grid, "Double-click a row to copy the results."));

        Load += async (_, _) => await RunAsync();
    }

    private async Task RunAsync()
    {
        if (_running)
            return;

        _running = true;
        _runButton.Enabled = false;
        _summary.Text = i18N.Translate("Running the checks...");
        _summary.ForeColor = SystemColors.ControlText;
        _grid.Rows.Clear();

        try
        {
            _results = await Diag.RunAsync();

            foreach (var result in _results)
            {
                var index = _grid.Rows.Add(result.Ok ? i18N.Translate("OK") : i18N.Translate("FAILED"),
                    result.Name, result.Detail, $"{result.Milliseconds} ms");
                _grid.Rows[index].Cells["Status"].Style.ForeColor = result.Ok ? Color.SeaGreen : Color.Firebrick;
                _grid.Rows[index].Cells["Status"].Style.Font = new Font("Segoe UI Semibold", 9f);
            }

            var failed = _results.Count(result => !result.Ok);
            _summary.Text = failed == 0
                ? i18N.TranslateFormat("Everything answered ({0} checks)", _results.Count)
                : i18N.TranslateFormat("{0} of {1} checks failed", failed, _results.Count);
            _summary.ForeColor = failed == 0 ? Color.SeaGreen : Color.Firebrick;
        }
        catch (Exception e)
        {
            _summary.Text = e.Message;
            _summary.ForeColor = Color.Firebrick;
        }
        finally
        {
            _running = false;
            _runButton.Enabled = true;
        }
    }

    private async Task CopyAsync()
    {
        if (_results.Count == 0)
            return;

        var text = $"{Text}: {_summary.Text}{Environment.NewLine}{Environment.NewLine}{Diag.Format(_results)}";
        try
        {
            Clipboard.SetText(text);
        }
        catch (Exception)
        {
            // the clipboard can be locked by another process; nothing to do about it here
        }

        await Task.CompletedTask;
    }
}
