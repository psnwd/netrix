using System.Text;
using System.Text.RegularExpressions;

namespace Netrix.Forms;

/// <summary>
///     Renders the markdown of a GitHub release section into a <see cref="RichTextBox" />: headings, bullets,
///     ordered lists, quotes, rules, fenced code and simple tables, with inline bold, italic, code and links.
///     Small on purpose — this is a release note, not a document viewer, and it must never throw on something
///     it does not recognise (the line is then shown as written).
/// </summary>
internal static class MarkdownRenderer
{
    private const string BodyFont = "Segoe UI";
    private const string CodeFont = "Consolas";

    private static readonly Regex HeadingPattern = new(@"^(#{1,6})\s+(.*)$", RegexOptions.Compiled);
    private static readonly Regex BulletPattern = new(@"^(\s*)[-*+]\s+(.*)$", RegexOptions.Compiled);
    private static readonly Regex NumberPattern = new(@"^(\s*)(\d+)[.)]\s+(.*)$", RegexOptions.Compiled);
    private static readonly Regex RulePattern = new(@"^\s*(-{3,}|\*{3,}|_{3,})\s*$", RegexOptions.Compiled);
    private static readonly Regex QuotePattern = new(@"^\s*>\s?(.*)$", RegexOptions.Compiled);
    private static readonly Regex TableSeparatorPattern = new(@"^\s*\|?[\s:|-]+\|?\s*$", RegexOptions.Compiled);

    private static readonly Regex InlinePattern = new(
        @"(?<bold>\*\*|__)(?<boldText>.+?)\k<bold>" +
        @"|`(?<code>[^`]+)`" +
        @"|\[(?<linkText>[^\]]+)\]\((?<linkUrl>[^)]+)\)" +
        @"|(?<italic>\*|_)(?<italicText>[^*_\r\n]+)\k<italic>",
        RegexOptions.Compiled);

    /// <summary>
    ///     One piece of an inline run. Plain text is the piece between the markers.
    /// </summary>
    internal readonly record struct Span(string Text, bool Bold = false, bool Italic = false, bool Code = false,
        bool Link = false);

    public static void Render(RichTextBox box, string markdown)
    {
        box.Clear();
        box.DetectUrls = true;

        var inCodeBlock = false;

        foreach (var raw in markdown.Replace("\r\n", "\n").Split('\n'))
        {
            var line = raw.TrimEnd();

            if (line.TrimStart().StartsWith("```", StringComparison.Ordinal))
            {
                inCodeBlock = !inCodeBlock;
                continue;
            }

            if (inCodeBlock)
            {
                Append(box, line, new Span(line, Code: true), indent: 1, bullet: false);
                continue;
            }

            if (line.Length == 0)
            {
                box.AppendText(Environment.NewLine);
                continue;
            }

            if (RulePattern.IsMatch(line))
            {
                AppendRaw(box, new string('─', 48), italic: false, SystemColors.GrayText, italicFont: false);
                continue;
            }

            var heading = HeadingPattern.Match(line);
            if (heading.Success)
            {
                var level = heading.Groups[1].Length;
                var size = level switch
                {
                    1 => 14f,
                    2 => 12.5f,
                    3 => 11f,
                    _ => 10f
                };

                // a heading always starts on its own line, with a blank one before it except at the top
                if (box.TextLength > 0)
                    box.AppendText(Environment.NewLine);

                AppendLine(box, ParseInline(heading.Groups[2].Value), size, bold: true, SystemColors.ControlText,
                    indent: 0);
                continue;
            }

            var quote = QuotePattern.Match(line);
            if (quote.Success)
            {
                AppendLine(box, ParseInline(quote.Groups[1].Value), 9.5f, bold: false, SystemColors.GrayText, indent: 1);
                continue;
            }

            if (line.TrimStart().StartsWith('|'))
            {
                if (TableSeparatorPattern.IsMatch(line))
                    continue;

                var cells = line.Trim().Trim('|').Split('|').Select(cell => cell.Trim()).ToArray();
                AppendLine(box, ParseInline(string.Join("  ·  ", cells)), 9.5f, false, SystemColors.ControlText, 1);
                continue;
            }

            var bullet = BulletPattern.Match(line);
            if (bullet.Success)
            {
                Append(box, "\t", new Span(string.Empty), Level(bullet.Groups[1].Value), bullet: true);
                AppendLine(box, ParseInline(bullet.Groups[2].Value), 9.5f, bold: false, SystemColors.ControlText,
                    Level(bullet.Groups[1].Value), bullet: true);
                continue;
            }

            var numbered = NumberPattern.Match(line);
            if (numbered.Success)
            {
                var indent = Level(numbered.Groups[1].Value);
                Append(box, $"{numbered.Groups[2].Value}. ",
                    new Span($"{numbered.Groups[2].Value}. "), indent, bullet: true);
                AppendLine(box, ParseInline(numbered.Groups[3].Value), 9.5f, false, SystemColors.ControlText,
                    indent, bullet: true);
                continue;
            }

            AppendLine(box, ParseInline(line), 9.5f, false, SystemColors.ControlText, 0);
        }

        box.SelectionStart = 0;
        box.SelectionLength = 0;
    }

