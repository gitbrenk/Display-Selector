using System.Globalization;

namespace DisplaySelector.Core.Capabilities;

public sealed record MonitorCapabilities(string? Model, string? MccsVersion, IReadOnlyList<byte> InputSources)
{
    public static MonitorCapabilities Empty { get; } = new(null, null, Array.Empty<byte>());
}

public static class CapabilitiesParser
{
    private const string InputSourceCode = "60";

    public static MonitorCapabilities Parse(string? capabilities)
    {
        if (string.IsNullOrWhiteSpace(capabilities))
        {
            return MonitorCapabilities.Empty;
        }

        var text = capabilities.Replace("\0", string.Empty, StringComparison.Ordinal);
        var outerOpen = text.IndexOf('(');
        if (outerOpen < 0)
        {
            return MonitorCapabilities.Empty;
        }

        var outerClose = FindClosingParen(text, outerOpen);
        var body = outerClose < 0
            ? text[(outerOpen + 1)..]
            : text[(outerOpen + 1)..outerClose];

        var model = NullIfWhiteSpace(ExtractGroupBody(body, "model"));
        var mccsVersion = NullIfWhiteSpace(ExtractGroupBody(body, "mccs_ver"));
        var vcpBody = ExtractGroupBody(body, "vcp");
        var inputSources = vcpBody is null ? [] : ParseInputSources(vcpBody);

        return new MonitorCapabilities(model, mccsVersion, inputSources);
    }

    private static List<byte> ParseInputSources(string vcpBody)
    {
        var values = new List<byte>();
        var index = 0;
        while (index < vcpBody.Length)
        {
            var current = vcpBody[index];
            if (char.IsWhiteSpace(current) || current == ')')
            {
                index++;
                continue;
            }

            if (current == '(')
            {
                var close = FindClosingParen(vcpBody, index);
                if (close < 0)
                {
                    break;
                }

                index = close + 1;
                continue;
            }

            var token = ReadToken(vcpBody, ref index);
            var next = SkipWhitespace(vcpBody, index);
            if (next < vcpBody.Length && vcpBody[next] == '(')
            {
                var close = FindClosingParen(vcpBody, next);
                if (close < 0)
                {
                    break;
                }

                if (token == InputSourceCode)
                {
                    ParseHexValues(vcpBody[(next + 1)..close], values);
                }

                index = close + 1;
            }
            else
            {
                index = next;
            }
        }

        return values;
    }

    private static void ParseHexValues(string text, List<byte> values)
    {
        foreach (var token in text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
        {
            if (byte.TryParse(token, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var value))
            {
                values.Add(value);
            }
        }
    }

    private static string? ExtractGroupBody(string container, string key)
    {
        var index = 0;
        while (index < container.Length)
        {
            var current = container[index];
            if (char.IsWhiteSpace(current) || current == ')')
            {
                index++;
                continue;
            }

            if (current == '(')
            {
                var close = FindClosingParen(container, index);
                if (close < 0)
                {
                    return null;
                }

                index = close + 1;
                continue;
            }

            var token = ReadToken(container, ref index);
            var next = SkipWhitespace(container, index);
            if (next < container.Length && container[next] == '(')
            {
                var close = FindClosingParen(container, next);
                if (close < 0)
                {
                    return null;
                }

                if (string.Equals(token, key, StringComparison.OrdinalIgnoreCase))
                {
                    return container[(next + 1)..close];
                }

                index = close + 1;
            }
            else
            {
                index = next;
            }
        }

        return null;
    }

    private static string ReadToken(string text, ref int index)
    {
        var start = index;
        while (index < text.Length && !char.IsWhiteSpace(text[index]) && text[index] != '(' && text[index] != ')')
        {
            index++;
        }

        return text[start..index];
    }

    private static int SkipWhitespace(string text, int index)
    {
        while (index < text.Length && char.IsWhiteSpace(text[index]))
        {
            index++;
        }

        return index;
    }

    private static int FindClosingParen(string text, int openIndex)
    {
        var depth = 0;
        for (var i = openIndex; i < text.Length; i++)
        {
            if (text[i] == '(')
            {
                depth++;
            }
            else if (text[i] == ')' && --depth == 0)
            {
                return i;
            }
        }

        return -1;
    }

    private static string? NullIfWhiteSpace(string? value)
    {
        var trimmed = value?.Trim();
        return string.IsNullOrWhiteSpace(trimmed) ? null : trimmed;
    }
}
