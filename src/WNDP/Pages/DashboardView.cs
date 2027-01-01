using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using WntdcNative;

namespace Wndp;

internal sealed class Metric
{
    private readonly TextBlock _value = Ui.Text("--", 28, bold: true);
    private readonly TextBlock _detail = Ui.Text(" ", 12, Ui.Muted);
    private readonly Sparkline _line;

    public Border Card { get; }

    public Metric(string title, double maximum = 100)
    {
        _line = new Sparkline { Maximum = maximum };
        var stack = new StackPanel { Spacing = 4 };
        stack.Children.Add(Ui.Text(title, 12, Ui.Muted, bold: true));
        stack.Children.Add(_value);
        stack.Children.Add(_detail);
        stack.Children.Add(_line);
        Card = Ui.Card(stack);
    }

    public void Push(string value, string detail, double sample, bool colorByLoad = true)
    {
        _value.Text = value;
        _value.Foreground = colorByLoad ? Ui.Load(sample) : Ui.Foreground;
        _detail.Text = detail;
        _line.Add(sample);
    }
}

internal sealed class DashboardView : IView
{
    private readonly DiagnosticsEngine _engine;
    private readonly Metric _cpu = new("CPU");
    private readonly Metric _ram = new("MEMORY");
    private readonly Metric _gpu = new("GPU");
    private readonly Metric _net = new("NETWORK", maximum: 0);
    private readonly KeyValueList _system = new();
    private readonly KeyValueList _processor = new();
    private readonly KeyValueList _graphics = new();
    private readonly KeyValueList _storage = new();
    private readonly KeyValueList _network = new();
    private readonly KeyValueList _security = new();
    private readonly KeyValueList _power = new();
    private readonly StackPanel _topCpu = new() { Spacing = 2 };
    private readonly StackPanel _topRam = new() { Spacing = 2 };
    private readonly Poller _live;
    private readonly Poller _details;
    private readonly Poller _gpuPoll;
    private bool _hardwareLoaded;
    private bool _gpuMissing;
    private long _netRx, _netTx, _netStamp;

    public UIElement Root { get; }

    public DashboardView(DiagnosticsEngine engine)
    {
        _engine = engine;
        _live = new Poller(1, SampleLiveAsync);
        _details = new Poller(10, LoadDetailsAsync);
        _gpuPoll = new Poller(5, LoadGpuAsync);

        var metrics = new CardColumns { MinColumnWidth = 230 };
        foreach (var metric in new[] { _cpu, _ram, _gpu, _net }) metrics.Children.Add(metric.Card);

        var actions = new WrapRow();
        actions.Children.Add(Ui.Button("Flush DNS", () =>
        {
            Host.Status(DiagnosticsEngine.FlushDnsNative());
            return Task.CompletedTask;
        }, "\uE74D"));
        actions.Children.Add(Ui.Button("Task Manager", () =>
        {
            AppDiscovery.LaunchUserLevelApp(System.IO.Path.Combine(Environment.SystemDirectory, "Taskmgr.exe"));
            return Task.CompletedTask;
        }, "\uE9D9"));
        foreach (var (label, target) in new[] { ("Temp cleanup", "Storage"), ("Services", "Services"), ("Event logs", "Events") })
        {
            actions.Children.Add(Ui.Button(label, () =>
            {
                Host.Navigate(target);
                return Task.CompletedTask;
            }));
        }

        var cards = new CardColumns();
        foreach (var (title, content) in new (string, UIElement)[]
        {
            ("System", _system), ("Processor and memory", _processor), ("Top CPU (click to inspect)", _topCpu),
            ("Graphics", _graphics), ("Storage", _storage), ("Top memory (click to inspect)", _topRam),
            ("Network", _network), ("Security", _security), ("Power and thermals", _power)
        })
        {
            cards.Children.Add(Ui.Card(content, title));
        }

        var page = new StackPanel { Spacing = 10, Padding = new Thickness(0, 0, 12, 0) };
        page.Children.Add(metrics);
        page.Children.Add(actions);
        page.Children.Add(cards);
        Root = new ScrollViewer { Content = page };
    }

