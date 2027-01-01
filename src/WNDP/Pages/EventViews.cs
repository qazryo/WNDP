using System.Diagnostics;
using Microsoft.UI.Xaml.Controls;
using WntdcNative;

namespace Wndp;

internal static class EventViews
{
    public static IView SystemLog()
    {
        var range = new ComboBox { MinWidth = 160 };
        foreach (var name in new[] { "Latest 150", "Last hour", "Last 24 hours", "Last 7 days" }) range.Items.Add(L.T(name));
        range.SelectedIndex = 0;
        var hideDcom = new CheckBox { Content = L.T("Hide DCOM 10016"), IsChecked = true };
        var hours = 0;
        var hide = true;

        var table = Common.EventTable(() =>
        {
            var events = DiagnosticsEngine.GetSystemEvents(hours, hide, 150);
            var error = DiagnosticsEngine.LastEventLogError;
            return string.IsNullOrEmpty(error) ? events : throw new InvalidOperationException(error);
        });
        range.SelectionChanged += async (_, _) =>
        {
            hours = range.SelectedIndex switch { 1 => 1, 2 => 24, 3 => 168, _ => 0 };
            await table.LoadAsync();
        };
        hideDcom.Click += async (_, _) =>
        {
            hide = hideDcom.IsChecked == true;
            await table.LoadAsync();
        };
        table.Toolbar.Children.Add(range);
        table.Toolbar.Children.Add(hideDcom);
        return table;
    }

    public static IView Reliability() => Common.EventTable(() => DiagnosticsEngine.GetReliabilityEvents(7));

    public static IView CrashDumps()
    {
        CrashDumpAuditResult? audit = null;
        var table = new TableView<CrashDumpRow>(() => (audit = DiagnosticsEngine.GetCrashDumpAudit()).Dumps,
            new("Dump file", d => d.Name, 240),
            new("Size (MB)", d => d.SizeMb, 100),
            new("Modified", d => d.ModifiedText, 160),
            new("Format", d => d.Format, 260),
            new("Streams", d => d.Streams, 90),
            new("Dump time", d => d.DumpTimestamp))
        {
            EmptyText = "No crash dumps found.",
            Summary = _ => audit is null ? "" : L.F("Debug info: {0}, folder: {1}, auto reboot: {2}", audit.DebugInfoType, audit.MinidumpDir, L.T(audit.AutoReboot.ToString()))
        };
        table
            .Action("Analyze in WinDbg", rows =>
            {
                if (string.IsNullOrEmpty(audit?.WinDbgPath))
                {
                    Host.Status("WinDbg is not installed.");
                    return Task.CompletedTask;
                }
                Process.Start(new ProcessStartInfo(audit.WinDbgPath, $"-z \"{rows[0].FullPath}\"") { UseShellExecute = true });
                return Task.CompletedTask;
            }, "\uE9D9")
            .Action("Open dump folder", _ =>
            {
                var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Minidump");
                if (Directory.Exists(folder)) return Common.OpenFolder(folder);
                return Host.InfoAsync("Dump folder", "This computer has no Windows\\Minidump folder.");
            }, "\uE838", needsSelection: false)
            .WithRefresh();
        return table;
    }

    public static IView Bugchecks() => Common.EventTable(() => DiagnosticsEngine.GetCrashDumpAudit().BugcheckEvents);

    public static IView Internals()
    {
        var table = new TableView<KeyValueRow>(() => DiagnosticsEngine.GetWindowsInternals(),
            new("Parameter", r => r.Label, 280, true),
            new("Value", r => r.Value, 0, true));
        table.WithRefresh();
        return table;
    }

    public static IView Updates()
    {
        var table = new TableView<HotfixRow>(() => DiagnosticsEngine.GetHotfixes(true),
            new("Update", h => h.HotFixId, 140),
            new("Type", h => h.Description, 200, true),
            new("Installed", h => h.InstalledOn, 140),
            new("Installed by", h => h.InstalledBy));
        table.WithRefresh();
        return table;
    }

    public static IView Boot() => new TextView(DiagnosticsEngine.GetBcdBootAuditAsync, "");
}
