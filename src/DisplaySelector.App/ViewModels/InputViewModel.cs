namespace DisplaySelector.App.ViewModels;

public sealed class InputViewModel : ViewModelBase
{
    private bool _isActive;

    public InputViewModel(MonitorViewModel owner, byte value, string label)
    {
        Owner = owner;
        Value = value;
        Label = label;
    }

    public MonitorViewModel Owner { get; }

    public byte Value { get; }

    public string Label { get; }

    public bool IsActive
    {
        get => _isActive;
        set => SetProperty(ref _isActive, value);
    }
}