    public void Activate()
    {
        _live.Start();
        _details.Start();
        _gpuPoll.Start();
        if (!_hardwareLoaded) _ = LoadHardwareAsync(force: false);
    }

    public void Deactivate()
    {
        _live.Stop();
        _details.Stop();
        _gpuPoll.Stop();
    }

    public void Reload()
    {
        _gpuMissing = false;
        _ = _details.RunAsync();
        _ = _gpuPoll.RunAsync();
        _ = LoadHardwareAsync(force: true);
    }

    private Task SampleLiveAsync()
    {
        var cpu = _engine.SampleCpuPercent();
        _cpu.Push($"{cpu:0}%", $"{Environment.ProcessorCount} logical processors", cpu);

        var memory = new NativeMethods.MemoryStatusEx { Length = (uint)Marshal.SizeOf<NativeMethods.MemoryStatusEx>() };
        if (NativeMethods.GlobalMemoryStatusEx(ref memory))
        {
            var up = TimeSpan.FromMilliseconds(NativeMethods.GetTickCount64());
            _ram.Push($"{memory.MemoryLoad}%", $"Uptime {up.Days}d {up.Hours:00}:{up.Minutes:00}:{up.Seconds:00}", memory.MemoryLoad);
        }

        long rx = 0, tx = 0;
        foreach (var adapter in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (adapter.OperationalStatus != OperationalStatus.Up || adapter.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
            var stats = adapter.GetIPStatistics();
            rx += stats.BytesReceived;
            tx += stats.BytesSent;
        }
        var now = Environment.TickCount64;
        if (_netStamp > 0 && now > _netStamp)
        {
            var seconds = (now - _netStamp) / 1000.0;
            var down = Math.Max(0, rx - _netRx) / seconds;
            var up = Math.Max(0, tx - _netTx) / seconds;
            _net.Push(Rate(down), $"Down {Rate(down)}  \u00B7  Up {Rate(up)}", down, colorByLoad: false);
        }
        (_netRx, _netTx, _netStamp) = (rx, tx, now);
        return Task.CompletedTask;
    }

    private static string Rate(double bytes) =>
        bytes >= 1_048_576 ? $"{bytes / 1_048_576:0.0} MB/s" : $"{bytes / 1024:0} KB/s";

    private async Task LoadGpuAsync()
    {
        if (_gpuMissing) return;
        var gpu = await Task.Run(DiagnosticsEngine.GetNvidiaMetricsAsync);
        if (!gpu.Valid)
        {
            // Without nvidia-smi there is nothing to poll; avoid spawning a process every few seconds.
            _gpuMissing = true;
            _gpu.Push("N/A", "Live GPU load needs an NVIDIA driver", 0, colorByLoad: false);
            _graphics.Set("VRAM", "Unavailable");
            return;
        }
        double.TryParse(gpu.GpuLoad.Replace("%", "").Trim(), System.Globalization.CultureInfo.InvariantCulture, out var load);
        _gpu.Push($"{load:0}%", $"{gpu.Temp}  \u00B7  {gpu.Power}", load);
        _graphics.Set("VRAM", $"{gpu.VramUsed} / {gpu.VramTotal}");
        _graphics.Set("Clocks", $"Core {gpu.CoreClock}, memory {gpu.MemClock}, {gpu.PState}");
    }

    private async Task LoadDetailsAsync()
    {
        var (snap, top) = await Task.Run(async () =>
        {
            (List<TopProcEntry> TopCpu, List<TopProcEntry> TopRam) consumers;
            lock (_engine) consumers = _engine.SampleTopConsumers();
            return (await DiagnosticsEngine.CaptureExtendedSnapshotAsync(), consumers);
        });
        if (Host.Closing) return;

        _system.Set("Windows", snap.OsEdition);
        _system.Set("Version", snap.OsVersionBuild);
        _system.Set("Architecture", $"{snap.Architecture}, {snap.FirmwareType}");
        _system.Set("Installed", snap.InstallDateText);
        _system.Set("Host / user", snap.HostUser);
        _system.Set("Rights", snap.Privilege, DiagnosticsEngine.IsElevated() ? Ui.Good : Ui.Warn);
        _system.Set("Model", snap.SystemModel);
        _system.Set("Mainboard", snap.Mainboard);
        _system.Set("BIOS", snap.BiosVersion);
        _system.Set("Serial", snap.BoardSerial);
        _system.Set("UUID", snap.SystemUuid);
        _system.Set("Booted", snap.BootTimeText);

        _processor.Set("CPU", snap.CpuModel);
        _processor.Set("Identifier", snap.CpuIdentifier);
        _processor.Set("Topology", snap.CpuTopology);
        _processor.Set("Clock", snap.CpuClock);
        _processor.Set("Cache", snap.CpuCache);
        _processor.Set("RAM", $"{snap.RamInstalledGb:0.0} GB installed, {snap.RamVisibleGb:0.0} GB usable");
        _processor.Set("In use", $"{snap.RamUsedGb:0.0} GB used, {snap.RamFreeGb:0.0} GB free", Ui.Load(snap.RamPercent));
        _processor.Set("DIMM", snap.DimmSlots);
        _processor.Set("Commit", snap.CommitCharge);
        _processor.Set("Kernel pools", $"Paged {snap.KernelPoolPaged}, non-paged {snap.KernelPoolNonPaged}");
        _processor.Set("Pagefile", snap.Pagefile);
        _processor.Set("Processes", $"{snap.ProcessCount:N0} ({snap.ThreadCount:N0} threads, {snap.HandleCount:N0} handles)");

        _graphics.Set("GPU", snap.PrimaryGpu);
        _graphics.Set("Secondary", snap.SecondaryGpu);
        _graphics.Set("Driver", snap.GpuDriver);
        _graphics.Set("Display", snap.Display);
        _graphics.Set("HAGS", snap.Hags);
        _graphics.Set("Game Mode", snap.GameMode);

        _storage.Set("Drives", $"{snap.PhysicalDiskCount} ({snap.PhysicalDiskTotalGb:0.0} GB)");
        _storage.Set("Volume C:", $"{snap.VolCUsedGb:0.0} / {snap.VolCTotalGb:0.0} GB, {snap.VolCFreeGb:0.0} GB free", Ui.Load(snap.VolCPercent));
        _storage.Set("Other volumes", snap.OtherVolumesSummary);
        _storage.Set("Throughput", snap.DiskIo);
        _storage.Set("IOPS / queue", snap.DiskIopsQueue);

        _network.Set("Adapter", snap.NetAdapter);
        _network.Set("IPv4 / gateway", snap.NetIpGw);
        _network.Set("DNS", string.IsNullOrEmpty(snap.NetSecondaryDns) ? snap.NetPrimaryDns : $"{snap.NetPrimaryDns}, {snap.NetSecondaryDns}");
        _network.Set("MAC", snap.NetMac);
        _network.Set("Link", $"{snap.NetSpeed}, MTU {snap.NetMtu}, {snap.NetDhcp}");
        _network.Set("IPv6", snap.NetIpv6Summary);
        _network.Set("TCP", snap.TcpSummary);
        _network.Set("TCP waiting", snap.TcpWaitSummary);
        var ping = await DiagnosticsEngine.MeasurePingAsync();
        if (Host.Closing) return;
        _network.Set("Ping 1.1.1.1", ping);

        _security.Set("Secure Boot", snap.SecureBoot, snap.SecureBoot is "ON" or "ENABLED" ? Ui.Good : Ui.Warn);
        _security.Set("VBS / HVCI", snap.VbsHvci);
        _security.Set("TPM", snap.TpmSummary);
        _security.Set("Firewall", snap.FirewallSummary);
        _security.Set("Defender", snap.Defender);
        _security.Set("Tamper", snap.DefenderTamper, snap.DefenderTamper == "ON" ? Ui.Good : Ui.Warn);
        _security.Set("Updates", snap.HotfixSummary);
        _security.Set("Services", snap.ServicesSummary);

        _power.Set("Power plan", snap.ActivePowerScheme);
        _power.Set("Source", snap.PowerSummary);

        FillTop(_topCpu, top.TopCpu);
        FillTop(_topRam, top.TopRam);
    }

    private async Task LoadHardwareAsync(bool force)
    {
        _hardwareLoaded = true;
        try
        {
            var (disks, battery) = await Task.Run(() =>
                (DiagnosticsEngine.GetPhysicalDiskHealth(force), DiagnosticsEngine.GetBatteryAndThermal()));

            _storage.Set("Disk health",
                disks.Count == 0 ? "Unavailable" : string.Join(", ", disks.Select(d => $"{d.BusType} {d.MediaType}: {d.HealthStatus}")),
                disks.Count > 0 && disks.All(d => d.HealthStatus == "Healthy") ? Ui.Good : Ui.Warn);

            if (battery.HasBattery)
            {
                _power.Set("Battery", $"{battery.ChargePercent}%, {battery.AcState}");
                _power.Set("Health", battery.DesignCapacityMwh > 0 ? $"{battery.HealthPercent:0.0}% (wear {battery.WearPercent:0.0}%)" : "Not exposed");
            }
            else _power.Set("Battery", "No battery");

            _power.Set("Thermals", battery.ThermalZones.Count == 0
                ? "Not exposed by firmware"
                : $"{battery.ThermalZones.Max(z => z.Celsius):0.0} \u00B0C ({battery.ThermalZones.Count} zones)");
        }
        catch (Exception ex) { Log.Error(ex); }
    }

    private static void FillTop(StackPanel panel, List<TopProcEntry> entries)
    {
        for (var i = 0; i < entries.Count; i++)
        {
            if (i >= panel.Children.Count)
            {
                var button = new HyperlinkButton { Padding = new Thickness(0, 2, 0, 2) };
                button.Click += async (s, _) =>
                {
                    if (((HyperlinkButton)s).Tag is TopProcEntry entry) await InspectAsync(entry);
                };
                panel.Children.Add(button);
            }
            var link = (HyperlinkButton)panel.Children[i];
            link.Tag = entries[i];
            link.Content = Ui.Text($"{entries[i].Name} ({entries[i].Pid})   {entries[i].MetricText}", 12);
        }
        while (panel.Children.Count > entries.Count) panel.Children.RemoveAt(panel.Children.Count - 1);
    }

    private static async Task InspectAsync(TopProcEntry entry)
    {
        var body = await Task.Run(() =>
        {
            var path = DiagnosticsEngine.TryGetProcessPathFast(entry.Pid);
            var (modules, summary, error) = DiagnosticsEngine.GetProcessModules(entry.Pid);
            var lines = new System.Text.StringBuilder()
                .AppendLine($"Process : {entry.Name} (PID {entry.Pid})")
                .AppendLine($"Metric  : {entry.MetricText}")
                .AppendLine($"Path    : {(string.IsNullOrEmpty(path) ? "Protected or inaccessible" : path)}")
                .AppendLine($"Modules : {summary} {error}")
                .AppendLine();
            foreach (var module in modules.Take(40)) lines.AppendLine($"{module.Name}  {module.SizeKb} KB  {module.Version}");
            return lines.ToString();
        });
        await Host.DetailAsync($"{entry.Name} (PID {entry.Pid})", body);
    }
}
