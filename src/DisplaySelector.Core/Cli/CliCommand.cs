namespace DisplaySelector.Core.Cli;

public abstract record CliCommand
{
    public sealed record List : CliCommand;

    public sealed record Switch(string MonitorSelector, string InputSelector) : CliCommand;
}

public static class CliCommandParser
{
    public static bool TryParse(string[] args, out CliCommand? command, out string? error)
    {
        command = null;
        error = null;

        if (args is null || args.Length == 0)
        {
            error = "No arguments. Use --list or --monitor <index|serial> --input <label|name|0xNN>.";
            return false;
        }

        if (args.Length == 1 && string.Equals(args[0], "--list", StringComparison.OrdinalIgnoreCase))
        {
            command = new CliCommand.List();
            return true;
        }

        string? monitorSelector = null;
        string? inputSelector = null;
        for (var i = 0; i < args.Length; i++)
        {
            var arg = args[i];
            if (string.Equals(arg, "--monitor", StringComparison.OrdinalIgnoreCase))
            {
                if (monitorSelector is not null)
                {
                    error = "--monitor was specified more than once.";
                    return false;
                }

                if (i + 1 >= args.Length)
                {
                    error = "--monitor requires a value.";
                    return false;
                }

                monitorSelector = args[++i];
            }
            else if (string.Equals(arg, "--input", StringComparison.OrdinalIgnoreCase))
            {
                if (inputSelector is not null)
                {
                    error = "--input was specified more than once.";
                    return false;
                }

                if (i + 1 >= args.Length)
                {
                    error = "--input requires a value.";
                    return false;
                }

                inputSelector = args[++i];
            }
            else if (string.Equals(arg, "--list", StringComparison.OrdinalIgnoreCase))
            {
                error = "--list cannot be combined with other arguments.";
                return false;
            }
            else
            {
                error = $"Unknown argument '{arg}'.";
                return false;
            }
        }

        if (string.IsNullOrWhiteSpace(monitorSelector))
        {
            error = "Missing --monitor <index|serial>.";
            return false;
        }

        if (string.IsNullOrWhiteSpace(inputSelector))
        {
            error = "Missing --input <label|name|0xNN>.";
            return false;
        }

        command = new CliCommand.Switch(monitorSelector.Trim(), inputSelector.Trim());
        return true;
    }
}
