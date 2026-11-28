using System.Text;
using Netrix.Utils;

namespace Netrix.Models;

public static class Arguments
{
    public static string Format(IEnumerable<object?> a)
    {
        var arguments = a.ToList();
        if (arguments.Count % 2 != 0)
            throw new FormatException("missing last argument value");

        var tokens = new List<string>();

        for (var i = 0; i < arguments.Count; i += 2)
        {
            var keyObj = arguments[i];
            var valueObj = arguments[i + 1];

            if (keyObj is not string key)
                throw new FormatException($"argument key at array index {i} is not string");

            switch (valueObj)
            {
                case SpecialArgument.Flag:
                    tokens.Add(key);
                    break;
                case null:
                case string value when value.IsNullOrWhiteSpace():
                    continue;
                default:
                    tokens.Add(key);
                    tokens.Add(Quote(valueObj.ToString()!));
                    break;
            }
        }

        return string.Join(' ', tokens);
    }

    /// <summary>
    ///     Windows command line quoting (CommandLineToArgvW rules): a value containing a space, a tab or a
    ///     quote is wrapped, its quotes escaped and the backslashes in front of them doubled. Without this a
    ///     value from a subscription became extra tokens — the helper would receive flags nobody asked for.
    /// </summary>
    internal static string Quote(string value)
    {
        // a key without whitespace or quotes cannot split into two arguments, leave it readable
        if (value.Length > 0 && value.IndexOfAny(WhitespaceOrQuote) < 0)
            return value;

        var builder = new StringBuilder(value.Length + 8);
        builder.Append('"');

        var backslashes = 0;
        foreach (var c in value)
        {
            switch (c)
            {
                case '\\':
                    backslashes++;
                    continue;
                case '"':
                    builder.Append('\\', backslashes * 2 + 1);
                    break;
                default:
                    builder.Append('\\', backslashes);
                    break;
            }

            backslashes = 0;
            builder.Append(c);
        }

        builder.Append('\\', backslashes * 2);
        builder.Append('"');
        return builder.ToString();
    }

    private static readonly char[] WhitespaceOrQuote = { ' ', '\t', '"' };
}

public enum SpecialArgument
{
    Flag
}