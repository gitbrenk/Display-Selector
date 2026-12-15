using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using DisplaySelector.App.ViewModels;
using DisplaySelector.Core.Ddc;
using DisplaySelector.Core.Monitors;

namespace DisplaySelector.App;

public partial class FlyoutWindow : Window, INotifyPropertyChanged
{
    private readonly IMonitorController _controller;
    private readonly Action _openSettings;
    private bool _allowClose;
    private bool _isRefreshing;
    private bool _isLoading;
    private string? _errorMessage;

    public FlyoutWindow(IMonitorController controller, Action openSettings)
    {
        _controller = controller;
        _openSettings = openSettings;
        InitializeComponent();
        DataContext = this;
        Deactivated += (_, _) => HideFlyout();
        Closing += OnClosing;
        SizeChanged += (_, _) =>
        {
            if (IsVisible)
            {
                PositionNearTray();
            }
        };
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public ObservableCollection<MonitorViewModel> Monitors { get; } = [];

    public bool IsLoading
    {
        get => _isLoading;
        private set
        {
            if (_isLoading != value)
            {
                _isLoading = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(ShowEmptyState));
            }
        }
    }

    public string? ErrorMessage
    {
        get => _errorMessage;
        private set
        {
            if (_errorMessage != value)
            {
                _errorMessage = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(HasError));
                OnPropertyChanged(nameof(ShowEmptyState));
            }
        }
    }

    public bool HasError => !string.IsNullOrWhiteSpace(_errorMessage);

    public bool ShowEmptyState => !_isLoading && !HasError && Monitors.Count == 0;

    public void ShowNearTray()
    {
        if (!IsVisible)
        {
            Opacity = 0;
            Show();
            UpdateLayout();
            PositionNearTray();
            Opacity = 1;
            Activate();
        }
        else
        {
            Activate();
        }

        _ = RefreshAsync();
    }

    public async Task RefreshAsync()
    {
        if (_isRefreshing)
        {
            return;
        }

        _isRefreshing = true;
        IsLoading = true;
        ErrorMessage = null;
        try
        {
            var monitors = await _controller.ListMonitorsAsync();
            Monitors.Clear();
            foreach (var monitor in monitors)
            {
                Monitors.Add(new MonitorViewModel(_controller, monitor));
            }

            OnPropertyChanged(nameof(ShowEmptyState));
        }
        catch (DdcException ex)
        {
            ErrorMessage = ex.Message;
        }
        finally
        {
            _isRefreshing = false;
            IsLoading = false;
        }
    }

    public void AllowClose() => _allowClose = true;

    private void HideFlyout()
    {
        if (IsVisible)
        {
            Hide();
        }
    }

    private void OnClosing(object? sender, CancelEventArgs e)
    {
        if (_allowClose)
        {
            return;
        }

        e.Cancel = true;
        Hide();
    }

    private void PositionNearTray()
    {
        var workArea = SystemParameters.WorkArea;
        var width = ActualWidth > 0 ? ActualWidth : Width;
        var height = ActualHeight > 0 ? ActualHeight : 200;
        Left = Math.Max(workArea.Left, workArea.Right - width - 4);
        Top = Math.Max(workArea.Top, workArea.Bottom - height - 4);
    }

    private async void InputButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: InputViewModel input })
        {
            await input.Owner.SwitchAsync(input.Value);
        }
    }

    private async void Refresh_Click(object sender, RoutedEventArgs e)
    {
        await RefreshAsync();
    }

    private void Settings_Click(object sender, RoutedEventArgs e)
    {
        Hide();
        _openSettings();
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
