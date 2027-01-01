using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.System;
using WntdcNative;

namespace Wndp;

public sealed partial class MainWindow : Window
{
    private readonly DiagnosticsEngine _engine = new();
    private readonly Telemetry _telemetry;
    private readonly Dictionary<string, (string Title, Func<IView> Create)> _sections;
    private readonly Dictionary<string, IView> _views = new();
    private readonly Dictionary<string, NavigationViewItem> _items = new();
    private IView? _current;
    private bool _minimized;

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(IntPtr window);

    public MainWindow()
    {
        InitializeComponent();

        ExtendsContentIntoTitleBar = true;
        SetTitleBar(TitleBar);
        AppWindow.SetIcon(Path.Combine(AppContext.BaseDirectory, "Assets", "wndp.ico"));
        AppWindow.TitleBar.ButtonBackgroundColor = Microsoft.UI.Colors.Transparent;
        AppWindow.TitleBar.ButtonForegroundColor = Microsoft.UI.Colors.White;
        ResizeToScreen();

        _telemetry = new Telemetry(_engine);
        SubtitleText.Text = L.T("Diagnostic Panel");
        StatusText.Text = L.T("Ready");
        LanguageButton.Content = L.Turkish ? "English" : "Türkçe";

        Host.WindowId = AppWindow.Id;
        Host.StatusSink = text => DispatcherQueue.TryEnqueue(() => StatusText.Text = $"{DateTime.Now:HH:mm:ss}   {text}");
        Host.Navigate = Select;
        Layout.Loaded += (_, _) => Host.XamlRoot = Layout.XamlRoot;

        _sections = new()
        {
            ["Dashboard"] = ("System overview", () => new DashboardView(_engine, _telemetry)),
            ["Processes"] = ("Processes", () => ProcessViews.Processes(_engine)),
            ["Applications"] = ("Installed applications", ProcessViews.Applications),
            ["Log"] = ("Activity log", LogViews.Activity),
            ["Performance"] = ("Performance", () => new SectionView(
                ("Memory", () => new MemoryView()),
                ("Processors", PerformanceViews.Cores),
                ("Samplers", PerformanceViews.Samplers),
                ("Benchmark", () => new BenchmarkView()))),
            ["Network"] = ("Network and DNS", () => new SectionView(
                ("DNS", NetworkViews.Dns),
                ("TCP sockets", NetworkViews.Sockets),
                ("ARP", NetworkViews.Arp),
                ("Hosts file", NetworkViews.HostsFile),
                ("Wi-Fi", NetworkViews.Wifi),
                ("Shares", NetworkViews.Shares),
                ("Sessions", NetworkViews.Sessions))),
            ["Security"] = ("Security and identity", () => new SectionView(
                ("Overview", SecurityViews.Posture),
                ("File check", SecurityViews.FileCheck),
                ("Firewall", SecurityViews.Firewall),
                ("Users", SecurityViews.Users),
                ("Privileges", SecurityViews.Privileges),
                ("Code integrity", SecurityViews.CodeIntegrity))),
            ["Storage"] = ("Storage and hardware", () => new SectionView(
                ("Volumes", StorageViews.Volumes),
                ("Disk health", StorageViews.Disks),
                ("Hardware", StorageViews.Hardware),
                ("PCIe slots", StorageViews.Slots),
                ("USB", StorageViews.Usb),
                ("Temp cleanup", StorageViews.TempCleanup))),
            ["Services"] = ("Services and automation", () => new SectionView(
                ("Services", ServiceViews.Services),
                ("Startup", ServiceViews.Startup),
                ("Scheduled tasks", ServiceViews.Tasks),
                ("Drivers", ServiceViews.Drivers))),
            ["Events"] = ("Event logs and crashes", () => new SectionView(
                ("System log", EventViews.SystemLog),
                ("Reliability", EventViews.Reliability),
                ("Crash dumps", EventViews.CrashDumps),
                ("Bugchecks", EventViews.Bugchecks),
                ("OS internals", EventViews.Internals),
                ("Updates", EventViews.Updates),
                ("Boot", EventViews.Boot))),
            ["Tools"] = ("Power and tools", () => new SectionView(
                ("Power", ToolViews.Power),
                ("Performance trace", () => ToolViews.Trace(_engine)),
                ("Windows file check", ToolViews.Integrity),
                ("Toolchain", ToolViews.Toolchain)))
        };

        foreach (var (key, label, glyph) in new[]
        {
            ("Dashboard", "Overview", "\uE80F"), ("Processes", "Processes", "\uE9D9"), ("Applications", "Applications", "\uE71D"),
            ("Performance", "Performance", "\uE9F5"), ("Network", "Network", "\uE968"), ("Security", "Security", "\uEA18"),
            ("Storage", "Storage", "\uEDA2"), ("Services", "Services", "\uE90F"), ("Events", "Events", "\uE7BA"), ("Tools", "Power and tools", "\uE945"), ("Log", "Activity log", "\uE81C")
        })
        {
            var item = new NavigationViewItem { Content = L.T(label), Tag = key, Icon = new FontIcon { Glyph = glyph } };
            _items[key] = item;
            Navigation.MenuItems.Add(item);
        }
        Navigation.SelectionChanged += (_, e) =>
        {
            if (e.SelectedItem is NavigationViewItem { Tag: string key }) Show(key);
        };

        BuildActions();
        var elevated = DiagnosticsEngine.IsElevated();
        RoleText.Text = L.T(elevated ? "Administrator" : "Standard user: some actions are blocked");
        RoleText.Foreground = elevated ? Ui.Good : Ui.Warn;

        AddShortcut(VirtualKey.F5, VirtualKeyModifiers.None, () => _current?.Reload());
        AddShortcut(VirtualKey.F, VirtualKeyModifiers.Control, FocusSearch);

        AppWindow.Changed += (_, _) =>
        {
            var minimized = AppWindow.Presenter is OverlappedPresenter { State: OverlappedPresenterState.Minimized };
            if (minimized == _minimized) return;
            _minimized = minimized;
            _telemetry.Paused = minimized;
            if (minimized) _current?.Deactivate();
            else _current?.Activate();
        };
        Closed += (_, _) =>
        {
            Host.Closing = true;
            _current?.Deactivate();
            _telemetry.Stop();
            if (_engine.WprTraceOwnedByConsole) Task.Run(_engine.StopWprTraceAsync).Wait(TimeSpan.FromSeconds(6));
        };

        _telemetry.Start();
        Select("Dashboard");
    }

