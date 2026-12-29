using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Management;
using System.Reflection;
using System.Security.Principal;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using Ellipse = System.Windows.Shapes.Ellipse;

internal static class WNDPApp
{
    [STAThread]
    private static void Main()
    {
        var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
        app.Run(new WNDPWindow().View);
    }
}

internal sealed class WNDPWindow
{
    private const int MaximumOutputCharacters = 750000;
    private readonly ObservableCollection<DiagnosticTool> _tools;
    private readonly Dictionary<string, Button> _navigation = new Dictionary<string, Button>();
    private readonly Dictionary<string, Button> _quickButtons = new Dictionary<string, Button>();
    private readonly Window _window;
    private readonly ListBox _toolList;
    private readonly ICollectionView _toolView;
    private readonly TextBox _searchBox;
    private readonly TextBox _outputBox;
    private readonly TextBox _commandBox;
    private readonly TextBlock _pageTitle;
    private readonly TextBlock _toolDescription;
    private readonly TextBlock _toolCount;
    private readonly TextBlock _sessionHint;
    private readonly TextBlock _topStatus;
    private readonly TextBlock _engineState;
    private readonly TextBlock _osValue;
    private readonly TextBlock _buildValue;
    private readonly TextBlock _cpuValue;
    private readonly TextBlock _cpuSub;
    private readonly TextBlock _memoryValue;
    private readonly TextBlock _diskValue;
    private readonly TextBlock _uptimeValue;
    private readonly TextBlock _adminValue;
    private readonly ProgressBar _memoryBar;
    private readonly ProgressBar _diskBar;
    private readonly Ellipse _statusDot;
    private readonly ComboBox _languagePicker;
    private readonly Button _runButton;
    private readonly Button _runSelectedButton;
    private readonly Button _refreshButton;
    private readonly StackPanel _navigationPanel;
    private readonly StackPanel _quickList;
    private DiagnosticTool _selectedTool;
    private Process _backend;
    private string _language = "tr";
    private string _category = "Overview";
    private string _search = String.Empty;
    private string _uiState = "ready";
    private int _overviewRequest;
    private bool _closing;
    private bool _awaitingInput;

    private static readonly Dictionary<string, string> English = new Dictionary<string, string>
    {
        { "product", "WINDOWS NT DIAGNOSTIC PANEL" },
        { "menu", "WORKSPACE" },
        { "engine", "ENGINE" },
        { "engineFooter", "WNDP · Local diagnostics" },
        { "powerShellReady", "PowerShell 7 available" },
        { "control", "CONTROL CENTER" },
        { "subtitle", "A calmer view of your system. Diagnostics run through PowerShell." },
        { "ready", "SYSTEM READY" },
        { "missingEngine", "POWERSHELL 7 REQUIRED" },
        { "running", "RUNNING" },
        { "complete", "OPERATION COMPLETE" },
        { "error", "OPERATION ERROR" },
        { "overview", "Overview" },
        { "refresh", "↻   Refresh overview" },
        { "os", "OPERATING SYSTEM" },
        { "cpu", "PROCESSOR" },
        { "memory", "MEMORY" },
        { "disk", "SYSTEM DRIVE" },
        { "diagnostics", "DIAGNOSTICS" },
        { "live", "LIVE SESSION" },
        { "quick", "QUICK ACCESS" },
        { "search", "Search diagnostics" },
        { "input", "Reply to a PowerShell prompt or enter an app ID" },
        { "send", "Send" },
        { "runSelected", "Run selected" },
        { "tools", "TOOLS" },
        { "welcome", "Choose a tool. It runs through the original PowerShell engine." },
        { "welcomeHint", "Select a diagnostic to get started." },
        { "inputId", "Enter the discovered application ID below, then select Send." },
        { "starting", "PowerShell is starting in the background." },
        { "wait", "Wait for the active operation to finish." },
        { "backendMissing", "Diagnostic engine not found:" },
        { "installPwsh", "PowerShell 7 (pwsh.exe) is required to run diagnostics." },
        { "exited", "PowerShell operation completed." },
        { "failed", "PowerShell returned exit code" },
        { "prompt", "Input required:" },
        { "overviewFailed", "Could not read the system overview." },
        { "systemBuild", "Windows build" },
        { "cores", "cores" },
        { "logicalProcessors", "logical processors" },
        { "used", "used" },
        { "uptime", "Uptime" },
        { "days", "d" },
        { "administrator", "Administrator" },
        { "standardUser", "Standard user · elevate for protected actions" },
        { "noMatches", "No matching tools found." },
        { "sendFailed", "Could not send input:" },
        { "overviewLoading", "Loading system overview…" },
        { "menuCategory", "Category" },
        { "listTools", "TOOLS" }
    };
    private static readonly Dictionary<string, string> Turkish = new Dictionary<string, string>
    {
        { "product", "WINDOWS NT DIAGNOSTIC PANEL" },
        { "menu", "ÇALIŞMA ALANI" },
        { "engine", "MOTOR" },
        { "engineFooter", "WNDP · Yerel tanılama" },
        { "powerShellReady", "PowerShell 7 kullanılabilir" },
        { "control", "KONTROL MERKEZİ" },
        { "subtitle", "Sisteminize daha sade bir bakış. Tanılama PowerShell ile çalışır." },
        { "ready", "SİSTEM HAZIR" },
        { "missingEngine", "POWERSHELL 7 GEREKLİ" },
        { "running", "ÇALIŞIYOR" },
        { "complete", "İŞLEM TAMAMLANDI" },
        { "error", "İŞLEM HATASI" },
        { "overview", "Genel Bakış" },
        { "refresh", "↻   Özeti yenile" },
        { "os", "İŞLETİM SİSTEMİ" },
        { "cpu", "İŞLEMCİ" },
        { "memory", "BELLEK" },
        { "disk", "SİSTEM DİSKİ" },
        { "diagnostics", "TANI ARAÇLARI" },
        { "live", "CANLI OTURUM" },
        { "quick", "HIZLI ERİŞİM" },
        { "search", "Tanılama araçlarında ara" },
        { "input", "PowerShell istemini yanıtlayın veya uygulama kimliği girin" },
        { "send", "Gönder" },
        { "runSelected", "Seçileni çalıştır" },
        { "tools", "ARAÇLAR" },
        { "welcome", "Bir araç seçin. Özgün PowerShell motoru arka planda çalışır." },
        { "welcomeHint", "Başlamak için bir tanılama aracı seçin." },
        { "inputId", "Bulunan uygulama kimliğini yazıp Gönder'i seçin." },
        { "starting", "PowerShell arka planda başlatılıyor." },
        { "wait", "Etkin işlemin tamamlanmasını bekleyin." },
        { "backendMissing", "Tanılama motoru bulunamadı:" },
        { "installPwsh", "Tanılama işlemleri için PowerShell 7 (pwsh.exe) gereklidir." },
        { "exited", "PowerShell işlemi tamamlandı." },
        { "failed", "PowerShell çıkış kodu" },
        { "prompt", "Girdi gerekiyor:" },
        { "overviewFailed", "Sistem özeti okunamadı." },
        { "systemBuild", "Windows derlemesi" },
        { "cores", "çekirdek" },
        { "logicalProcessors", "mantıksal işlemci" },
        { "used", "kullanım" },
        { "uptime", "Çalışma süresi" },
        { "days", "g" },
        { "administrator", "Yönetici" },
        { "standardUser", "Standart kullanıcı · korumalı işlemler için yükseltin" },
        { "noMatches", "Eşleşen araç bulunamadı." },
        { "sendFailed", "Girdi gönderilemedi:" },
        { "overviewLoading", "Sistem özeti yükleniyor…" },
        { "menuCategory", "Kategori" },
        { "listTools", "ARAÇLAR" }
    };

