using DisplaySelector.Core.Settings;

namespace DisplaySelector.Core.Inputs;

public static class InputListBuilder
{
    public static IReadOnlyList<MonitorInput> Build(
        IReadOnlyList<byte> capabilityInputs,
        MonitorSettings? settings)
    {
        ArgumentNullException.ThrowIfNull(capabilityInputs);

        var overrides = settings?.Inputs;
        var result = new List<MonitorInput>();
        var seen = new HashSet<byte>();

        foreach (var value in capabilityInputs)
        {
            if (!seen.Add(value))
            {
                continue;
            }

            result.Add(CreateInput(value, overrides?.GetValueOrDefault(value)));
        }

        if (overrides is not null)
        {
            foreach (var (value, inputOverride) in overrides.OrderBy(pair => pair.Key))
            {
                if (!seen.Add(value))
                {
                    continue;
                }

                result.Add(CreateInput(value, inputOverride));
            }
        }

        return result;
    }

    private static MonitorInput CreateInput(byte value, InputOverride? inputOverride)
    {
        var label = inputOverride?.Label;
        label = string.IsNullOrWhiteSpace(label)
            ? InputSourceCatalog.GetDisplayName(value)
            : label.Trim();

        return new MonitorInput(value, label, inputOverride?.Hidden ?? false);
    }
}
