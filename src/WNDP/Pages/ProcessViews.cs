using Microsoft.UI.Xaml.Controls;
using WntdcNative;

namespace Wndp;

internal static class ProcessViews
{
    public static IView Processes(DiagnosticsEngine engine)
    {
        var modules = new TableView<ModuleRow>(null,
            new("Module", m => m.Name, 220),
            new("Size (KB)", m => m.SizeKb, 90),
            new("Version", m => m.Version, 150),
            new("Path", m => m.Path))
        {
            EmptyText = "Select a process to list its loaded modules."
        };
        modules
            .Action("Verify signature", r => Common.VerifyAsync(r[0].Path), "\uE73E")
            .Action("Open folder", r => Common.OpenFolder(r[0].Path), "\uE838")
            .Action("Copy path", r => Common.Copy(r[0].Path));

        var table = new TableView<ProcessRow>(() =>
        {
            lock (engine) return engine.GetProcesses();
        },
            new("PID", p => p.Pid, 70),
            new("Name", p => p.Name, 210),
            new("CPU %", p => p.CpuPercent, 70),
            new("Memory (MB)", p => p.MemoryMb, 105),
            new("Private (MB)", p => p.PrivateMb, 105),
            new("Threads", p => p.Threads, 75),
            new("Handles", p => p.Handles, 75),
            new("Path", p => p.FilePath))
        {
            Key = p => p.Pid,
            Search = p => $"{p.Pid} {p.Name} {p.FilePath}",
            RefreshSeconds = 3
        };

        var shownPid = -1;
        table.SelectionChanged += async process =>
        {
            if (process is null || process.Pid == shownPid) return;
            shownPid = process.Pid;
            var pid = process.Pid;
            modules.EmptyText = "No readable modules (protected process or no access).";
            modules.Loader = () => DiagnosticsEngine.GetProcessModules(pid).Modules;
            await modules.LoadAsync();
        };

        table
            .Action("End process", async r =>
            {
                if (r[0].IsProtected)
                {
                    await Host.InfoAsync("Protected process", L.F("'{0}' is a protected system process and cannot be ended.", r[0].Name));
                    return;
                }
                await Common.TerminateAsync(r[0].Pid, r[0].Name, () => table.LoadAsync(quiet: true));
            }, "\uE711", ButtonKind.Danger)
            .Action("Verify signature", r => Common.VerifyAsync(r[0].FilePath), "\uE73E")
            .Action("Open folder", r => Common.OpenFolder(r[0].FilePath), "\uE838")
            .Action("Copy path", r => Common.Copy(r[0].FilePath))
            .WithRefresh();

        return new SplitView(table, modules);
    }

    public static IView Applications()
    {
        var includeHidden = false;
        var showHidden = new CheckBox { Content = L.T("Show hidden entries") };
        ToolTipService.SetToolTip(showHidden, L.T("Updaters, helpers, services and system components"));
        var table = new TableView<AppEntry>(() => AppDiscovery.DiscoverAppsDetailed(new AppDiscoveryConfig { ShowExcluded = includeHidden }),
            new("Application", a => a.Name, 240),
            new("Category", a => a.Category, 140, true),
            new("Source", a => a.Source, 160, true),
            new("Process", a => a.ProcessName, 150),
            new("State", a => a.Status, 100, true),
            new("Why hidden", a => a.ExclusionReason, 220, true),
            new("Path", a => a.Path))
        {
            Search = a => $"{a.Name} {a.Path} {a.Publisher} {L.T(a.Category)}",
            Filters =
            [
                ("All entries", _ => true),
                ("Running only", a => a.IsRunning),
                ("Stopped only", a => !a.IsRunning),
                ("Hidden only", a => a.IsExcluded)
            ],
            EmptyText = "No third-party applications found."
        };
        showHidden.Click += async (_, _) =>
        {
            includeHidden = showHidden.IsChecked == true;
            await table.LoadAsync();
        };
        Task Launch(AppEntry app)
        {
            AppDiscovery.LaunchUserLevelApp(app.Path);
            Host.Status(L.F("Started {0} without administrator rights.", app.Name));
            return Task.CompletedTask;
        }
        table.Toolbar.Children.Add(showHidden);
        table
            .Action("Launch", r => Launch(r[0]), "\uE768", ButtonKind.Primary)
            .Action("Verify signature", r => Common.VerifyAsync(r[0].Path), "\uE73E")
            .Action("Open folder", r => Common.OpenFolder(r[0].Path), "\uE838")
            .Action("Copy path", r => Common.Copy(r[0].Path))
            .WithRefresh();
        return table;
    }
}