using DisplaySelector.App.Logging;
using DisplaySelector.Core.Cli;
using DisplaySelector.Core.Ddc;
using DisplaySelector.Core.Inputs;
using DisplaySelector.Core.Monitors;
using Microsoft.Extensions.Logging;

namespace DisplaySelector.App.Cli;

public static class CliRunner
{
    public static async Task<int> RunAsync(string[] args, IMonitorController controller, ILogger logger)
    {
        if (!CliCommandParser.TryParse(args, out var command, out var error) || command is null)
        {
            Console.Error.WriteLine(error);
            PrintUsage();
            logger.InvalidCliArguments(error);
            return 1;
        }

        try
        {
            return command switch
            {
                CliCommand.List => await ListAsync(controller, logger),
                CliCommand.Switch switchCommand => await SwitchAsync(controller, switchCommand, logger),
                _ => 1,
            };
        }
        catch (DdcException ex)
        {
            Console.Error.WriteLine(ex.Message);
            logger.CliDdcFailure(ex);
            return 3;
        }
    }

    private static async Task<int> ListAsync(IMonitorController controller, ILogger logger)
    {
        var monitors = await controller.ListMonitorsAsync();
        if (monitors.Count == 0)
        {
            Console.WriteLine("No external monitors found.");
            return 0;
        }

        for (var i = 0; i < monitors.Count; i++)
        {
            var monitor = monitors[i];
            var serial = string.IsNullOrWhiteSpace(monitor.Serial) ? string.Empty : $" (serial {monitor.Serial})";
            Console.WriteLine($"[{i}] {monitor.Model}{serial}");

            foreach (var input in monitor.Inputs.Where(input => !input.Hidden))
            {
                var marker = monitor.CurrentInput == input.Value ? "*" : " ";
                Console.WriteLine($"    {marker} 0x{input.Value:X2}  {input.Label}");
            }

            if (monitor.CurrentInput is { } current
                && !monitor.Inputs.Any(input => !input.Hidden && input.Value == current))
            {
                Console.WriteLine($"    * 0x{current:X2}  {InputSourceCatalog.GetDisplayName(current)}");
            }

            if (monitor.ErrorMessage is not null)
            {
                Console.WriteLine($"    error: {monitor.ErrorMessage}");
            }
        }

        logger.CliListReturned(monitors.Count);
        return 0;
    }

    private static async Task<int> SwitchAsync(
        IMonitorController controller,
        CliCommand.Switch command,
        ILogger logger)
    {
        var monitors = await controller.ListMonitorsAsync();
        var monitor = MonitorSelection.Resolve(monitors, command.MonitorSelector);
        if (monitor is null)
        {
            Console.Error.WriteLine($"Monitor '{command.MonitorSelector}' was not found.");
            logger.CliMonitorNotFound(command.MonitorSelector);
            return 2;
        }

        if (!InputSelection.TryResolve(monitor, command.InputSelector, out var value, out var error))
        {
            Console.Error.WriteLine(error);
            logger.CliInputNotResolved(command.InputSelector);
            return 1;
        }

        try
        {
            await controller.SwitchAsync(monitor.Id, value);
        }
        catch (MonitorNotFoundException ex)
        {
            Console.Error.WriteLine(ex.Message);
            logger.CliMonitorDisappeared(command.MonitorSelector);
            return 2;
        }

        var valueHex = $"0x{value:X2}";
        Console.WriteLine($"Switched {monitor.Model} to {valueHex} ({InputSourceCatalog.GetDisplayName(value)}).");
        logger.CliSwitched(monitor.Model, valueHex);
        return 0;
    }

    private static void PrintUsage()
    {
        Console.Error.WriteLine("Usage:");
        Console.Error.WriteLine("  DisplaySelector.exe --list");
        Console.Error.WriteLine("  DisplaySelector.exe --monitor <index|serial> --input <label|name|0xNN>");
    }
}
