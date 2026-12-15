namespace DisplaySelector.Core.Ddc;

/// <summary>
/// Tracks in-flight native calls on a handle so disposal can be deferred until the last call exits.
/// </summary>
internal sealed class InFlightGuard
{
    private readonly Lock _gate = new();
    private int _activeCalls;
    private bool _disposeRequested;
    private bool _destroyed;

    public void Enter()
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposeRequested || _destroyed, this);
            _activeCalls++;
        }
    }

    /// <summary>Returns true when the caller must destroy the handle immediately.</summary>
    public bool RequestDispose()
    {
        lock (_gate)
        {
            if (_disposeRequested || _destroyed)
            {
                return false;
            }

            _disposeRequested = true;
            if (_activeCalls > 0)
            {
                return false;
            }

            _destroyed = true;
            return true;
        }
    }

    /// <summary>Returns true when the exiting call was the last one and must destroy the handle now.</summary>
    public bool Exit()
    {
        lock (_gate)
        {
            if (_activeCalls <= 0)
            {
                throw new InvalidOperationException("Exit called without a matching Enter.");
            }

            _activeCalls--;
            if (_disposeRequested && !_destroyed && _activeCalls == 0)
            {
                _destroyed = true;
                return true;
            }

            return false;
        }
    }
}