    private static readonly string[][] ActionData =
    {
        new[] { "Performance", "Z", "Gaming readiness", "Oyun hazırlığı", "Review gaming readiness and system headroom.", "Oyun performansını ve sistem kaynaklarını değerlendirin." },
        new[] { "Performance", "M", "Memory pressure", "Bellek kullanımı", "Inspect memory pressure and optimization options.", "Bellek baskısını ve iyileştirme seçeneklerini inceleyin." },
        new[] { "Performance", "B", "System benchmark", "Sistem kıyaslaması", "Run the built-in short workload benchmark.", "Kısa sistem performans testini çalıştırın." },
        new[] { "Performance", "PC", "Performance counters", "Performans sayaçları", "Sample Windows performance counters.", "Windows performans sayaçlarını örnekleyin." },
        new[] { "Performance", "CP", "CPU topology", "CPU topolojisi", "Inspect processor topology and frequency.", "İşlemci çekirdeklerini ve frekanslarını inceleyin." },
        new[] { "Performance", "IR", "DPC / ISR sampler", "DPC / ISR örnekleyici", "Sample interrupts and deferred procedure calls.", "Kesme ve ertelenmiş işlem çağrılarını örnekleyin." },
        new[] { "Performance", "G", "GPU & power mode", "GPU ve güç modu", "Inspect GPU telemetry and power modes.", "GPU telemetrisini ve kullanılabilir güç modlarını inceleyin." },
        new[] { "Performance", "ER", "Energy diagnostics", "Enerji tanılaması", "Inspect power requests and energy reports.", "Güç isteklerini ve enerji raporlarını inceleyin." },
        new[] { "Hardware", "A", "Battery & thermals", "Pil ve sıcaklıklar", "Review battery and thermal information.", "Pil ve sıcaklık bilgilerini gözden geçirin." },
        new[] { "Hardware", "H", "Disk SMART health", "Disk SMART sağlığı", "Inspect disk reliability and SMART indicators.", "Disk güvenilirliğini ve SMART göstergelerini inceleyin." },
        new[] { "Hardware", "D", "Volume inventory", "Birim envanteri", "Review local volumes and free disk space.", "Yerel disk birimlerini ve boş alanı inceleyin." },
        new[] { "Hardware", "HW", "Hardware inventory", "Donanım envanteri", "Inspect hardware devices and inventory.", "Donanım aygıtlarını ve envanteri inceleyin." },
        new[] { "Hardware", "PE", "PCIe & USB buses", "PCIe ve USB veri yolları", "Inspect connected PCIe and USB devices.", "Bağlı PCIe ve USB aygıtlarını inceleyin." },
        new[] { "Hardware", "X", "Kernel driver audit", "Çekirdek sürücü denetimi", "Review kernel drivers and device state.", "Çekirdek sürücülerini ve aygıt durumunu inceleyin." },
        new[] { "Hardware", "DR", "Driver integrity", "Sürücü bütünlüğü", "Audit driver signatures and integrity.", "Sürücü imzalarını ve bütünlüğünü denetleyin." },
        new[] { "Hardware", "WF", "Wi-Fi diagnostics", "Wi-Fi tanılaması", "Inspect WLAN adapter and driver diagnostics.", "Kablosuz bağdaştırıcı ve sürücü tanılamasını inceleyin." },
        new[] { "Network", "I", "DNS & ping matrix", "DNS ve ping matrisi", "Inspect network latency and DNS resolution.", "Ağ gecikmesini ve DNS çözümlemesini inceleyin." },
        new[] { "Network", "N", "Active TCP sockets", "Etkin TCP bağlantıları", "Inspect connections and listening sockets.", "Etkin bağlantıları ve dinleme yuvalarını inceleyin." },
        new[] { "Network", "HO", "ARP & hosts audit", "ARP ve hosts denetimi", "Review ARP cache and hosts file.", "ARP önbelleğini ve hosts dosyasını gözden geçirin." },
        new[] { "Network", "V", "Security & ports", "Güvenlik ve bağlantı noktaları", "Audit listening ports and network security.", "Dinleme bağlantı noktalarını ve ağ güvenliğini denetleyin." },
        new[] { "Network", "F", "Flush DNS cache", "DNS önbelleğini temizle", "Clear the Windows DNS resolver cache.", "Windows DNS çözümleyici önbelleğini temizleyin." },
        new[] { "Security", "US", "User & token privileges", "Kullanıcı ve belirteç yetkileri", "Inspect logon sessions and token privileges.", "Oturumları ve belirteç yetkilerini inceleyin." },
        new[] { "Security", "FW", "Firewall rules", "Güvenlik duvarı kuralları", "Review firewall profiles and rules.", "Güvenlik duvarı profillerini ve kurallarını inceleyin." },
        new[] { "Security", "FI", "SHA256 & signer", "SHA256 ve imzalayan", "Inspect file hashes and Authenticode signatures.", "Dosya karmalarını ve Authenticode imzalarını inceleyin." },
        new[] { "Security", "SI", "System integrity", "Sistem bütünlüğü", "Verify Windows component store and system files.", "Windows bileşen deposunu ve sistem dosyalarını doğrulayın." },
        new[] { "Security", "CI", "Code integrity", "Kod bütünlüğü", "Review code-integrity and driver-block events.", "Kod bütünlüğü ve sürücü engelleme olaylarını inceleyin." },
        new[] { "Security", "BC", "UEFI & BCD store", "UEFI ve BCD deposu", "Inspect boot configuration and Secure Boot.", "Önyükleme yapılandırmasını ve Güvenli Önyüklemeyi inceleyin." },
        new[] { "Security", "NT", "NT kernel audit", "NT çekirdek denetimi", "Inspect Windows kernel and internal state.", "Windows çekirdeğini ve iç durumunu inceleyin." },
        new[] { "Maintenance", "L", "24-hour event audit", "Son 24 saat olay denetimi", "Review recent critical and warning events.", "Yakın tarihli kritik ve uyarı olaylarını gözden geçirin." },
        new[] { "Maintenance", "W", "Service auditor", "Hizmet denetimi", "Inspect Windows service state.", "Windows hizmetlerinin durumunu inceleyin." },
        new[] { "Maintenance", "J", "Scheduled tasks", "Zamanlanmış görevler", "Review scheduled tasks and triggers.", "Zamanlanmış görevleri ve tetikleyicileri gözden geçirin." },
        new[] { "Maintenance", "WU", "QFE hotfix audit", "QFE güncelleme denetimi", "Inspect installed updates and hotfixes.", "Yüklü güncelleştirmeleri ve düzeltmeleri inceleyin." },
        new[] { "Maintenance", "U", "Startup auditor", "Başlangıç denetimi", "Review startup entries.", "Windows başlangıç girdilerini gözden geçirin." },
        new[] { "Maintenance", "C", "Purge temporary cache", "Geçici dosyaları temizle", "Review and remove eligible temporary files.", "Uygun geçici dosyaları gözden geçirip temizleyin." },
        new[] { "Maintenance", "K", "Terminate process", "İşlemi sonlandır", "Find a process and request termination.", "Bir işlem bulun ve sonlandırma isteği gönderin." },
        new[] { "Maintenance", "E", "Export audit log", "Denetim kaydını dışa aktar", "Export diagnostic information to a report.", "Tanılama bilgilerini rapor olarak dışa aktarın." },
        new[] { "Diagnostics", "O", "Process DLL audit", "İşlem DLL denetimi", "Inspect modules loaded by a process.", "Bir işlemin yüklediği modülleri inceleyin." },
        new[] { "Diagnostics", "SH", "SMB share audit", "SMB paylaşım denetimi", "Review SMB shares and configuration.", "SMB paylaşımlarını ve yapılandırmasını gözden geçirin." },
        new[] { "Diagnostics", "CD", "Crash dump audit", "Çökme dökümü denetimi", "Inspect crash dump and bugcheck history.", "Çökme dökümlerini ve hata durumu geçmişini inceleyin." },
        new[] { "Diagnostics", "SR", "Reliability audit", "Güvenilirlik denetimi", "Review Windows reliability history.", "Windows güvenilirlik geçmişini gözden geçirin." },
        new[] { "Diagnostics", "DI", "Diagnostic toolchain", "Tanılama araç envanteri", "Inventory Windows diagnostic tools.", "Kullanılabilir Windows tanılama araçlarını listeleyin." },
        new[] { "Diagnostics", "ET", "ETW trace control", "ETW izleme denetimi", "Start, stop, or inspect ETW tracing.", "ETW izlemeyi başlatın, durdurun veya inceleyin." },
        new[] { "Overview", "R", "Rescan apps", "Uygulamaları yeniden tara", "Refresh discovered third-party applications.", "Bulunan üçüncü taraf uygulamalarını yenileyin." },
        new[] { "Overview", "S", "Deep app search", "Derin uygulama araması", "Search the discovered app inventory.", "Bulunan uygulama envanterinde arama yapın." },
        new[] { "Overview", "T", "Task Manager", "Görev Yöneticisi", "Open Windows Task Manager.", "Windows Görev Yöneticisini açın." },
        new[] { "Overview", "ID#", "Launch discovered app", "Bulunan uygulamayı başlat", "Enter the discovered application ID below.", "Aşağıya bulunan uygulamanın kimliğini girin." }
    };

