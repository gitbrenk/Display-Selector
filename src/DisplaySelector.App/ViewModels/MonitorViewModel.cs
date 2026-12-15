using System.Collections.ObjectModel;
using DisplaySelector.Core.Ddc;
using DisplaySelector.Core.Monitors;

namespace DisplaySelector.App.ViewModels;

public sealed class MonitorViewModel : ViewModelBase
{
    private readonly IMonitorController _controller;
    private byte? _currentInput;
    private bool _isSwitching;
    private string? _errorMessage;

    public MonitorViewModel(IMonitorController controller, MonitorInfo info)
    {
        _controller = controller;
        Id = info.Id;
        Model = info.Model;
        Serial = info.Serial;
        _currentInput = info.CurrentInput;
        _errorMessage = info.ErrorMessage;
        Inputs = new ObservableCollection<InputViewModel>(
            info.Inputs.Where(i => !i.Hidden).Select(i => new InputViewModel(this, i.Value, i.Label)));
        UpdateActive();
    }

    public string Id { get; }

    public string Model { get; }

    public string Serial { get; }

    public string Subtitle => string.IsNullOrWhiteSpace(Serial) ? string.Empty : $"Serial {Serial}";

    public bool HasSubtitle => !string.IsNullOrWhiteSpace(Subtitle);

    public ObservableCollection<InputViewModel> Inputs { get; }

    public bool HasInputs => Inputs.Count > 0;

    public bool HasNoInputs => Inputs.Count == 0;

    public byte? CurrentInput => _currentInput;

    public bool IsSwitching
    {
        get => _isSwitching;
        private set
        {
            if (SetProperty(ref _isSwitching, value))
            {
                OnPropertyChanged(nameof(IsNotSwitching));
            }
        }
    }

    public bool IsNotSwitching => !_isSwitching;

    public string? ErrorMessage
    {
        get => _errorMessage;
        private set
        {
            if (SetProperty(ref _errorMessage, value))
            {
                OnPropertyChanged(nameof(HasError));
            }
        }
    }

    public bool HasError => !string.IsNullOrWhiteSpace(_errorMessage);

    public async Task SwitchAsync(byte value)
    {
        if (IsSwitching || _currentInput == value)
        {
            return;
        }

        IsSwitching = true;
        ErrorMessage = null;
        try
        {
            await _controller.SwitchAsync(Id, value);
            _currentInput = value;
            OnPropertyChanged(nameof(CurrentInput));
            UpdateActive();
        }
        catch (DdcException ex)
        {
            ErrorMessage = DdcException.GetUserMessage(ex.Code);
        }
        catch (MonitorNotFoundException ex)
        {
            ErrorMessage = ex.Message;
        }
        finally
        {
            IsSwitching = false;
        }
    }

    private void UpdateActive()
    {
        foreach (var input in Inputs)
        {
            input.IsActive = _currentInput == input.Value;
        }
    }
}