    private static int Level(string whitespace)
    {
        return Math.Min(3, whitespace.Replace("\t", "  ").Length / 2);
    }

    /// <summary>
    ///     Split a line into plain, bold, italic, code and link pieces
    /// </summary>
    internal static IReadOnlyList<Span> ParseInline(string text)
    {
        var spans = new List<Span>();
        var position = 0;

        foreach (Match match in InlinePattern.Matches(text))
        {
            if (match.Index > position)
                spans.Add(new Span(text[position..match.Index]));

            if (match.Groups["bold"].Success)
                spans.Add(new Span(match.Groups["boldText"].Value, Bold: true));
            else if (match.Groups["code"].Success)
                spans.Add(new Span(match.Groups["code"].Value, Code: true));
            else if (match.Groups["linkText"].Success)
                // the target stays visible: it is what DetectUrls turns into a clickable link
                spans.Add(new Span($"{match.Groups["linkText"].Value} ({match.Groups["linkUrl"].Value})",
                    Link: true));
            else if (match.Groups["italicText"].Success)
                spans.Add(new Span(match.Groups["italicText"].Value, Italic: true));

            position = match.Index + match.Length;
        }

        if (position < text.Length)
            spans.Add(new Span(text[position..]));

        return spans.Count == 0 ? new[] { new Span(string.Empty) } : spans;
    }

    private static void AppendLine(RichTextBox box, IReadOnlyList<Span> spans, float size, bool bold, Color colour,
        int indent, bool bullet = false)
    {
        var start = box.TextLength;

        if (bullet)
        {
            box.SelectionStart = box.TextLength;
            box.SelectionLength = 0;
            box.SelectionFont = new Font(BodyFont, size);
            box.SelectionColor = SystemColors.GrayText;
            box.AppendText(new string(' ', indent * 4) + "• ");
            start = box.TextLength;
        }
        else if (indent > 0)
        {
            box.AppendText(new string(' ', indent * 4));
            start = box.TextLength;
        }

        foreach (var span in spans)
            AppendSpan(box, span, size, bold, colour);

        box.AppendText(Environment.NewLine);

        if (indent > 0 && !bullet)
            AddIndent(box, start, indent);
    }

    private static void Append(RichTextBox box, string text, Span span, int indent, bool bullet)
    {
        AppendLine(box, new[] { span with { Text = text } }, 9.5f, false, SystemColors.ControlText, indent, bullet);
    }

    private static void AppendSpan(RichTextBox box, Span span, float size, bool bold, Color colour)
    {
        if (span.Text.Length == 0)
            return;

        box.SelectionStart = box.TextLength;
        box.SelectionLength = 0;

        var style = FontStyle.Regular;
        if (bold || span.Bold)
            style |= FontStyle.Bold;
        if (span.Italic)
            style |= FontStyle.Italic;

        box.SelectionFont = new Font(span.Code ? CodeFont : BodyFont, span.Code ? size - 0.5f : size, style);
        box.SelectionColor = span.Link ? Color.RoyalBlue : colour;
        box.SelectionBackColor = span.Code ? Color.FromArgb(238, 238, 238) : box.BackColor;

        box.AppendText(span.Text);
    }

    /// <summary>
    ///     Hanging indent for a wrapped bullet: the text lines up under the bullet, not under the marker
    /// </summary>
    private static void AddIndent(RichTextBox box, int start, int indent)
    {
        box.SelectionStart = start;
        box.SelectionLength = Math.Max(0, box.TextLength - start);
        box.SelectionIndent = indent * 8;
        box.SelectionRightIndent = 0;
        box.SelectionHangingIndent = 0;
        box.SelectionLength = 0;
    }

    private static void AppendRaw(RichTextBox box, string text, bool italic, Color colour, bool italicFont)
    {
        AppendLine(box, new[] { new Span(text, Italic: italic) }, 9.5f, false, colour, 0);
    }
}
