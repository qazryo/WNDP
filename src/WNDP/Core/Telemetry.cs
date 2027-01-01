using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using WntdcNative;

namespace Wndp;

/// <summary>Samples load for the whole session, so history stays complete while other pages are open.</summary>
internal sealed class Telemetry
{
    private readonly DiagnosticsEngine _engine;
    private readonly Poller _live;
    private readonly Poller _slow;
    private long _rx, _tx, _stamp;
    private double? _disk;

    public TelemetryHistoryBuffer History { get; } = new();
    public GpuMetrics? Gpu { get; private set; }
    public uint MemoryLoad { get; private set; }

    /// <summary>Skips the costly GPU and disk queries, for example while the window is minimized.</summary>
    public bool Paused { get; set; }

    public event Action? Sampled;

    public Telemetry(DiagnosticsEngine engine)
    {
        _engine = engine;
        _live = new Poller(1, SampleAsync);
        _slow = new Poller(5, SampleSlowAsync);
    }

    public void Start()
    {
        _live.Start();
        _slow.Start();
    }

    public void Stop()
    {
        _live.Stop();
        _slow.Stop();
    }

    public void Refresh() => _ = _slow.RunAsync();

    private async Task SampleSlowAsync()
    {
        if (Paused) return;
        var (gpu, disk) = await Task.Run(async () =>
            (await DiagnosticsEngine.GetUnifiedGpuMetricsAsync(), DiagnosticsEngine.SampleDiskKbs()));
        (Gpu, _disk) = (gpu, disk);
    }

    private Task SampleAsync()
    {
        var cpu = _engine.SampleCpuPercent();

        var memory = new NativeMethods.MemoryStatusEx { Length = (uint)Marshal.SizeOf<NativeMethods.MemoryStatusEx>() };
        if (NativeMethods.GlobalMemoryStatusEx(ref memory)) MemoryLoad = memory.MemoryLoad;

        double commit = 0;
        if (NativeMethods.GetPerformanceInfo(out var info, (uint)Marshal.SizeOf<NativeMethods.PerformanceInformation>()) && info.CommitLimit > 0)
            commit = 100.0 * (double)info.CommitTotal / (double)info.CommitLimit;

        long rx = 0, tx = 0;
        foreach (var adapter in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (adapter.OperationalStatus != OperationalStatus.Up || adapter.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
            var stats = adapter.GetIPStatistics();
            rx += stats.BytesReceived;
            tx += stats.BytesSent;
        }
        var now = Environment.TickCount64;
        double down = 0, up = 0;
        if (_stamp > 0 && now > _stamp)
        {
            var seconds = (now - _stamp) / 1000.0;
            down = Math.Max(0, rx - _rx) / seconds / 1024.0;
            up = Math.Max(0, tx - _tx) / seconds / 1024.0;
        }
        (_rx, _tx, _stamp) = (rx, tx, now);

        var gpu = Paused ? null : Gpu;
        History.Record(new TelemetrySample(
            DateTime.UtcNow, cpu, MemoryLoad, commit,
            gpu?.LoadPercentValue, gpu?.VramPercentValue,
            null, Paused ? double.NaN : _disk ?? double.NaN,
            down, up,
            gpu?.TempCelsiusValue, gpu?.PowerWattsValue));
        Sampled?.Invoke();
        return Task.CompletedTask;
    }
}