    public WNDPWindow()
    {
        using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("WNDP.Main.xaml"))
        {
            if (stream == null) throw new InvalidOperationException("WNDP window layout is missing.");
            _window = (Window)System.Windows.Markup.XamlReader.Load(stream);
        }
        _toolList = Find<ListBox>("ToolList");
        _searchBox = Find<TextBox>("SearchBox");
        _outputBox = Find<TextBox>("OutputBox");
        _commandBox = Find<TextBox>("CommandBox");
        _pageTitle = Find<TextBlock>("PageTitle");
        _toolDescription = Find<TextBlock>("ToolDescription");
        _toolCount = Find<TextBlock>("ToolCount");
        _sessionHint = Find<TextBlock>("SessionHint");
        _topStatus = Find<TextBlock>("TopStatus");
        _engineState = Find<TextBlock>("EngineState");
        _osValue = Find<TextBlock>("OsValue");
        _buildValue = Find<TextBlock>("BuildValue");
        _cpuValue = Find<TextBlock>("CpuValue");
        _cpuSub = Find<TextBlock>("CpuSub");
        _memoryValue = Find<TextBlock>("MemoryValue");
        _diskValue = Find<TextBlock>("DiskValue");
        _uptimeValue = Find<TextBlock>("UptimeValue");
        _adminValue = Find<TextBlock>("AdminValue");
        _memoryBar = Find<ProgressBar>("MemoryBar");
        _diskBar = Find<ProgressBar>("DiskBar");
        _statusDot = Find<Ellipse>("StatusDot");
        _languagePicker = Find<ComboBox>("LanguagePicker");
        _runButton = Find<Button>("RunButton");
        _runSelectedButton = Find<Button>("RunSelectedButton");
        _refreshButton = Find<Button>("RefreshButton");
        _navigationPanel = Find<StackPanel>("NavigationPanel");
        _quickList = Find<StackPanel>("QuickList");

