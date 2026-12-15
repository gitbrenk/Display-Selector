using System.Collections.ObjectModel;
using System.Globalization;
using DisplaySelector.Core.Inputs;
using DisplaySelector.Core.Monitors;

namespace DisplaySelector.App.ViewModels;

public sealed class EditableMonitorViewModel : ViewModelBase
{
    private string _newInputHex = string.Empty;
    private string _newInputLabel = string.Empty;
    private string? _errorMessage;
    private bool _isBusy;

    public EditableMonitorViewModel(MonitorInfo info)
    {
        Id = info.Id;
        Key = info.Key;
        Model = info.Model;
        Serial = info.Serial;
        Inputs = new ObservableCollection<EditableInputViewModel>(
            info.Inputs.Select(i => new EditableInputViewModel(i.Value, i.Label, i.Hidden)));
        _errorMessage = info.ErrorMessage;
    }

    public string Id { get; }

    public string Key { get; }

    public string Model { get; }

    public string Serial { get; }

    public string Subtitle => string.IsNullOrWhiteSpace(Serial) ? Id : $"Serial {Serial}";

    public ObservableCollection<EditableInputViewModel> Inputs { get; }

    public string NewInputHex
    {
        get => _newInputHex;
        set => SetProperty(ref _newInputHex, value);
    }

    public string NewInputLabel
    {
        get => _newInputLabel;
        set => SetProperty(ref _newInputLabel, value);
    }

    public string? ErrorMessage
    {
        get => _errorMessage;
        set
        {
            if (SetProperty(ref _errorMessage, value))
            {
                OnPropertyChanged(nameof(HasError));
            }
        }
    }

    public bool HasError => !string.IsNullOrWhiteSpace(_errorMessage);

    public bool IsBusy
    {
        get => _isBusy;
        set
        {
            if (SetProperty(ref _isBusy, value))
            {
                OnPropertyChanged(nameof(IsNotBusy));
            }
        }
    }

    public bool IsNotBusy => !_isBusy;

    public bool TryAddInput(out string? error)
    {
        error = null;
        var raw = NewInputHex.Trim();
        if (raw.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
        {
            raw = raw[2..];
        }

        if (raw.Length == 0
            || !byte.TryParse(raw, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var value))
        {
            error = "Enter a hex value between 0x00 and 0xFF, for example 0x90.";
            return false;
        }

        if (Inputs.Any(i => i.Value == value))
        {
            error = $"Input 0x{value:X2} is already listed.";
            return false;
        }

        var label = string.IsNullOrWhiteSpace(NewInputLabel)
            ? InputSourceCatalog.GetDisplayName(value)
            : NewInputLabel.Trim();
        Inputs.Add(new EditableInputViewModel(value, label, false));
        NewInputHex = string.Empty;
        NewInputLabel = string.Empty;
        ErrorMessage = null;
        return true;
    }
}