    private void SwitchLanguage(object sender, RoutedEventArgs e)
    {
        if (_engine.WprTraceOwnedByConsole)
        {
            Host.Status("Stop the performance recording before changing the language.");
            return;
        }
        try
        {
            LanguageSetting.Save(L.Turkish ? "en" : "tr");
            Process.Start(new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = false });
            Close();
        }
        catch (Exception ex) { Log.Error(ex); }
    }

    private void ResizeToScreen()
    {
        var scale = GetDpiForWindow(WinRT.Interop.WindowNative.GetWindowHandle(this)) / 96.0;
        var area = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Nearest).WorkArea;
        var width = Math.Min((int)(1360 * scale), area.Width);
        var height = Math.Min((int)(880 * scale), area.Height);
        AppWindow.MoveAndResize(new Windows.Graphics.RectInt32(area.X + (area.Width - width) / 2, area.Y + (area.Height - height) / 2, width, height));
        if (AppWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.PreferredMinimumWidth = (int)(760 * scale);
            presenter.PreferredMinimumHeight = (int)(520 * scale);
        }
    }

    private void Select(string key) => Navigation.SelectedItem = _items[key];

    private void Show(string key)
    {
        try
        {
            if (!_views.TryGetValue(key, out var view)) _views[key] = view = _sections[key].Create();
            _current?.Deactivate();
            _current = view;
            PageTitle.Text = L.T(_sections[key].Title);
            PageHost.Children.Clear();
            PageHost.Children.Add(view.Root);
            view.Activate();
        }
        catch (Exception ex) { Log.Error(ex); }
    }

    private void BuildActions()
    {
        var readOnly = new ToggleSwitch
        {
            IsOn = SecurityPolicy.ReadOnlyMode,
            OnContent = L.T("Read-only"),
            OffContent = L.T("Changes allowed"),
            MinWidth = 0,
            VerticalAlignment = VerticalAlignment.Center
        };
        ToolTipService.SetToolTip(readOnly, L.T("While on, WNDP only reads. Actions that change this computer are blocked."));
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(readOnly, L.T("Read-only"));
        readOnly.Toggled += (_, _) =>
        {
            SecurityPolicy.ReadOnlyMode = readOnly.IsOn;
            Host.Status(readOnly.IsOn ? "Read-only mode on." : "Changes allowed. Each action still asks first.");
        };
        PageActions.Children.Add(readOnly);

        if (!DiagnosticsEngine.IsElevated())
        {
            PageActions.Children.Add(Ui.Button("Run as administrator", () =>
            {
                try
                {
                    Process.Start(new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = true, Verb = "runas" });
                    Close();
                }
                catch (System.ComponentModel.Win32Exception)
                {
                    Host.Status("Administrator request was cancelled.");
                }
                return Task.CompletedTask;
            }, "\uE7EF"));
        }
        PageActions.Children.Add(Ui.Button("Export report", ExportReportAsync, "\uEDE1"));
        PageActions.Children.Add(Ui.Button("Refresh", () =>
        {
            DiagnosticsEngine.InvalidateDynamicCaches();
            _telemetry.Refresh();
            _current?.Reload();
            return Task.CompletedTask;
        }, "\uE72C", ButtonKind.Primary));
    }

    private async Task ExportReportAsync()
    {
        var path = await Host.PickSaveAsync($"WNDP_Report_{Environment.MachineName}_{DateTime.Now:yyyyMMdd_HHmm}",
            (L.T("JSON report"), ".json"), (L.T("Text report"), ".txt"));
        if (path is null) return;
        Host.Status("Building report...");
        await Task.Run(() =>
        {
            var apps = AppDiscovery.DiscoverApps().Count;
            List<TopProcEntry> cpu, ram;
            lock (_engine) (cpu, ram) = _engine.SampleTopConsumers();
            var asText = Path.GetExtension(path).Equals(".txt", StringComparison.OrdinalIgnoreCase);
            File.WriteAllText(path, DiagnosticsEngine.BuildFullAuditReport(asText, apps, cpu, ram));
        });
        Host.Status(L.F("Report saved: {0}", path));
        await Host.InfoAsync("Report saved", path);
    }

    private void AddShortcut(VirtualKey key, VirtualKeyModifiers modifiers, Action action)
    {
        var accelerator = new KeyboardAccelerator { Key = key, Modifiers = modifiers };
        accelerator.Invoked += (_, e) =>
        {
            e.Handled = true;
            action();
        };
        Layout.KeyboardAccelerators.Add(accelerator);
        Layout.KeyboardAcceleratorPlacementMode = KeyboardAcceleratorPlacementMode.Hidden;
    }

    private void FocusSearch()
    {
        static TextBox? Find(DependencyObject node)
        {
            if (node is TextBox { IsReadOnly: false, Visibility: Visibility.Visible } box) return box;
            for (var i = 0; i < Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChildrenCount(node); i++)
                if (Find(Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChild(node, i)) is { } found) return found;
            return null;
        }
        Find(PageHost)?.Focus(FocusState.Keyboard);
    }
}
