namespace DisplaySelector.App.ViewModels;

public sealed class EditableInputViewModel : ViewModelBase
{
    private string _label;
    private bool _hidden;

    public EditableInputViewModel(byte value, string label, bool hidden)
    {
        Value = value;
        _label = label;
        _hidden = hidden;
    }

    public byte Value { get; }

    public string Hex => $"0x{Value:X2}";

    public string Label
    {
        get => _label;
        set => SetProperty(ref _label, value);
    }

    public bool Hidden
    {
        get => _hidden;
        set => SetProperty(ref _hidden, value);
    }
}
