using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using WntdcNative;

namespace Wndp;

internal sealed class MemoryView : IView
{
    private readonly KeyValueList _memory = new();
    private readonly KeyValueList _kernel = new();
    private readonly Poller _poller;

    public UIElement Root { get; }

    public MemoryView()
    {
        _poller = new Poller(3, LoadAsync);
        var cards = new CardColumns();
        cards.Children.Add(Ui.Card(_memory, "Memory pressure and paging"));
        cards.Children.Add(Ui.Card(_kernel, "Kernel and I/O"));
        Root = new ScrollViewer { Content = cards };
    }

    private async Task LoadAsync()
    {
        var s = await Task.Run(() => DiagnosticsEngine.CaptureExtendedSnapshotAsync());
        _memory.Set("RAM", s.RamUsed, Ui.Load(s.RamPercent));
        _memory.Set("Commit", s.CommitCharge);
        _memory.Set("Commit peak", s.CommitPeak);
        _memory.Set("DIMM", s.DimmSlots);
        _memory.Set("Paged pool", s.KernelPoolPaged);
        _memory.Set("Non-paged pool", s.KernelPoolNonPaged);
        _memory.Set("System cache", s.SystemCache);
        _memory.Set("Pagefile", s.Pagefile);
        _memory.Set("Pagefile peak", s.PagefilePeak);
        _memory.Set("Page faults", s.PageFaultsPerSec);
        _memory.Set("Pages", s.PagesPerSec);
        _memory.Set("Page reads", s.PageReadsPerSec);
        _memory.Set("Cache faults", s.CacheFaultsPerSec);

        _kernel.Set("Dispatcher", s.KernelOps);
        _kernel.Set("Interrupts", s.InterruptsPerSec);
        _kernel.Set("CPU queue", s.ProcQueueLength);
        _kernel.Set("DPC time", s.DpcPercent);
        _kernel.Set("Privileged", s.PrivPercent);
        _kernel.Set("Disk I/O", s.DiskIo);
        _kernel.Set("IOPS / queue", s.DiskIopsQueue);
        _kernel.Set("Power plan", s.ActivePowerScheme);
        _kernel.Set("Game Mode", s.GameMode);
        _kernel.Set("HAGS", s.Hags);
    }

    public void Activate() => _poller.Start();
    public void Deactivate() => _poller.Stop();
    public void Reload() => _ = _poller.RunAsync();
}

internal sealed class BenchmarkView : IView
{
    private readonly KeyValueList _result = new();

    public UIElement Root { get; }

    public BenchmarkView()
    {
        var stack = new StackPanel { Spacing = 10 };
        stack.Children.Add(Ui.Text(L.T("Measures floating-point CPU time and sequential memory bandwidth. Close heavy applications for comparable results."), 12, Ui.Muted));
        Button? run = null;
        run = Ui.Button("Run benchmark", async () =>
        {
            run!.IsEnabled = false;
            Host.Status("Running benchmark...");
            try
            {
                var r = await DiagnosticsEngine.RunMicrobenchmarkAsync();
                _result.Set("Finished", r.RanAt.ToString("HH:mm:ss"));
                _result.Set("CPU workload", $"{r.CpuMs:0.00} ms");
                _result.Set("Memory pass", $"{r.MemMs:0.00} ms");
                _result.Set("Throughput", $"{r.ThroughputMbPerSec:0} MB/s");
                _result.Set("Checksum", r.Checksum.ToString());
                Host.Status("Benchmark finished.");
            }
            finally { run.IsEnabled = true; }
        }, "\uE768", ButtonKind.Primary);
        stack.Children.Add(run);
        stack.Children.Add(Ui.Card(_result));
        Root = stack;
    }

    public void Activate() { }
    public void Deactivate() { }
    public void Reload() { }
}

internal static class PerformanceViews
{
    public static IView Cores()
    {
        var table = new TableView<CpuCoreRow>(() => DiagnosticsEngine.GetPerCoreCpuLoad(),
            new("Logical processor", c => c.CoreLabel, 220),
            new("Load %", c => c.LoadPercent, 100),
            new("Frequency", c => c.Frequency))
        {
            RefreshSeconds = 3,
            EmptyText = "Windows returned no per-processor counters."
        };
        table.WithRefresh();
        return table;
    }

    public static IView Samplers()
    {
        var dpc = false;
        var progress = new ProgressBar { Width = 180, Maximum = 100, VerticalAlignment = VerticalAlignment.Center };
        var table = new TableView<PdhSampleRow>(null,
            new("Counter", r => r.Counter),
            new("Average", r => r.Average, 110),
            new("Peak", r => r.Peak, 110),
            new("Minimum", r => r.Min, 110),
            new("Unit", r => r.Unit, 90))
        {
            EmptyText = "Run a 5-second sampler to see results."
        };
        table.Loader = () => DiagnosticsEngine.RunPdhSamplerAsync(dpc,
            p => progress.DispatcherQueue.TryEnqueue(() => progress.Value = p)).GetAwaiter().GetResult();

        Task Run(bool dpcMode)
        {
            dpc = dpcMode;
            progress.Value = 0;
            Host.Status("Sampling for 5 seconds...");
            return table.LoadAsync();
        }
        table.Action("Sample system counters", _ => Run(false), "\uE768", ButtonKind.Primary, needsSelection: false)
             .Action("Sample DPC / ISR", _ => Run(true), "\uE768", needsSelection: false);
        table.Toolbar.Children.Add(progress);
        return new ManualView(table);
    }
}

/// <summary>A view whose data is produced only on an explicit button press.</summary>
internal sealed class ManualView(IView inner) : IView
{
    public UIElement Root => inner.Root;
    public void Activate() { }
    public void Deactivate() { }
    public void Reload() { }
}
