using Microsoft.Extensions.Logging;

namespace DisplaySelector.App.Logging;

public static partial class AppLog
{
    [LoggerMessage(Level = LogLevel.Information, Message = "Display Selector starting.")]
    public static partial void AppStarting(this ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "Display Selector exited with code {ExitCode}.")]
    public static partial void AppExited(this ILogger logger, int exitCode);

    [LoggerMessage(Level = LogLevel.Information, Message = "CLI invoked: {Args}")]
    public static partial void CliInvoked(this ILogger logger, string args);

    [LoggerMessage(Level = LogLevel.Information, Message = "CLI exited with code {ExitCode}.")]
    public static partial void CliExited(this ILogger logger, int exitCode);

    [LoggerMessage(Level = LogLevel.Error, Message = "CLI failed unexpectedly.")]
    public static partial void CliFailedUnexpectedly(this ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Invalid CLI arguments: {Error}")]
    public static partial void InvalidCliArguments(this ILogger logger, string? error);

    [LoggerMessage(Level = LogLevel.Error, Message = "CLI DDC failure.")]
    public static partial void CliDdcFailure(this ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Information, Message = "CLI --list returned {Count} monitor(s).")]
    public static partial void CliListReturned(this ILogger logger, int count);

    [LoggerMessage(Level = LogLevel.Warning, Message = "CLI monitor not found: {Selector}")]
    public static partial void CliMonitorNotFound(this ILogger logger, string selector);

    [LoggerMessage(Level = LogLevel.Warning, Message = "CLI input not resolved: {Selector}")]
    public static partial void CliInputNotResolved(this ILogger logger, string selector);

    [LoggerMessage(Level = LogLevel.Warning, Message = "CLI monitor disappeared: {Selector}")]
    public static partial void CliMonitorDisappeared(this ILogger logger, string selector);

    [LoggerMessage(Level = LogLevel.Information, Message = "CLI switched monitor {Monitor} to {Value}.")]
    public static partial void CliSwitched(this ILogger logger, string monitor, string value);

    [LoggerMessage(Level = LogLevel.Information, Message = "Exit requested.")]
    public static partial void ExitRequested(this ILogger logger);

    [LoggerMessage(Level = LogLevel.Error, Message = "Unhandled exception.")]
    public static partial void UnhandledException(this ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Information, Message = "Settings saved.")]
    public static partial void SettingsSaved(this ILogger logger);

    [LoggerMessage(Level = LogLevel.Error, Message = "Failed to save settings.")]
    public static partial void SettingsSaveFailed(this ILogger logger, Exception exception);
}
