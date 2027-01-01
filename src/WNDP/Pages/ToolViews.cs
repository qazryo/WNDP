using System.Diagnostics;
using Microsoft.UI.Xaml;
using WntdcNative;

namespace Wndp;

internal static class ToolViews
{
    public static IView Power()
    {
        var battery = new KeyValueList();
        battery.Set("Battery", "Checking...");
        var plans = new TableView<PowerPlanRow>(() => DiagnosticsEngine.GetPowerPlans(true),
            new("Power plan", p => p.Name, 320),
            new("State", p => p.ActiveLabel, 100, true),
            new("GUID", p => p.Guid));

        async Task Apply(Func<(bool Ok, string Message)> change)
        {
            if (!await Host.CanChangeAsync()) return;
            var (_, message) = await Task.Run(change);
            Host.Status(message);
            await Host.InfoAsync("Power plan", message);
            await plans.LoadAsync();
        }

        plans
            .Action("Activate", r => Apply(() => DiagnosticsEngine.SetPowerSchemeNative(r[0].Guid, r[0].Name)), "\uE768", ButtonKind.Primary)
            .Action("Add Ultimate Performance", async _ =>
            {
                if (!await Host.CanChangeAsync()) return;
                if (!await Host.ConfirmAsync("Add power plan?", "Ultimate Performance will be added and activated. It uses more energy.", "Add")) return;
                await Apply(DiagnosticsEngine.AddAndActivateUltimatePerformance);
            }, needsSelection: false)
            .Action("Power requests", async _ => await Host.DetailAsync("Active power requests",
                await Task.Run(DiagnosticsEngine.GetPowerRequestsAsync)), needsSelection: false)
            .Action("Battery report", async _ =>
            {
                var path = await Host.PickSaveAsync($"WNDP_Battery_{DateTime.Now:yyyyMMdd}", (L.T("HTML report"), ".html"));
                if (path is null) return;
                var (_, message) = await Task.Run(() => DiagnosticsEngine.GenerateBatteryReportAsync(path));
                Host.Status(message);
                await Host.InfoAsync("Battery report", message);
            }, "\uEDE1", needsSelection: false)
            .WithRefresh(export: false);

        async Task LoadBatteryAsync()
        {
            try
            {
                var b = await Task.Run(DiagnosticsEngine.GetBatteryAndThermal);
                if (b.HasBattery)
                {
                    battery.Set("Battery", $"{b.ChargePercent}%, {L.T(b.AcState)}, {L.T(b.PowerMode)}");
                    battery.Set("Health", b.DesignCapacityMwh > 0 ? L.F("{0:0.0}% (wear {1:0.0}%)", b.HealthPercent, b.WearPercent) : "Not exposed");
                    battery.Set("Capacity", b.DesignCapacityMwh > 0 ? L.F("{0:0} of {1:0} mWh", b.FullCapacityMwh, b.DesignCapacityMwh) : "Not exposed");
                    battery.Set("Voltage / rate", $"{b.VoltageV:0.00} V, {b.ChargeRateW:0.00} W");
                }
                else battery.Set("Battery", "No battery");
                battery.Set("Thermals", b.ThermalZones.Count == 0
                    ? "Not exposed by firmware"
                    : string.Join(", ", b.ThermalZones.Select(z => $"{z.Celsius:0.0} \u00B0C")));
            }
            catch (Exception ex) { Log.Error(ex); }
        }
        _ = LoadBatteryAsync();

        return new DelegatingView(Ui.Rows((Ui.Card(battery, "Battery and thermals"), 0), (plans.Root, 1)), plans, () => _ = LoadBatteryAsync());
    }

    public static IView Trace(DiagnosticsEngine engine)
    {
        var view = new TextView(engine.GetEtwStatusAsync, "");
        view.Toolbar.Children.Add(Ui.Button("Start recording", async () =>
        {
            var (_, message) = await Task.Run(engine.StartWprTraceAsync);
            Host.Status(message);
            await view.LoadAsync();
        }, "\uE7C8", ButtonKind.Primary));
        view.Toolbar.Children.Add(Ui.Button("Stop and save", async () =>
        {
            Host.Status("Saving trace...");
            var (_, message) = await Task.Run(engine.StopWprTraceAsync);
            Host.Status(message);
            await Host.InfoAsync("Performance trace", message);
            await view.LoadAsync();
        }, "\uE71A", ButtonKind.Danger));
        return view;
    }

    public static IView Integrity()
    {
        var view = new TextView(null, "Runs DISM /CheckHealth and then SFC /verifyonly. Both only check; nothing is repaired.");
        var running = false;
        view.Toolbar.Children.Add(Ui.Button("Check Windows files", async () =>
        {
            if (running) return;
            if (!await Host.ConfirmAsync("Check Windows files?", "This needs administrator rights and can take several minutes.", "Start")) return;
            running = true;
            view.Output.Text = "";
            Host.Status("Checking Windows files...");
            try
            {
                await Task.Run(() => DiagnosticsEngine.RunSystemIntegrityAsync(
                    line => view.Output.DispatcherQueue.TryEnqueue(() => view.Append(line))));
                Host.Status("Windows file check finished.");
            }
            finally { running = false; }
        }, "\uE768", ButtonKind.Primary));
        return view;
    }

    public static IView Toolchain()
    {
        var table = new TableView<ToolRow>(() => DiagnosticsEngine.GetToolchainInventory(true),
            new("Tool", t => t.Name, 170),
            new("Status", t => t.Status, 100, true),
            new("Purpose", t => t.Description, 320, true),
            new("Path", t => t.Path));
        table
            .Action("Run", r =>
            {
                if (!r[0].Found) Host.Status(L.F("{0} is not installed.", r[0].Name));
                else Process.Start(new ProcessStartInfo(r[0].Path) { UseShellExecute = true });
                return Task.CompletedTask;
            }, "\uE768", ButtonKind.Primary)
            .Action("Open folder", r => Common.OpenFolder(r[0].Found ? r[0].Path : ""), "\uE838")
            .WithRefresh();
        return table;
    }
}
