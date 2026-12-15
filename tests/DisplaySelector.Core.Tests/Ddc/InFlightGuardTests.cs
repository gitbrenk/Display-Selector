using DisplaySelector.Core.Ddc;

namespace DisplaySelector.Core.Tests.Ddc;

public class InFlightGuardTests
{
    [Fact]
    public void RequestDispose_WithNoActiveCalls_ReturnsTrueImmediately()
    {
        var guard = new InFlightGuard();

        Assert.True(guard.RequestDispose());
    }

    [Fact]
    public void RequestDispose_WithActiveCalls_DefersUntilLastCallExits()
    {
        var guard = new InFlightGuard();
        guard.Enter();
        guard.Enter();

        Assert.False(guard.RequestDispose());
        Assert.False(guard.Exit());
        Assert.True(guard.Exit());
        Assert.False(guard.RequestDispose());
    }

    [Fact]
    public void Enter_AfterDisposeRequested_ThrowsObjectDisposedException()
    {
        var guard = new InFlightGuard();
        Assert.True(guard.RequestDispose());

        Assert.Throws<ObjectDisposedException>(guard.Enter);
    }

    [Fact]
    public void Enter_AfterDeferredDisposeCompletes_ThrowsObjectDisposedException()
    {
        var guard = new InFlightGuard();
        guard.Enter();
        Assert.False(guard.RequestDispose());
        Assert.True(guard.Exit());

        Assert.Throws<ObjectDisposedException>(guard.Enter);
    }

    [Fact]
    public void Exit_WithoutActiveCall_ThrowsInvalidOperationException()
    {
        var guard = new InFlightGuard();

        Assert.Throws<InvalidOperationException>(() => guard.Exit());
    }
}
