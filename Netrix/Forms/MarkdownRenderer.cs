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
    private const float BodySize = 9.5f;

    /// <summary>Left indent of one nesting level, in pixels.</summary>
    private const int IndentPx = 14;

    /// <summary>Margin kept left of every paragraph and right of the text, in pixels.</summary>
    private const int GutterPx = 6;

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
        var emptyLineWritten = false;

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
                Write(box, new[] { new Span(line, Code: true) }, BodySize, false, SystemColors.ControlText, 1, null);
                emptyLineWritten = false;
                continue;
            }

            if (line.Length == 0)
            {
                // at most one empty line in a row, and never one at the top
                if (box.TextLength > 0 && !emptyLineWritten)
                    box.AppendText(Environment.NewLine);

                emptyLineWritten = true;
                continue;
            }

            if (RulePattern.IsMatch(line))
            {
                Write(box, new[] { new Span(new string('─', 48)) }, BodySize, false, SystemColors.GrayText, 0, null);
                emptyLineWritten = false;
                continue;
            }

            var heading = HeadingPattern.Match(line);
            if (heading.Success)
            {
                var size = heading.Groups[1].Length switch
                {
                    1 => 15f,
                    2 => 13f,
                    3 => 11.5f,
                    _ => 10.5f
                };

                // a heading keeps a blank line above it, except at the very top and after another blank line
                if (box.TextLength > 0 && !emptyLineWritten)
                    box.AppendText(Environment.NewLine);

                Write(box, ParseInline(heading.Groups[2].Value), size, true, SystemColors.ControlText, 0, null);
                emptyLineWritten = false;
                continue;
            }

            var quote = QuotePattern.Match(line);
            if (quote.Success)
            {
                Write(box, ParseInline(quote.Groups[1].Value), BodySize, false, SystemColors.GrayText, 1, null);
                emptyLineWritten = false;
                continue;
            }

            if (line.TrimStart().StartsWith('|'))
            {
                if (TableSeparatorPattern.IsMatch(line))
                    continue;

                var cells = line.Trim().Trim('|').Split('|').Select(cell => cell.Trim()).ToArray();
                Write(box, ParseInline(string.Join("  ·  ", cells)), BodySize, false, SystemColors.ControlText, 1, null);
                emptyLineWritten = false;
                continue;
            }

            var bullet = BulletPattern.Match(line);
            if (bullet.Success)
            {
                Write(box, ParseInline(bullet.Groups[2].Value), BodySize, false, SystemColors.ControlText,
                    Level(bullet.Groups[1].Value), "• ");
                emptyLineWritten = false;
                continue;
            }

            var numbered = NumberPattern.Match(line);
            if (numbered.Success)
            {
                Write(box, ParseInline(numbered.Groups[3].Value), BodySize, false, SystemColors.ControlText,
                    Level(numbered.Groups[1].Value), $"{numbered.Groups[2].Value}. ");
                emptyLineWritten = false;
                continue;
            }

            Write(box, ParseInline(line), BodySize, false, SystemColors.ControlText, 0, null);
            emptyLineWritten = false;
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

    /// <summary>
    ///     Write one paragraph. A marker ("• ", "1. ") is written as part of the line and the paragraph gets a
    ///     hanging indent of exactly the marker width, so wrapped lines start under the text, not under the bullet.
    /// </summary>
    private static void Write(RichTextBox box, IReadOnlyList<Span> spans, float size, bool bold, Color colour,
        int indent, string? marker)
    {
        var start = box.TextLength;
        var markerWidth = MarkerWidth(marker, size);

        if (markerWidth > 0)
        {
            box.SelectionStart = box.TextLength;
            box.SelectionLength = 0;
            box.SelectionFont = new Font(BodyFont, size);
            box.SelectionColor = SystemColors.GrayText;
            box.SelectionBackColor = box.BackColor;
            box.AppendText(marker);
        }

        foreach (var span in spans)
            AppendSpan(box, span, size, bold, colour);

        box.AppendText(Environment.NewLine);

        box.SelectionStart = start;
        box.SelectionLength = Math.Max(0, box.TextLength - start);
        // SelectionIndent is where the first line starts; SelectionHangingIndent pushes the following lines
        // right by the marker width, so a wrapped bullet lines up under the text instead of under the bullet
        box.SelectionIndent = GutterPx + indent * IndentPx;
        box.SelectionHangingIndent = markerWidth;
        box.SelectionRightIndent = GutterPx;
        box.SelectionLength = 0;
    }

    /// <summary>
    ///     Rendered width of the list marker, measured with the font the marker is drawn in.
    /// </summary>
    private static int MarkerWidth(string? marker, float size)
    {
        if (string.IsNullOrEmpty(marker))
            return 0;

        using var font = new Font(BodyFont, size);
        return TextRenderer.MeasureText(marker, font, Size.Empty, TextFormatFlags.NoPadding).Width;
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
}
