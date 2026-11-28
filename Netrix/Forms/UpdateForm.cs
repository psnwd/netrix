using System.Text;
using System.Text.RegularExpressions;
using Netrix.Properties;
using Netrix.Utils;
using Netrix.Controllers;

namespace Netrix.Forms;

/// <summary>
///     "Update available" with the release notes in a scrollable box. The notes used to be an argument to
///     MessageBox, which makes the window as large as the text: a normal changelog section is taller than the
///     screen. This dialog is sized from the working area, word wraps, scrolls and can be resized.
/// </summary>
[Fody.ConfigureAwait(true)]
public class UpdateForm : Form
{
    private readonly RichTextBox _notes = new();
    private readonly Label _title = new();
    private readonly Label _version = new();

    private readonly Button _installButton = new();
    private readonly Button _releaseButton = new();
    private readonly Button _laterButton = new();

    public UpdateForm(string currentVersion, string newVersion, string notes)
    {
        Text = i18N.Translate("Update available");
        FormBorderStyle = FormBorderStyle.Sizable;
        StartPosition = FormStartPosition.CenterParent;
        ShowIcon = false;
        Icon = Resources.icon;

        _title.Text = i18N.TranslateFormat("Netrix {0} is available", newVersion);
        _title.Font = new Font("Segoe UI Semibold", 12f);
        _title.AutoSize = true;
        _title.Location = new Point(16, 14);

        _version.Text = i18N.TranslateFormat("You are on {0}. The installer restarts Netrix and keeps data and modes.", currentVersion);
        _version.ForeColor = SystemColors.GrayText;
        _version.AutoSize = true;
        _version.Location = new Point(16, 42);

        _notes.ReadOnly = true;
        _notes.Dock = DockStyle.Fill;
        _notes.BorderStyle = BorderStyle.FixedSingle;
        _notes.BackColor = SystemColors.Window;
        _notes.WordWrap = true;
        _notes.DetectUrls = false;
        _notes.ScrollBars = RichTextBoxScrollBars.Vertical;
        _notes.Font = new Font("Segoe UI", 9f);

        var body = new Panel { Dock = DockStyle.Fill, Padding = new Padding(16, 68, 16, 8) };
        body.Controls.Add(_notes);

        _installButton.Text = i18N.Translate("Download and install");
        _installButton.DialogResult = DialogResult.OK;
        _installButton.Size = new Size(150, 30);

        _releaseButton.Text = i18N.Translate("Release page");
        _releaseButton.Size = new Size(110, 30);
        _releaseButton.Click += (_, _) => Netrix.Utils.Utils.Open(UpdateChecker.LatestVersionUrl ?? ReleasesUrl);

        _laterButton.Text = i18N.Translate("Later");
        _laterButton.DialogResult = DialogResult.Cancel;
        _laterButton.Size = new Size(80, 30);

        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            FlowDirection = FlowDirection.RightToLeft,
            Height = 46,
            Padding = new Padding(16, 8, 16, 8)
        };
        buttons.Controls.Add(_installButton);
        buttons.Controls.Add(_releaseButton);
        buttons.Controls.Add(_laterButton);

        Controls.Add(body);
        Controls.Add(buttons);
        Controls.Add(_title);
        Controls.Add(_version);

        AcceptButton = _installButton;
        CancelButton = _laterButton;

        // sized from the screen it opens on, so a long changelog never overflows the desktop
        var area = Screen.FromControl(this).WorkingArea;
        MinimumSize = new Size(460, 340);
        Size = new Size(Math.Min(760, area.Width - 80), Math.Min(620, area.Height - 80));

        Fill(notes);
        _notes.SelectionStart = 0;
        _notes.SelectionLength = 0;
    }

    private static string ReleasesUrl => $"https://github.com/{UpdateChecker.Owner}/{UpdateChecker.Repo}/releases";

    /// <summary>
    ///     Render the markdown of a release section as readable text: headings bold, no markers, bullets with
    ///     a dot. Anything unrecognised is shown as written rather than dropped.
    /// </summary>
    private void Fill(string markdown)
    {
        _notes.Clear();

        foreach (var raw in markdown.Replace("\r\n", "\n").Split('\n'))
        {
            var line = raw.TrimEnd();
            if (line.Length == 0)
            {
                _notes.AppendText(Environment.NewLine);
                continue;
            }

            var heading = Regex.Match(line, @"^(#{1,6})\s*(.*)$");
            if (heading.Success)
            {
                Append(heading.Groups[2].Value, bold: true, colour: heading.Groups[1].Length <= 2
                    ? SystemColors.ControlText
                    : SystemColors.Highlight, size: heading.Groups[1].Length <= 2 ? 10.5f : 9.5f);
                continue;
            }

            var bullet = Regex.Match(line, @"^\s*[-*]\s+(.*)$");
            if (bullet.Success)
            {
                _notes.AppendText("  ");
                Append("• ", bold: false, colour: SystemColors.GrayText);
                Append(Inline(bullet.Groups[1].Value), bold: false, colour: SystemColors.ControlText);
                continue;
            }

            Append(Inline(line), bold: false, colour: SystemColors.ControlText);
        }
    }

    private void Append(string text, bool bold, Color colour, float size = 9f)
    {
        _notes.SelectionStart = _notes.TextLength;
        _notes.SelectionLength = 0;
        _notes.SelectionFont = new Font("Segoe UI", size, bold ? FontStyle.Bold : FontStyle.Regular);
        _notes.SelectionColor = colour;
        _notes.AppendText(text + Environment.NewLine);
    }

    /// <summary>
    ///     Strip the inline markers a release section uses, but keep the words
    /// </summary>
    internal static string Inline(string text)
    {
        var builder = new StringBuilder(text);

        builder.Replace("**", string.Empty);
        builder.Replace("__", string.Empty);
        builder.Replace("`", string.Empty);
        builder.Replace("| :- | :- |", string.Empty);

        // [text](url) -> text (url); the link is still useful in a plain box
        var result = Regex.Replace(builder.ToString(), @"\[([^\]]+)\]\(([^)]+)\)", "$1 ($2)");

        // a stray leading marker left by a list format we do not know
        return result.TrimStart('#', '>', ' ');
    }
}
