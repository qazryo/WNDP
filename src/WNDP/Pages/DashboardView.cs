using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using WntdcNative;

namespace Wndp;

internal sealed class Metric
{
    private readonly TextBlock _value = Ui.Text("--", 28, bold: true);
    private readonly TextBlock _detail = Ui.Text(" ", 12, Ui.Muted);
    private readonly TextBlock _stats = Ui.Text(" ", 11, Ui.Muted);
    private readonly Sparkline _line;

    public Border Card { get; }

    public Metric(string title, double maximum = 100)
    {
        _line = new Sparkline { Maximum = maximum };
        var stack = new StackPanel { Spacing = 4 };
        var culture = System.Globalization.CultureInfo.GetCultureInfo(L.Turkish ? "tr-TR" : "en-US");
        stack.Children.Add(Ui.Text(L.T(title).ToUpper(culture), 12, Ui.Muted, bold: true));
        stack.Children.Add(_value);
        stack.Children.Add(_detail);
        stack.Children.Add(_line);
        stack.Children.Add(_stats);
        Card = Ui.Card(stack);
    }

    public void Show(string value, string detail, double? load = null)
    {
        _value.Text = value;
        _value.Foreground = load is { } pct ? Ui.Load(pct) : Ui.Foreground;
        _detail.Text = detail;
        ToolTipService.SetToolTip(_detail, detail.Length > 30 ? detail : null);
    }

    public void Plot(TelemetrySeriesStats series, double fill, Func<double, string> format)
    {
        _line.Set(series.Values, fill);
        _stats.Text = series.HasData
            ? L.F("Avg {0}  \u00B7  Peak {1}", format(series.Average!.Value), format(series.Peak!.Value))
            : L.T("No data yet");
    }
}
internal sealed class DashboardView : IView
{
    private readonly DiagnosticsEngine _engine;
    private readonly Telemetry _telemetry;
    private readonly Metric _cpu = new("CPU");
    private readonly Metric _ram = new("MEMORY");
    private readonly Metric _gpu = new("GPU");
    private readonly Metric _disk = new("DISK", maximum: 0);
    private readonly Metric _net = new("NETWORK", maximum: 0);
    private readonly ComboBox _range = new() { MinWidth = 170 };
    private readonly KeyValueList _system = new();
    private readonly KeyValueList _processor = new();
    private readonly KeyValueList _graphics = new();
    private readonly KeyValueList _storage = new();
    private readonly KeyValueList _network = new();
    private readonly KeyValueList _security = new();
    private readonly KeyValueList _power = new();
    private readonly StackPanel _topCpu = new() { Spacing = 2 };
    private readonly StackPanel _topRam = new() { Spacing = 2 };
    private readonly Poller _details;
    private bool _hardwareLoaded;
    private bool _subscribed;

    public UIElement Root { get; }

