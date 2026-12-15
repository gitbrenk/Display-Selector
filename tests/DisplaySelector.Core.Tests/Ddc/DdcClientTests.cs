using System.Diagnostics;
using DisplaySelector.Core.Ddc;

namespace DisplaySelector.Core.Tests.Ddc;

public class DdcClientTests
{
    private static readonly TimeSpan FastRetry = TimeSpan.FromMilliseconds(5);

    [Fact]
    public async Task GetCapabilitiesAsync_TransientFailure_RetriesThenSucceeds()
    {
        var monitor = new FakePhysicalMonitor
        {
            CapabilitiesFailuresRemaining = 2,
            Capabilities = "(vcp(60(0F 11 12)))",
        };
        var client = new DdcClient(maxAttempts: 3, retryDelay: FastRetry);

        var result = await client.GetCapabilitiesAsync(monitor);

        Assert.Equal("(vcp(60(0F 11 12)))", result);
        Assert.Equal(3, monitor.CapabilitiesCalls);
    }

    [Fact]
    public async Task GetCapabilitiesAsync_AllAttemptsFail_ThrowsNotSupported()
    {
        var monitor = new FakePhysicalMonitor { CapabilitiesFailuresRemaining = 10 };
        var client = new DdcClient(maxAttempts: 3, retryDelay: FastRetry);

        var exception = await Assert.ThrowsAsync<DdcException>(() => client.GetCapabilitiesAsync(monitor));

        Assert.Equal(DdcError.NotSupported, exception.Code);
        Assert.Equal(3, monitor.CapabilitiesCalls);
        Assert.IsType<DdcNativeException>(exception.InnerException);
    }

    [Fact]
    public async Task GetCurrentInputAsync_MasksToLowByte()
    {
        var monitor = new FakePhysicalMonitor { CurrentRawValue = 0x010F };
        var client = new DdcClient(maxAttempts: 3, retryDelay: FastRetry);

        var result = await client.GetCurrentInputAsync(monitor);

        Assert.Equal(0x0F, result);
        Assert.Equal(0x60, monitor.LastVcpCode);
    }

    [Theory]
    [InlineData(0x1FFu, 0xFF)]
    [InlineData(0xAB12u, 0x12)]
    public async Task GetCurrentInputAsync_MasksArbitraryHighBits(uint raw, byte expected)
    {
        var monitor = new FakePhysicalMonitor { CurrentRawValue = raw };
        var client = new DdcClient(maxAttempts: 3, retryDelay: FastRetry);

        Assert.Equal(expected, await client.GetCurrentInputAsync(monitor));
    }

    [Fact]
    public async Task GetCurrentInputAsync_AllAttemptsFail_ThrowsNoResponse()
    {
        var monitor = new FakePhysicalMonitor { VcpFailuresRemaining = 10 };
        var client = new DdcClient(maxAttempts: 3, retryDelay: FastRetry);

        var exception = await Assert.ThrowsAsync<DdcException>(() => client.GetCurrentInputAsync(monitor));

        Assert.Equal(DdcError.NoResponse, exception.Code);
        Assert.Equal(3, monitor.VcpCalls);
    }

    [Fact]
    public async Task SetInputAsync_WritesInputSource_AndRetriesTransientFailure()
    {
        var monitor = new FakePhysicalMonitor { SetFailuresRemaining = 1 };
        var client = new DdcClient(maxAttempts: 3, retryDelay: FastRetry);

        await client.SetInputAsync(monitor, 0x11);

        Assert.Equal(2, monitor.SetCalls);
        Assert.Equal(0x60, monitor.LastVcpCode);
        Assert.Equal(0x11u, monitor.LastSetValue);
    }

    [Fact]
    public async Task SetInputAsync_AllAttemptsFail_ThrowsNoResponse()
    {
        var monitor = new FakePhysicalMonitor { SetFailuresRemaining = 10 };
        var client = new DdcClient(maxAttempts: 3, retryDelay: FastRetry);

        var exception = await Assert.ThrowsAsync<DdcException>(() => client.SetInputAsync(monitor, 0x11));

        Assert.Equal(DdcError.NoResponse, exception.Code);
        Assert.Equal(3, monitor.SetCalls);
    }

