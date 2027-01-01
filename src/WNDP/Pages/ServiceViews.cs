using Microsoft.UI.Xaml.Controls;
using WntdcNative;

namespace Wndp;

internal static class ServiceViews
{
    public static IView Services()
    {
        var table = new TableView<ServiceRow>(() => DiagnosticsEngine.GetServices(true),
            new("Name", s => s.Name, 200),
            new("Display name", s => s.DisplayName, 280),
            new("State", s => s.State, 90, true),
            new("Start mode", s => s.StartMode, 100, true),
            new("PID", s => s.Pid, 70),
            new("Account", s => s.Account, 150),
            new("Path", s => s.BinaryPath))
        {
            Key = s => s.Name,
            Search = s => $"{s.Name} {s.DisplayName}",
            Filters =
            [
                ("All services", _ => true),
                ("Automatic but stopped", s => s.StartMode == "Auto" && s.State != "Running"),
                ("Running only", s => s.State == "Running"),
                ("Stopped only", s => s.State == "Stopped")
            ],
            Summary = services => L.F("{0} running", services.Count(s => s.State == "Running"))
        };

        async Task Control(ServiceRow service, string action)
        {
            if (!await Host.CanChangeAsync()) return;
            if (action != "Start" && !await Host.ConfirmAsync($"{action} service?", L.F("{0} '{1}'? Programs that depend on it may stop working.", L.T(action), service.DisplayName), action)) return;
            Host.Status($"{L.T(action)}: {service.Name}...");
            var (_, message) = await Task.Run(() => DiagnosticsEngine.ControlServiceNative(service.Name, action));
            Host.Status(message);
            await table.LoadAsync(quiet: true);
        }

        table
            .Action("Start", r => Control(r[0], "Start"), "\uE768", ButtonKind.Primary)
            .Action("Restart", r => Control(r[0], "Restart"), "\uE72C")
            .Action("Stop", r => Control(r[0], "Stop"), "\uE71A", ButtonKind.Danger)
            .Action("Copy name", r => Common.Copy(r[0].Name))
            .Action("Copy path", r => Common.Copy(r[0].BinaryPath))
            .WithRefresh();
        return table;
    }

    public static IView Startup()
    {
        var table = new TableView<StartupRow>(() => DiagnosticsEngine.GetStartupEntries(),
            new("Name", s => s.Name, 220),
            new("Enabled", s => s.IsEnabled, 80),
            new("User", s => s.User, 130),
            new("Location", s => s.Location, 300),
            new("Command", s => s.Command));
        table
            .Action("Enable / disable", async r =>
            {
                if (!await Host.CanChangeAsync()) return;
                var verb = r[0].IsEnabled ? "Disable" : "Enable";
                if (!await Host.ConfirmAsync($"{verb} startup entry?", $"{L.T(verb)}: '{r[0].Name}'?", verb)) return;
                var (_, message) = await Task.Run(() => DiagnosticsEngine.ToggleStartupEntry(r[0]));
                Host.Status(message);
                await Host.InfoAsync("Startup entry", message);
                await table.LoadAsync();
            }, "\uE7E8", ButtonKind.Primary)
            .Action("Copy command", r => Common.Copy(r[0].Command))
            .WithRefresh();
        return table;
    }

    public static IView Tasks()
    {
        var includeMicrosoft = new CheckBox { Content = L.T("Include Microsoft tasks") };
        var include = false;
        var table = new TableView<ScheduledTaskRow>(() => DiagnosticsEngine.GetScheduledTasks(include),
            new("Task", t => t.Name, 230),
            new("State", t => t.State, 90, true),
            new("Last run", t => t.LastRunTime, 140),
            new("Next run", t => t.NextRunTime, 140),
            new("Folder", t => t.Path, 220),
            new("Action", t => t.Action))
        {
            Key = t => t.Path
        };

        async Task Manage(ScheduledTaskRow task, string action)
        {
            if (!await Host.CanChangeAsync()) return;
            if (action == "Disable" && !await Host.ConfirmAsync("Disable task?", L.F("'{0}' will no longer run on schedule.", task.Name), "Disable")) return;
            var (_, message) = await Task.Run(() => DiagnosticsEngine.ManageScheduledTask(task.Path, action));
            Host.Status(message);
            await table.LoadAsync(quiet: true);
        }

        includeMicrosoft.Click += async (_, _) =>
        {
            include = includeMicrosoft.IsChecked == true;
            await table.LoadAsync();
        };
        table.Toolbar.Children.Add(includeMicrosoft);
        table
            .Action("Run", r => Manage(r[0], "Run"), "\uE768", ButtonKind.Primary)
            .Action("Enable", r => Manage(r[0], "Enable"))
            .Action("Disable", r => Manage(r[0], "Disable"), kind: ButtonKind.Danger)
            .WithRefresh();
        return table;
    }

    public static IView Drivers()
    {
        var mode = 0;
        var table = new TableView<DriverRow>(() => mode switch
        {
            1 => DiagnosticsEngine.GetSignedDrivers().Where(d => d.Signed == "Unsigned").ToList(),
            2 => DiagnosticsEngine.GetPnpFaults(),
            3 => DiagnosticsEngine.GetKernelDrivers().Select(x => new DriverRow
            {
                Name = x.Name, Provider = x.DisplayName, Version = x.StartMode, Signed = x.State, Path = x.Path
            }).ToList(),
            _ => DiagnosticsEngine.GetSignedDrivers()
        },
            new("Driver / device", d => d.Name, 280),
            new("Provider / display name", d => d.Provider, 220),
            new("Version / start mode", d => d.Version, 150),
            new("Signature / state", d => d.Signed, 130, true),
            new("INF / path", d => d.Path));

        var view = new ComboBox { MinWidth = 220 };
        foreach (var name in new[] { "Installed PnP drivers", "Unsigned drivers", "Devices with faults", "Running kernel drivers" }) view.Items.Add(L.T(name));
        view.SelectedIndex = 0;
        view.SelectionChanged += async (_, _) =>
        {
            mode = view.SelectedIndex;
            table.EmptyText = mode switch { 1 => "No unsigned drivers found.", 2 => "No device faults.", _ => "No drivers found." };
            await table.LoadAsync();
        };
        table.Toolbar.Children.Add(view);
        table.WithRefresh();
        return table;
    }
}
