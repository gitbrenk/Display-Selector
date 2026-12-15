namespace DisplaySelector.Core.Ddc;

public sealed class DdcClient
{
    public const byte InputSourceCode = 0x60;

    private readonly int _maxAttempts;
    private readonly TimeSpan _retryDelay;
    private readonly TimeSpan _timeout;

    public DdcClient(int maxAttempts = 3, TimeSpan? retryDelay = null, TimeSpan? timeout = null)
    {
        if (maxAttempts < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(maxAttempts), "At least one attempt is required.");
        }

        if (retryDelay is { } delay && delay < TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(retryDelay), "Retry delay cannot be negative.");
        }

        if (timeout is { } limit && limit <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(timeout), "Timeout must be positive.");
        }

        _maxAttempts = maxAttempts;
        _retryDelay = retryDelay ?? TimeSpan.FromMilliseconds(50);
        _timeout = timeout ?? TimeSpan.FromSeconds(10);
    }

    public Task<string> GetCapabilitiesAsync(IPhysicalMonitor monitor, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(monitor);
        return ExecuteWithRetryAsync(monitor.GetCapabilitiesString, DdcError.NotSupported, cancellationToken);
    }

    public async Task<byte> GetCurrentInputAsync(IPhysicalMonitor monitor, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(monitor);
        var (currentValue, _) = await ExecuteWithRetryAsync(
            () => monitor.GetVcpFeature(InputSourceCode),
            DdcError.NoResponse,
            cancellationToken).ConfigureAwait(false);
        return (byte)(currentValue & 0xFF);
    }

    public Task SetInputAsync(IPhysicalMonitor monitor, byte inputValue, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(monitor);
        return ExecuteWithRetryAsync(
            () =>
            {
                monitor.SetVcpFeature(InputSourceCode, inputValue);
                return true;
            },
            DdcError.NoResponse,
            cancellationToken);
    }

    private async Task<T> ExecuteWithRetryAsync<T>(Func<T> operation, DdcError error, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var workerCts = new CancellationTokenSource();
        var workerToken = workerCts.Token;

        var task = Task.Run(async () =>
        {
            DdcNativeException? last = null;
            for (var attempt = 1; attempt <= _maxAttempts; attempt++)
            {
                if (workerToken.IsCancellationRequested)
                {
                    return default!;
                }

                try
                {
                    return operation();
                }
                catch (DdcNativeException ex)
                {
                    last = ex;
                }

                if (attempt == _maxAttempts)
                {
                    break;
                }

                try
                {
                    await Task.Delay(_retryDelay, workerToken).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    return default!;
                }
            }

            if (workerToken.IsCancellationRequested)
            {
                return default!;
            }

            throw DdcException.Create(error, last);
        });

        try
        {
            return await task.WaitAsync(_timeout, cancellationToken).ConfigureAwait(false);
        }
        catch (TimeoutException ex)
        {
            workerCts.Cancel();
            throw DdcException.Create(error, ex);
        }
        catch (OperationCanceledException)
        {
            workerCts.Cancel();
            throw;
        }
        finally
        {
            _ = task.ContinueWith(
                completed =>
                {
                    _ = completed.Exception;
                    workerCts.Dispose();
                },
                CancellationToken.None,
                TaskContinuationOptions.ExecuteSynchronously,
                TaskScheduler.Default);
        }
    }
}
