using System.Globalization;
using DisplaySelector.Core.Ddc;
using DisplaySelector.Core.Monitors;
using DisplaySelector.Core.Settings;

namespace DdcSpike;

internal static class Program
{
    public static async Task<int> Main(string[] args)
    {
        var settingsPath = Path.Combine(Path.GetTempPath(), "DdcSpike", "settings.json");
        var store = new SettingsStore(settingsPath);
        var settings = store.Load();
        var controller = new MonitorController(settings, store);

        try
        {
            var monitors = await controller.ListMonitorsAsync();

            if (args.Length == 0)
            {
                PrintMonitors(monitors);
                return 0;
            }

            if (args.Length == 2)
            {
                return await SetInputAsync(controller, monitors, args[0], args[1]);
            }

            PrintUsage();
            return 1;
        }
        catch (DdcException ex)
        {
            Console.Error.WriteLine($"DDC error ({ex.Code}): {ex.Message}");
            return 3;
        }
        catch (MonitorNotFoundException ex)
        {
            Console.Error.WriteLine(ex.Message);
            return 2;
        }
    }

    private static void PrintMonitors(IReadOnlyList<MonitorInfo> monitors)
    {
        if (monitors.Count == 0)
        {
            Console.WriteLine("No external monitors found.");
            return;
        }

        for (var i = 0; i < monitors.Count; i++)
        {
            var monitor = monitors[i];
            Console.WriteLine($"Monitor {i}: {monitor.Model} (serial: {monitor.Serial}, id: {monitor.Id})");
            Console.WriteLine($"  Current input: {(monitor.CurrentInput is { } current ? $"0x{current:X2}" : "unknown")}");
            if (monitor.ErrorMessage is not null)
            {
                Console.WriteLine($"  Error: {monitor.ErrorMessage}");
            }

            foreach (var input in monitor.Inputs)
            {
                var marker = monitor.CurrentInput == input.Value ? "*" : " ";
                var hidden = input.Hidden ? " (hidden)" : string.Empty;
                Console.WriteLine($"  {marker} 0x{input.Value:X2}  {input.Label}{hidden}");
            }
        }
    }

    private static async Task<int> SetInputAsync(
        MonitorController controller,
        IReadOnlyList<MonitorInfo> monitors,
        string monitorSelector,
        string inputSelector)
    {
        var hex = inputSelector.StartsWith("0x", StringComparison.OrdinalIgnoreCase)
            ? inputSelector[2..]
            : inputSelector;
        if (!byte.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var inputValue))
        {
            Console.Error.WriteLine($"Invalid input value: {inputSelector}");
            return 1;
        }

        string? monitorId;
        if (int.TryParse(monitorSelector, NumberStyles.None, CultureInfo.InvariantCulture, out var index))
        {
            if (index < 0 || index >= monitors.Count)
            {
                Console.Error.WriteLine($"Monitor index {index} out of range.");
                return 2;
            }

            monitorId = monitors[index].Id;
        }
        else
        {
            monitorId = monitors
                .FirstOrDefault(m => string.Equals(m.Id, monitorSelector, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(m.Serial, monitorSelector, StringComparison.OrdinalIgnoreCase))
                ?.Id;
        }

        if (monitorId is null)
        {
            Console.Error.WriteLine($"Monitor '{monitorSelector}' not found.");
            return 2;
        }

        Console.WriteLine($"Switching monitor {monitorId} to 0x{inputValue:X2}...");
        await controller.SwitchAsync(monitorId, inputValue);
        Console.WriteLine("OK.");
        return 0;
    }

    private static void PrintUsage()
    {
        Console.Error.WriteLine("Usage: DdcSpike                       # list monitors, inputs and current input");
        Console.Error.WriteLine("       DdcSpike <index|serial> <0xNN> # switch an input");
    }
}