    public DashboardView(DiagnosticsEngine engine, Telemetry telemetry)
    {
        _engine = engine;
        _telemetry = telemetry;
        _details = new Poller(10, LoadDetailsAsync);

        var metrics = new CardColumns { MinColumnWidth = 200 };
        foreach (var metric in new[] { _cpu, _ram, _gpu, _disk, _net }) metrics.Children.Add(metric.Card);

        foreach (var name in new[] { "Last 1 minute", "Last 5 minutes", "Last 30 minutes" }) _range.Items.Add(L.T(name));
        _range.SelectedIndex = 0;
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(_range, L.T("Graph time range"));
        _range.SelectionChanged += (_, _) => Render();

        var actions = new WrapRow();
        actions.Children.Add(_range);
        actions.Children.Add(Ui.Button("Flush DNS cache", async () =>
        {
            if (await Host.CanChangeAsync()) Host.Status(DiagnosticsEngine.FlushDnsNative());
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
        if (!_subscribed)
        {
            _telemetry.Sampled += Render;
            _subscribed = true;
        }
        Render();
        _details.Start();
        if (!_hardwareLoaded) _ = LoadHardwareAsync(force: false);
    }

    public void Deactivate()
    {
        _telemetry.Sampled -= Render;
        _subscribed = false;
        _details.Stop();
    }

    public void Reload()
    {
        _ = _details.RunAsync();
        _ = LoadHardwareAsync(force: true);
    }

    private void Render()
    {
        var window = TimeSpan.FromMinutes(_range.SelectedIndex switch { 1 => 5, 2 => 30, _ => 1 });
        var history = _telemetry.History;
        var samples = history.GetWindow(window);
        if (samples.Count == 0) return;
        var last = samples[^1];
        var fill = (last.TimestampUtc - samples[0].TimestampUtc) / window;

        static string Percent(double v) => $"{v:0}%";
        var up = TimeSpan.FromMilliseconds(NativeMethods.GetTickCount64());

        _cpu.Show(Percent(last.CpuPercent), L.F("{0} logical processors", Environment.ProcessorCount), last.CpuPercent);
        _cpu.Plot(history.GetSeriesStats(window, s => s.CpuPercent), fill, Percent);
        _ram.Show(Percent(last.RamPercent), L.F("Uptime {0}d {1:00}:{2:00}:{3:00}", up.Days, up.Hours, up.Minutes, up.Seconds), last.RamPercent);
        _ram.Plot(history.GetSeriesStats(window, s => s.RamPercent), fill, Percent);

        ShowGpu();
        _gpu.Plot(history.GetSeriesStats(window, s => s.GpuPercent), fill, Percent);

        _disk.Show(double.IsFinite(last.DiskIoKbs) ? Rate(last.DiskIoKbs) : "N/A", L.T("Read and write, all disks"));
        _disk.Plot(history.GetSeriesStats(window, s => s.DiskIoKbs), fill, Rate);
        _net.Show(Rate(last.NetRxKbs), $"\u2193 {Rate(last.NetRxKbs)}  \u00B7  \u2191 {Rate(last.NetTxKbs)}");
        _net.Plot(history.GetSeriesStats(window, s => s.NetRxKbs + s.NetTxKbs), fill, Rate);
    }

    private static string Rate(double kbs) => kbs >= 1024 ? $"{kbs / 1024:0.0} MB/s" : $"{kbs:0} KB/s";

    private void ShowGpu()
    {
        if (_telemetry.Gpu is not { } gpu) return;
        var measured = gpu.Origin == MetricOrigin.Measured;
        if (gpu.LoadPercentValue is { } load)
            _gpu.Show($"{load:0}%", measured ? $"{gpu.Temp}  \u00B7  {gpu.Power}" : L.F("{0}, Windows counter (estimate)", gpu.Vendor), load);
        else
            _gpu.Show("N/A", L.T("This GPU reports no load counter"));

        _graphics.Set("VRAM", measured ? $"{gpu.VramUsed} / {gpu.VramTotal}" : gpu.VramTotal);
        _graphics.Set("Clocks", measured ? L.F("Core {0}, memory {1}, {2}", gpu.CoreClock, gpu.MemClock, gpu.PState) : "N/A");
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
        _processor.Set("RAM", L.F("{0:0.0} GB installed, {1:0.0} GB usable", snap.RamInstalledGb, snap.RamVisibleGb));
        _processor.Set("In use", L.F("{0:0.0} GB used, {1:0.0} GB free", snap.RamUsedGb, snap.RamFreeGb), Ui.Load(snap.RamPercent));
        _processor.Set("DIMM", snap.DimmSlots);
        _processor.Set("Commit", snap.CommitCharge);
        _processor.Set("Kernel pools", L.F("Paged {0}, non-paged {1}", snap.KernelPoolPaged, snap.KernelPoolNonPaged));
        _processor.Set("Pagefile", snap.Pagefile);
        _processor.Set("Processes", L.F("{0:N0} ({1:N0} threads, {2:N0} handles)", snap.ProcessCount, snap.ThreadCount, snap.HandleCount));

        _graphics.Set("GPU", snap.PrimaryGpu);
        _graphics.Set("Secondary", snap.SecondaryGpu);
        _graphics.Set("Driver", snap.GpuDriver);
        _graphics.Set("Display", snap.Display);
        _graphics.Set("HAGS", snap.Hags);
        _graphics.Set("Game Mode", snap.GameMode);

        _storage.Set("Drives", $"{snap.PhysicalDiskCount} ({snap.PhysicalDiskTotalGb:0.0} GB)");
        _storage.Set("Volume C:", L.F("{0:0.0} / {1:0.0} GB, {2:0.0} GB free", snap.VolCUsedGb, snap.VolCTotalGb, snap.VolCFreeGb), Ui.Load(snap.VolCPercent));
        _storage.Set("Other volumes", snap.OtherVolumesSummary);
        _storage.Set("Throughput", snap.DiskIo);
        _storage.Set("IOPS / queue", snap.DiskIopsQueue);

        _network.Set("Adapter", snap.NetAdapter);
        _network.Set("IPv4 / gateway", snap.NetIpGw);
        _network.Set("DNS", string.IsNullOrEmpty(snap.NetSecondaryDns) ? snap.NetPrimaryDns : $"{snap.NetPrimaryDns}, {snap.NetSecondaryDns}");
        _network.Set("MAC", snap.NetMac);
        _network.Set("Link", $"{snap.NetSpeed}, MTU {snap.NetMtu}, {L.T(snap.NetDhcp)}");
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
                disks.Count == 0 ? "Unavailable" : string.Join(", ", disks.Select(d => $"{d.BusType} {d.MediaType}: {L.T(d.HealthStatus)}")),
                disks.Count > 0 && disks.All(d => d.HealthStatus == "Healthy") ? Ui.Good : Ui.Warn);

            if (battery.HasBattery)
            {
                _power.Set("Battery", $"{battery.ChargePercent}%, {L.T(battery.AcState)}");
                _power.Set("Health", battery.DesignCapacityMwh > 0 ? L.F("{0:0.0}% (wear {1:0.0}%)", battery.HealthPercent, battery.WearPercent) : "Not exposed");
            }
            else _power.Set("Battery", "No battery");

            _power.Set("Thermals", battery.ThermalZones.Count == 0
                ? "Not exposed by firmware"
                : L.F("{0:0.0} \u00B0C ({1} zones)", battery.ThermalZones.Max(z => z.Celsius), battery.ThermalZones.Count));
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
                .AppendLine(Common.Fields(
                    ("Process", $"{entry.Name} (PID {entry.Pid})"),
                    ("Usage", entry.MetricText),
                    ("Path", string.IsNullOrEmpty(path) ? L.T("Protected or inaccessible") : path),
                    ("Modules", $"{summary} {error}")))
                .AppendLine();
            foreach (var module in modules.Take(40)) lines.AppendLine($"{module.Name}  {module.SizeKb} KB  {module.Version}");
            return lines.ToString();
        });
        await Host.DetailAsync($"{entry.Name} (PID {entry.Pid})", body);
    }
}