        SetBrandAssets();
        _tools = new ObservableCollection<DiagnosticTool>(ActionData.Select(
            x => new DiagnosticTool(x[0], x[1], x[2], x[3], x[4], x[5])));
        _toolView = CollectionViewSource.GetDefaultView(_tools);
        _toolView.Filter = FilterTool;
        _toolList.ItemsSource = _toolView;
        _toolList.SelectionChanged += OnToolSelected;
        _searchBox.TextChanged += delegate
        {
            _search = _searchBox.Text.Trim();
            _toolView.Refresh();
            UpdateToolCount();
        };
        _languagePicker.SelectionChanged += delegate
        {
            if (_languagePicker.SelectedIndex >= 0)
            {
                _language = _languagePicker.SelectedIndex == 0 ? "tr" : "en";
                ApplyLanguage();
            }
        };
        _runButton.Click += delegate { SubmitCommand(); };
        _runSelectedButton.Click += delegate { RunSelected(); };
        _commandBox.KeyDown += delegate(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Return)
            {
                SubmitCommand();
                e.Handled = true;
            }
        };
        _refreshButton.Click += delegate { RefreshOverviewAsync(); };
        _window.Loaded += delegate
        {
            CreateNavigation();
            CreateQuickButtons();
            ApplyLanguage();
            SetUiState(FindPowerShell7() == null ? "missingEngine" : "ready");
            SetHint("welcomeHint");
            RefreshOverviewAsync();
        };
        _window.Closing += OnClosing;
    }

    public Window View { get { return _window; } }

    private T Find<T>(string name) where T : class
    {
        T value = _window.FindName(name) as T;
        if (value == null) throw new InvalidOperationException("Missing WNDP control: " + name);
        return value;
    }

    private void SetBrandAssets()
    {
        string root = AppDomain.CurrentDomain.BaseDirectory;
        string png = Path.Combine(root, "WNDP.png");
        string ico = Path.Combine(root, "WNDP.ico");
        if (!File.Exists(png)) throw new FileNotFoundException("WNDP logo PNG not found.", png);
        if (!File.Exists(ico)) throw new FileNotFoundException("WNDP icon not found.", ico);

        var logo = new BitmapImage();
        logo.BeginInit();
        logo.CacheOption = BitmapCacheOption.OnLoad;
        logo.UriSource = new Uri(png, UriKind.Absolute);
        logo.EndInit();
        Find<Image>("BrandLogo").Source = logo;
        _window.Icon = BitmapFrame.Create(new Uri(ico, UriKind.Absolute));
    }

    private void CreateNavigation()
    {
        var categories = new[]
        {
            new[] { "Overview", "◉" }, new[] { "Performance", "⌁" }, new[] { "Hardware", "▧" },
            new[] { "Network", "⌁" }, new[] { "Security", "◈" }, new[] { "Maintenance", "⌘" },
            new[] { "Diagnostics", "⌑" }
        };
        foreach (string[] category in categories)
        {
            string key = category[0];
            var button = new Button
            {
                Style = (Style)_window.FindResource("NavButtonStyle"),
                Tag = key,
                Content = CreateNavigationContent(category[1], GetCategoryName(key))
            };
            button.Click += delegate
            {
                _category = (string)button.Tag;
                _selectedTool = null;
                _toolList.SelectedItem = null;
                _runSelectedButton.IsEnabled = false;
                _pageTitle.Text = GetCategoryName(_category);
                _toolView.Refresh();
                UpdateToolCount();
                UpdateNavigationStyles();
                AnimateToolList();
            };
            AutomationProperties.SetName(button, GetCategoryName(key));
            AutomationProperties.SetAutomationId(button, "Nav_" + key);
            _navigation[key] = button;
            _navigationPanel.Children.Add(button);
        }
        UpdateNavigationStyles();
    }

    private static StackPanel CreateNavigationContent(string glyph, string text)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        row.Children.Add(new TextBlock
        {
            Text = glyph,
            Width = 25,
            FontSize = 15,
            Foreground = new SolidColorBrush(Color.FromRgb(168, 191, 255)),
            VerticalAlignment = VerticalAlignment.Center
        });
        row.Children.Add(new TextBlock
        {
            Text = text,
            FontSize = 11,
            VerticalAlignment = VerticalAlignment.Center
        });
        return row;
    }

    private void UpdateNavigationStyles()
    {
        foreach (KeyValuePair<string, Button> entry in _navigation)
        {
            bool selected = entry.Key == _category;
            entry.Value.Background = selected
                ? new SolidColorBrush(Color.FromRgb(32, 40, 56))
                : Brushes.Transparent;
            entry.Value.Foreground = selected ? Brushes.White : new SolidColorBrush(Color.FromRgb(167, 174, 188));
            StackPanel row = entry.Value.Content as StackPanel;
            if (row != null && row.Children.Count > 1)
                ((TextBlock)row.Children[1]).Text = GetCategoryName(entry.Key);
        }
    }

    private void CreateQuickButtons()
    {
        foreach (string key in new[] { "L", "W", "I", "H" })
        {
            DiagnosticTool tool = _tools.First(x => x.Key == key);
            var button = new Button
            {
                Style = (Style)_window.FindResource("QuietButtonStyle"),
                Tag = tool,
                Margin = new Thickness(0, 0, 7, 0),
                Padding = new Thickness(10, 5, 10, 5),
                FontSize = 9
            };
            button.Click += delegate
            {
                DiagnosticTool action = (DiagnosticTool)button.Tag;
                SelectTool(action, true);
            };
            _quickButtons[key] = button;
            _quickList.Children.Add(button);
        }
    }

    private bool FilterTool(object item)
    {
        var tool = item as DiagnosticTool;
        if (tool == null) return false;
        bool categoryMatches = _category == "Overview" || tool.Category == _category;
        if (!categoryMatches) return false;
        if (String.IsNullOrWhiteSpace(_search)) return true;
        return tool.Name.IndexOf(_search, StringComparison.CurrentCultureIgnoreCase) >= 0
            || tool.Description.IndexOf(_search, StringComparison.CurrentCultureIgnoreCase) >= 0
            || tool.NameEnglish.IndexOf(_search, StringComparison.CurrentCultureIgnoreCase) >= 0
            || tool.DescriptionEnglish.IndexOf(_search, StringComparison.CurrentCultureIgnoreCase) >= 0
            || tool.Key.IndexOf(_search, StringComparison.CurrentCultureIgnoreCase) >= 0
            || tool.NameTurkish.IndexOf(_search, StringComparison.CurrentCultureIgnoreCase) >= 0
            || tool.DescriptionTurkish.IndexOf(_search, StringComparison.CurrentCultureIgnoreCase) >= 0;
    }

    private void OnToolSelected(object sender, SelectionChangedEventArgs e)
    {
        var tool = _toolList.SelectedItem as DiagnosticTool;
        if (tool == null) return;
        SelectTool(tool, true);
    }

    private void SelectTool(DiagnosticTool tool, bool run)
    {
        _selectedTool = tool;
        _toolDescription.Text = tool.Description;
        _runSelectedButton.IsEnabled = true;
        if (tool.Key == "ID#")
        {
            SetHint("inputId");
            _commandBox.Focus();
            return;
        }
        if (run) StartBackend(tool.Key);
    }

    private void RunSelected()
    {
        if (_selectedTool == null) return;
        if (_selectedTool.Key == "ID#")
        {
            string appId = _commandBox.Text.Trim();
            if (appId.Length == 0) { SetHint("inputId"); _commandBox.Focus(); return; }
            StartBackend(appId);
        }
        else
        {
            StartBackend(_selectedTool.Key);
        }
    }

    private void SubmitCommand()
    {
        string value = _commandBox.Text.Trim();
        if (_backend != null && !HasExited(_backend))
        {
            if (!_awaitingInput)
            {
                SetHint("wait");
                return;
            }
            try
            {
                _backend.StandardInput.WriteLine(value);
                _backend.StandardInput.Flush();
                if (value.Length > 0) AppendOutput("> " + value);
                _commandBox.Clear();
                _awaitingInput = false;
            }
            catch (Exception ex)
            {
                AppendOutput("[error] " + GetText("sendFailed") + " " + ex.Message);
                SetUiState("error");
            }
            return;
        }
        if (value.Length == 0)
        {
            if (_selectedTool != null) RunSelected();
            return;
        }
        StartBackend(value);
        _commandBox.Clear();
    }

    private void StartBackend(string command)
    {
        if (_backend != null && !HasExited(_backend))
        {
            SetHint("wait");
            AppendOutput("[WNDP] " + GetText("wait"));
            return;
        }

        string engine = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "WNDP_Backend.ps1");
        if (!File.Exists(engine))
        {
            AppendOutput("[error] " + GetText("backendMissing") + " " + engine);
            SetUiState("error");
            return;
        }
        string powershell = FindPowerShell7();
        if (powershell == null)
        {
            AppendOutput("[error] " + GetText("installPwsh"));
            SetUiState("missingEngine");
            return;
        }

        var startInfo = new ProcessStartInfo
        {
            FileName = powershell,
            Arguments = "-NoLogo -NoProfile -ExecutionPolicy Bypass -File "
                + QuoteArgument(engine) + " -BackendCommand " + QuoteArgument(command),
            WorkingDirectory = AppDomain.CurrentDomain.BaseDirectory,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        var process = new Process { StartInfo = startInfo, EnableRaisingEvents = true };
        process.OutputDataReceived += delegate(object sender, DataReceivedEventArgs e)
        {
            if (e.Data != null) Dispatch(delegate { AppendOutput(CleanAnsi(e.Data)); });
        };
        process.ErrorDataReceived += delegate(object sender, DataReceivedEventArgs e)
        {
            if (e.Data == null) return;
            string line = e.Data;
            if (line.StartsWith("__PROMPT__:", StringComparison.Ordinal))
            {
                string prompt = line.Substring(11);
                Dispatch(delegate
                {
                    _awaitingInput = true;
                    SetHint("prompt", prompt);
                    AppendOutput("[INPUT] " + prompt);
                    _commandBox.Focus();
                });
            }
            else
            {
                Dispatch(delegate { AppendOutput("[error] " + CleanAnsi(line)); });
            }
        };
        process.Exited += delegate
        {
            int code = -1;
            try { process.WaitForExit(); code = process.ExitCode; }
            catch (InvalidOperationException) { }
            Dispatch(delegate
            {
                if (Object.ReferenceEquals(_backend, process)) _backend = null;
                process.Dispose();
                SetUiState(code == 0 ? "complete" : "error");
                if (code == 0) SetHint("exited");
                else SetHint("failed", code.ToString(CultureInfo.InvariantCulture) + ".");
            });
        };

        try
        {
            _outputBox.Clear();
            AppendOutput("> " + command);
            SetUiState("running");
            SetHint("starting");
            _awaitingInput = false;
            _backend = process;
            if (!process.Start()) throw new InvalidOperationException("The PowerShell process did not start.");
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();
        }
        catch (Exception ex)
        {
            _backend = null;
            process.Dispose();
            AppendOutput("[error] " + ex.Message);
            SetUiState("error");
        }
    }

    private static bool HasExited(Process process)
    {
        try { return process.HasExited; }
        catch (InvalidOperationException) { return true; }
    }

    private static string QuoteArgument(string value)
    {
        return "\"" + value.Replace("\"", "\\\"") + "\"";
    }

    private static string FindPowerShell7()
    {
        string programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        string standard = Path.Combine(programFiles, "PowerShell", "7", "pwsh.exe");
        if (File.Exists(standard)) return standard;
        string path = Environment.GetEnvironmentVariable("PATH") ?? String.Empty;
        foreach (string directory in path.Split(Path.PathSeparator))
        {
            if (String.IsNullOrWhiteSpace(directory)) continue;
            string candidate = Path.Combine(directory.Trim('"'), "pwsh.exe");
            if (File.Exists(candidate)) return candidate;
        }
        return null;
    }

    private void Dispatch(Action action)
    {
        if (_closing || _window.Dispatcher.HasShutdownStarted) return;
        if (!_window.Dispatcher.CheckAccess())
        {
            try { _window.Dispatcher.BeginInvoke(action); }
            catch (InvalidOperationException) { }
            return;
        }
        action();
    }

    private void AppendOutput(string line)
    {
        if (String.IsNullOrWhiteSpace(line)) return;
        _outputBox.AppendText(line + Environment.NewLine);
        if (_outputBox.Text.Length > MaximumOutputCharacters)
            _outputBox.Text = _outputBox.Text.Substring(_outputBox.Text.Length - MaximumOutputCharacters);
        _outputBox.ScrollToEnd();
    }

    private static string CleanAnsi(string text)
    {
        return Regex.Replace(text, "\u001b\\[[0-?]*[ -/]*[@-~]", String.Empty);
    }

    private void SetUiState(string state)
    {
        _uiState = state;
        string key = state == "missingEngine" ? "missingEngine"
            : state == "running" ? "running"
            : state == "complete" ? "complete"
            : state == "error" ? "error" : "ready";
        _topStatus.Text = GetText(key);
        Color color = state == "error" || state == "missingEngine"
            ? Color.FromRgb(244, 173, 92)
            : state == "running" ? Color.FromRgb(145, 174, 255)
            : Color.FromRgb(114, 214, 161);
        _statusDot.Fill = new SolidColorBrush(color);
        if (state == "missingEngine") _engineState.Text = GetText("missingEngine");
        else if (state == "running") _engineState.Text = GetText("running");
        else if (state == "ready" || state == "complete") _engineState.Text = GetText("powerShellReady");
        else _engineState.Text = GetText("error");
    }

    private void SetHint(string key, string detail = null)
    {
        string text = GetText(key);
        _sessionHint.Text = String.IsNullOrEmpty(detail) ? text : text + " " + detail;
    }

    private string GetText(string key)
    {
        Dictionary<string, string> table = _language == "tr" ? Turkish : English;
        return table.ContainsKey(key) ? table[key] : key;
    }

    private string GetCategoryName(string category)
    {
        Dictionary<string, string> names = CategoryTranslations(_language);
        return names.ContainsKey(category) ? names[category] : category;
    }

    private void ApplyLanguage()
    {
        SetText("ProductLabel", GetText("product"));
        SetText("MenuLabel", GetText("menu"));
        SetText("EngineLabel", GetText("engine"));
        SetText("EngineFooter", GetText("engineFooter"));
        SetText("ControlLabel", GetText("control"));
        SetText("SubtitleText", GetText("subtitle"));
        SetText("OsLabel", GetText("os"));
        SetText("CpuLabel", GetText("cpu"));
        SetText("MemoryLabel", GetText("memory"));
        SetText("DiskLabel", GetText("disk"));
        SetText("DiagnosticsLabel", GetText("diagnostics"));
        SetText("LiveSessionLabel", GetText("live"));
        SetText("QuickLabel", GetText("quick"));
        _searchBox.ToolTip = GetText("search");
        _commandBox.ToolTip = GetText("input");
        _runButton.Content = GetText("send");
        _runSelectedButton.Content = GetText("runSelected");
        _refreshButton.Content = GetText("refresh");
        foreach (DiagnosticTool tool in _tools) tool.SetLanguage(_language);
        _toolView.Refresh();
        foreach (KeyValuePair<string, Button> entry in _quickButtons)
        {
            DiagnosticTool tool = _tools.First(x => x.Key == entry.Key);
            entry.Value.Content = tool.Name;
        }
        UpdateNavigationStyles();
        _pageTitle.Text = GetCategoryName(_category);
        UpdateToolCount();
        SetUiState(_uiState);
        if (_selectedTool != null) _toolDescription.Text = _selectedTool.Description;
        else _toolDescription.Text = GetText("welcome");
        if (_sessionHint.Text.Length == 0 || _sessionHint.Text == English["welcomeHint"] || _sessionHint.Text == Turkish["welcomeHint"])
            SetHint("welcomeHint");
    }

    private void SetText(string name, string value)
    {
        TextBlock text = _window.FindName(name) as TextBlock;
        if (text != null) text.Text = value;
    }

    private void UpdateToolCount()
    {
        _toolCount.Text = _toolView.Cast<object>().Count().ToString(CultureInfo.InvariantCulture)
            + " " + GetText("tools");
    }

    private void AnimateToolList()
    {
        var animation = new DoubleAnimation(0.45, 1.0, TimeSpan.FromMilliseconds(170))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };
        _toolList.BeginAnimation(UIElement.OpacityProperty, animation);
    }

    private void RefreshOverviewAsync()
    {
        int request = System.Threading.Interlocked.Increment(ref _overviewRequest);
        _osValue.Text = GetText("overviewLoading");
        Task.Run<OverviewData>(() => CollectOverview()).ContinueWith(task =>
        {
            Dispatch(delegate
            {
                if (request != _overviewRequest) return;
                if (task.IsFaulted)
                {
                    SetHint("overviewFailed");
                    AppendOutput("[error] " + GetText("overviewFailed") + " " + task.Exception.GetBaseException().Message);
                    return;
                }
                ApplyOverview(task.Result);
            });
        });
    }

    private static OverviewData CollectOverview()
    {
        var data = new OverviewData();
        using (var searcher = new ManagementObjectSearcher(
            "SELECT Caption, BuildNumber, FreePhysicalMemory, LastBootUpTime FROM Win32_OperatingSystem"))
        using (ManagementObjectCollection rows = searcher.Get())
        {
            foreach (ManagementObject row in rows)
            {
                data.Os = Convert.ToString(row["Caption"], CultureInfo.InvariantCulture);
                data.Build = Convert.ToString(row["BuildNumber"], CultureInfo.InvariantCulture);
                data.FreeMemoryKb = Convert.ToDouble(row["FreePhysicalMemory"], CultureInfo.InvariantCulture);
                string boot = Convert.ToString(row["LastBootUpTime"], CultureInfo.InvariantCulture);
                if (!String.IsNullOrEmpty(boot)) data.Uptime = DateTime.Now - ManagementDateTimeConverter.ToDateTime(boot);
                row.Dispose();
                break;
            }
        }
        using (var searcher = new ManagementObjectSearcher("SELECT TotalPhysicalMemory FROM Win32_ComputerSystem"))
        using (ManagementObjectCollection rows = searcher.Get())
        {
            foreach (ManagementObject row in rows)
            {
                data.TotalMemory = Convert.ToDouble(row["TotalPhysicalMemory"], CultureInfo.InvariantCulture);
                row.Dispose();
                break;
            }
        }
        using (var searcher = new ManagementObjectSearcher(
            "SELECT Name, NumberOfCores, NumberOfLogicalProcessors FROM Win32_Processor"))
        using (ManagementObjectCollection rows = searcher.Get())
        {
            foreach (ManagementObject row in rows)
            {
                data.CpuName = Convert.ToString(row["Name"], CultureInfo.InvariantCulture);
                data.Cores = Convert.ToInt32(row["NumberOfCores"], CultureInfo.InvariantCulture);
                data.LogicalProcessors = Convert.ToInt32(row["NumberOfLogicalProcessors"], CultureInfo.InvariantCulture);
                row.Dispose();
                break;
            }
        }
        string root = Path.GetPathRoot(Environment.SystemDirectory);
        var drive = new DriveInfo(root);
        data.Drive = root.TrimEnd('\\');
        data.DiskUsedPercent = drive.TotalSize <= 0 ? 0 :
            Math.Max(0, Math.Min(100, Math.Round((1.0 - (double)drive.AvailableFreeSpace / drive.TotalSize) * 100.0)));
        data.MemoryUsedPercent = data.TotalMemory <= 0 ? 0 :
            Math.Max(0, Math.Min(100, Math.Round((1.0 - (data.FreeMemoryKb * 1024.0 / data.TotalMemory)) * 100.0)));
        using (WindowsIdentity identity = WindowsIdentity.GetCurrent())
        {
            var principal = new WindowsPrincipal(identity);
            data.IsAdministrator = principal.IsInRole(WindowsBuiltInRole.Administrator);
        }
        return data;
    }

    private void ApplyOverview(OverviewData data)
    {
        _osValue.Text = data.Os;
        _buildValue.Text = GetText("systemBuild") + " " + data.Build;
        _cpuValue.Text = Regex.Replace(data.CpuName ?? String.Empty, "\\s+", " ").Trim();
        _cpuSub.Text = data.Cores + " " + GetText("cores") + " · " +
            data.LogicalProcessors + " " + GetText("logicalProcessors");
        _memoryValue.Text = data.MemoryUsedPercent.ToString(CultureInfo.InvariantCulture) + "% " +
            GetText("used") + " · " + Math.Round(data.TotalMemory / 1073741824.0, 1).ToString(CultureInfo.InvariantCulture) + " GB";
        _memoryBar.Value = data.MemoryUsedPercent;
        _diskValue.Text = data.Drive + " · " + data.DiskUsedPercent.ToString(CultureInfo.InvariantCulture) + "% " + GetText("used");
        _diskBar.Value = data.DiskUsedPercent;
        _uptimeValue.Text = GetText("uptime") + "  " +
            ((int)data.Uptime.TotalDays).ToString(CultureInfo.InvariantCulture) + GetText("days") + " " +
            data.Uptime.ToString(@"hh\:mm", CultureInfo.InvariantCulture);
        _adminValue.Text = data.IsAdministrator ? GetText("administrator") : GetText("standardUser");
    }

    private static Dictionary<string, string> CategoryTranslations(string language)
    {
        return language == "tr"
            ? new Dictionary<string, string>
            {
                { "Overview", "Genel Bakış" }, { "Performance", "Performans" },
                { "Hardware", "Donanım" }, { "Network", "Ağ" },
                { "Security", "Güvenlik" }, { "Maintenance", "Bakım" },
                { "Diagnostics", "Tanılama" }
            }
            : new Dictionary<string, string>
            {
                { "Overview", "Overview" }, { "Performance", "Performance" },
                { "Hardware", "Hardware" }, { "Network", "Network" },
                { "Security", "Security" }, { "Maintenance", "Maintenance" },
                { "Diagnostics", "Diagnostics" }
            };
    }

    private void OnClosing(object sender, CancelEventArgs e)
    {
        _closing = true;
        Process process = _backend;
        _backend = null;
        if (process != null && !HasExited(process))
        {
            try { process.Kill(); }
            catch (InvalidOperationException) { }
            catch (System.ComponentModel.Win32Exception) { }
        }
        if (process != null) process.Dispose();
    }

    private sealed class OverviewData
    {
        public string Os;
        public string Build;
        public string CpuName;
        public int Cores;
        public int LogicalProcessors;
        public double TotalMemory;
        public double FreeMemoryKb;
        public double MemoryUsedPercent;
        public double DiskUsedPercent;
        public string Drive;
        public TimeSpan Uptime;
        public bool IsAdministrator;
    }

    private sealed class DiagnosticTool : INotifyPropertyChanged
    {
        public string Category { get; private set; }
        public string Key { get; private set; }
        public string NameEnglish { get; private set; }
        public string NameTurkish { get; private set; }
        public string DescriptionEnglish { get; private set; }
        public string DescriptionTurkish { get; private set; }
        public string Name { get; private set; }
        public string Description { get; private set; }
        public event PropertyChangedEventHandler PropertyChanged;

        public DiagnosticTool(string category, string key, string nameEnglish, string nameTurkish,
            string descriptionEnglish, string descriptionTurkish)
        {
            Category = category;
            Key = key;
            NameEnglish = nameEnglish;
            NameTurkish = nameTurkish;
            DescriptionEnglish = descriptionEnglish;
            DescriptionTurkish = descriptionTurkish;
            SetLanguage("tr");
        }

        public void SetLanguage(string language)
        {
            Name = language == "tr" ? NameTurkish : NameEnglish;
            Description = language == "tr" ? DescriptionTurkish : DescriptionEnglish;
            if (PropertyChanged != null)
            {
                PropertyChanged(this, new PropertyChangedEventArgs("Name"));
                PropertyChanged(this, new PropertyChangedEventArgs("Description"));
            }
        }
    }
}
