using System.IO;
using System.Windows;
using System.Windows.Threading;
using DisplaySelector.App.Cli;
using DisplaySelector.App.Logging;
using DisplaySelector.Core.Monitors;
using DisplaySelector.Core.Native;
using DisplaySelector.Core.Settings;
using Microsoft.Extensions.Logging;

namespace DisplaySelector.App;

public partial class App : System.Windows.Application, IDisposable
{
    private bool _disposed;
    private const string MutexName = @"Local\DisplaySelector.SingleInstance";
    private const string ShowFlyoutEventName = @"Local\DisplaySelector.ShowFlyout";

    private Mutex? _instanceMutex;
    private bool _ownsMutex;
    private EventWaitHandle? _showFlyoutEvent;
    private RegisteredWaitHandle? _showFlyoutRegistration;
    private ILoggerFactory? _loggerFactory;
    private ILogger? _logger;
    private SettingsStore _store = null!;
    private AppSettings _settings = new();
    private MonitorController _controller = null!;
    private TrayIconService? _trayIcon;
    private FlyoutWindow? _flyout;
    private SettingsWindow? _settingsWindow;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        DispatcherUnhandledException += OnDispatcherUnhandledException;

        if (e.Args.Length > 0)
        {
            ParentConsole.TryAttachToParent();
            var exitCode = await RunCliAsync(e.Args);
            Environment.ExitCode = exitCode;
            Shutdown(exitCode);
            return;
        }

        if (!AcquireSingleInstance())
        {
            SignalExistingInstance();
            Shutdown(0);
            return;
        }

        ShutdownMode = ShutdownMode.OnExplicitShutdown;
        InitializeServices();
        _logger!.AppStarting();

        _showFlyoutEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowFlyoutEventName);
        _showFlyoutRegistration = ThreadPool.RegisterWaitForSingleObject(
            _showFlyoutEvent,
            (_, _) => Dispatcher.BeginInvoke(ShowFlyout),
            null,
            Timeout.Infinite,
            executeOnlyOnce: false);

        _trayIcon = new TrayIconService(ShowFlyout, RefreshFromTray, OpenSettings, ExitApplication);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _logger?.AppExited(e.ApplicationExitCode);
        Dispose();
        base.OnExit(e);
    }

    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    protected virtual void Dispose(bool disposing)
    {
        if (_disposed)
        {
            return;
        }

        if (disposing)
        {
            _showFlyoutRegistration?.Unregister(null);
            _showFlyoutRegistration = null;
            _showFlyoutEvent?.Dispose();
            _showFlyoutEvent = null;
            _trayIcon?.Dispose();
            _trayIcon = null;
            if (_flyout is not null)
            {
                _flyout.AllowClose();
                _flyout = null;
            }

            _settingsWindow?.Close();
            _settingsWindow = null;

            if (_ownsMutex && _instanceMutex is not null)
            {
                try
                {
                    _instanceMutex.ReleaseMutex();
                }
                catch (ApplicationException)
                {
                    // Already released.
                }

                _instanceMutex.Dispose();
                _instanceMutex = null;
            }

            _loggerFactory?.Dispose();
            _loggerFactory = null;
        }

        _disposed = true;
    }

    private async Task<int> RunCliAsync(string[] args)
    {
        InitializeServices();
        var logger = _logger!;
        var argsLine = string.Join(' ', args);
        logger.CliInvoked(argsLine);
        try
        {
            var exitCode = await CliRunner.RunAsync(args, _controller, logger);
            logger.CliExited(exitCode);
            return exitCode;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Unexpected error: {ex.Message}");
            logger.CliFailedUnexpectedly(ex);
            return 3;
        }
        finally
        {
            _loggerFactory?.Dispose();
            _loggerFactory = null;
        }
    }

    private void InitializeServices()
    {
        var logDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "DisplaySelector",
            "logs");
        var logPath = Path.Combine(logDirectory, "displayselector.log");

        _loggerFactory = LoggerFactory.Create(builder =>
        {
            builder.SetMinimumLevel(LogLevel.Information);
            builder.AddProvider(new FileLoggerProvider(logPath));
            builder.AddConsole(options => options.LogToStandardErrorThreshold = LogLevel.Trace);
        });
        _logger = _loggerFactory.CreateLogger("DisplaySelector");
        _store = new SettingsStore();
        _settings = _store.Load();
        _controller = new MonitorController(_settings, _store);
    }

    private bool AcquireSingleInstance()
    {
        _instanceMutex = new Mutex(initiallyOwned: true, MutexName, out var createdNew);
        _ownsMutex = createdNew;
        if (!createdNew)
        {
            _instanceMutex.Dispose();
            _instanceMutex = null;
        }

        return createdNew;
    }

    private static void SignalExistingInstance()
    {
        try
        {
            ForegroundWindow.AllowForegroundActivation();
            using var showEvent = EventWaitHandle.OpenExisting(ShowFlyoutEventName);
            showEvent.Set();
        }
        catch (WaitHandleCannotBeOpenedException)
        {
            // The first instance is not ready yet; nothing else to do.
        }
    }

    private void ShowFlyout()
    {
        if (_controller is null || _logger is null)
        {
            return;
        }

        _flyout ??= new FlyoutWindow(_controller, OpenSettings);
        _flyout.ShowNearTray();
    }

    private void RefreshFromTray()
    {
        if (_flyout is { IsVisible: true })
        {
            _ = _flyout.RefreshAsync();
        }
        else
        {
            ShowFlyout();
        }
    }

    private void OpenSettings()
    {
        if (_logger is null)
        {
            return;
        }

        if (_settingsWindow is { IsVisible: true })
        {
            _settingsWindow.Activate();
            return;
        }

        _settingsWindow = new SettingsWindow(_controller, _settings, _store, _logger);
        _settingsWindow.Closed += (_, _) => _settingsWindow = null;
        _settingsWindow.Show();
    }

    private void ExitApplication()
    {
        _logger?.ExitRequested();
        _flyout?.AllowClose();
        Shutdown(0);
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        _logger?.UnhandledException(e.Exception);
        System.Windows.MessageBox.Show(
            $"Display Selector encountered an error:\n{e.Exception.Message}",
            "Display Selector",
            MessageBoxButton.OK,
            MessageBoxImage.Error);
        e.Handled = true;
    }
}
