using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Runtime.CompilerServices;
using System.Windows;
using DisplaySelector.App.Logging;
using DisplaySelector.App.ViewModels;
using DisplaySelector.Core.Ddc;
using DisplaySelector.Core.Monitors;
using DisplaySelector.Core.Settings;
using Microsoft.Extensions.Logging;

namespace DisplaySelector.App;

public partial class SettingsWindow : Window, INotifyPropertyChanged
{
    private readonly IMonitorController _controller;
    private readonly AppSettings _settings;
    private readonly SettingsStore _store;
    private readonly ILogger _logger;
    private bool _startWithWindows;
    private bool _isLoading;
    private string? _statusMessage;

    public SettingsWindow(
        IMonitorController controller,
        AppSettings settings,
        SettingsStore store,
        ILogger logger)
    {
        _controller = controller;
        _settings = settings;
        _store = store;
        _logger = logger;
        _startWithWindows = settings.StartWithWindows;
        InitializeComponent();
        DataContext = this;
        Loaded += async (_, _) => await LoadMonitorsAsync();
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public ObservableCollection<EditableMonitorViewModel> Monitors { get; } = [];

    public bool StartWithWindows
    {
        get => _startWithWindows;
        set
        {
            if (_startWithWindows != value)
            {
                _startWithWindows = value;
                OnPropertyChanged();
            }
        }
    }

    public bool IsLoading
    {
        get => _isLoading;
        private set
        {
            if (_isLoading != value)
            {
                _isLoading = value;
                OnPropertyChanged();
            }
        }
    }

    public string? StatusMessage
    {
        get => _statusMessage;
        private set
        {
            if (_statusMessage != value)
            {
                _statusMessage = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(HasStatus));
            }
        }
    }

    public bool HasStatus => !string.IsNullOrWhiteSpace(_statusMessage);

    public bool HasNoMonitors => !_isLoading && Monitors.Count == 0;

    public async Task LoadMonitorsAsync()
    {
        IsLoading = true;
        StatusMessage = null;
        try
        {
            var monitors = await _controller.ListMonitorsAsync();
            Monitors.Clear();
            foreach (var monitor in monitors)
            {
                Monitors.Add(new EditableMonitorViewModel(monitor));
            }

            OnPropertyChanged(nameof(HasNoMonitors));
        }
        catch (DdcException ex)
        {
            StatusMessage = ex.Message;
        }
        finally
        {
            IsLoading = false;
            OnPropertyChanged(nameof(HasNoMonitors));
        }
    }

    private async void Requery_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { DataContext: EditableMonitorViewModel monitor })
        {
            return;
        }

        monitor.IsBusy = true;
        try
        {
            await _controller.RefreshCapabilitiesAsync(monitor.Id);
        }
        finally
        {
            monitor.IsBusy = false;
        }

        await LoadMonitorsAsync();
    }

    private void AddInput_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: EditableMonitorViewModel monitor }
            && !monitor.TryAddInput(out var error))
        {
            monitor.ErrorMessage = error;
        }
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        foreach (var monitor in Monitors)
        {
            var monitorSettings = new MonitorSettings();
            foreach (var input in monitor.Inputs)
            {
                var label = string.IsNullOrWhiteSpace(input.Label) ? null : input.Label.Trim();
                monitorSettings.Inputs[input.Value] = new InputOverride
                {
                    Label = label,
                    Hidden = input.Hidden,
                };
            }

            _settings.Monitors[monitor.Key] = monitorSettings;
        }

        _settings.StartWithWindows = StartWithWindows;

        try
        {
            _store.Save(_settings);
            StartupRegistration.Apply(StartWithWindows);
        }
        catch (IOException ex)
        {
            ShowSaveError(ex);
            return;
        }
        catch (UnauthorizedAccessException ex)
        {
            ShowSaveError(ex);
            return;
        }
        catch (System.Security.SecurityException ex)
        {
            ShowSaveError(ex);
            return;
        }
        catch (InvalidOperationException ex)
        {
            ShowSaveError(ex);
            return;
        }

        _logger.SettingsSaved();
        Close();
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    private void ShowSaveError(Exception ex)
    {
        StatusMessage = $"Could not save settings: {ex.Message}";
        _logger.SettingsSaveFailed(ex);
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