    [Fact]
    public async Task Retries_AreSpacedByRetryDelay()
    {
        var monitor = new FakePhysicalMonitor { VcpFailuresRemaining = 1 };
        var client = new DdcClient(maxAttempts: 2, retryDelay: TimeSpan.FromMilliseconds(60));
        var stopwatch = Stopwatch.StartNew();

        await client.GetCurrentInputAsync(monitor);

        stopwatch.Stop();
        Assert.True(stopwatch.Elapsed >= TimeSpan.FromMilliseconds(50), $"Elapsed was {stopwatch.Elapsed}.");
    }

    [Fact]
    public async Task Call_ExceedsTimeout_ThrowsNoResponse()
    {
        var monitor = new FakePhysicalMonitor { BlockFor = TimeSpan.FromSeconds(2) };
        var client = new DdcClient(maxAttempts: 1, retryDelay: FastRetry, timeout: TimeSpan.FromMilliseconds(100));
        var stopwatch = Stopwatch.StartNew();

        var exception = await Assert.ThrowsAsync<DdcException>(() => client.GetCurrentInputAsync(monitor));

        stopwatch.Stop();
        Assert.Equal(DdcError.NoResponse, exception.Code);
        Assert.True(stopwatch.Elapsed < TimeSpan.FromSeconds(1), $"Elapsed was {stopwatch.Elapsed}.");
    }

    [Fact]
    public async Task Call_ExceedsTimeout_DoesNotRetryAfterTimeout()
    {
        var monitor = new FakePhysicalMonitor
        {
            BlockFor = TimeSpan.FromMilliseconds(120),
            VcpFailuresRemaining = 10,
        };
        var client = new DdcClient(
            maxAttempts: 3,
            retryDelay: TimeSpan.FromMilliseconds(5),
            timeout: TimeSpan.FromMilliseconds(30));

        var exception = await Assert.ThrowsAsync<DdcException>(() => client.GetCurrentInputAsync(monitor));

        Assert.Equal(DdcError.NoResponse, exception.Code);
        await Task.Delay(600);
        Assert.Equal(1, monitor.VcpCalls);
    }

    [Fact]
    public async Task CancelledCall_ThrowsOperationCanceled()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        var monitor = new FakePhysicalMonitor();
        var client = new DdcClient(maxAttempts: 3, retryDelay: FastRetry);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => client.GetCapabilitiesAsync(monitor, cts.Token));
    }

    private sealed class FakePhysicalMonitor : IPhysicalMonitor
    {
        public string Description => "Fake Monitor";

        public int CapabilitiesFailuresRemaining { get; set; }

        public int VcpFailuresRemaining { get; set; }

        public int SetFailuresRemaining { get; set; }

        public int CapabilitiesCalls { get; private set; }

        public int VcpCalls { get; private set; }

        public int SetCalls { get; private set; }

        public string Capabilities { get; set; } = string.Empty;

        public uint CurrentRawValue { get; set; } = 0x0F;

        public byte LastVcpCode { get; private set; }

        public uint LastSetValue { get; private set; }

        public TimeSpan BlockFor { get; set; }

        public string GetCapabilitiesString()
        {
            CapabilitiesCalls++;
            Block();
            if (CapabilitiesFailuresRemaining > 0)
            {
                CapabilitiesFailuresRemaining--;
                throw new DdcNativeException(nameof(GetCapabilitiesString), unchecked((int)0xC0262589));
            }

            return Capabilities;
        }

        public (uint CurrentValue, uint MaximumValue) GetVcpFeature(byte code)
        {
            VcpCalls++;
            LastVcpCode = code;
            Block();
            if (VcpFailuresRemaining > 0)
            {
                VcpFailuresRemaining--;
                throw new DdcNativeException(nameof(GetVcpFeature), unchecked((int)0xC0262589));
            }

            return (CurrentRawValue, 0x12);
        }

        public void SetVcpFeature(byte code, uint value)
        {
            SetCalls++;
            LastVcpCode = code;
            Block();
            if (SetFailuresRemaining > 0)
            {
                SetFailuresRemaining--;
                throw new DdcNativeException(nameof(SetVcpFeature), unchecked((int)0xC0262589));
            }

            LastSetValue = value;
        }

        public void Dispose()
        {
        }

        private void Block()
        {
            if (BlockFor > TimeSpan.Zero)
            {
                Thread.Sleep(BlockFor);
            }
        }
    }
}
