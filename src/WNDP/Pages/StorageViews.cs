using WntdcNative;

namespace Wndp;

internal static class StorageViews
{
    public static IView Volumes()
    {
        var table = new TableView<VolumeRow>(() => DiagnosticsEngine.GetStorageVolumes(),
            new("Drive", v => v.Drive, 70),
            new("Label", v => v.Label, 200),
            new("File system", v => v.FileSystem, 100),
            new("Used %", v => v.UsedPercent, 80),
            new("Used (GB)", v => v.UsedGb, 100),
            new("Free (GB)", v => v.FreeGb, 100),
            new("Total (GB)", v => v.TotalGb, 100),
            new("Serial", v => v.Serial));
        table.Action("Open drive", r => Common.OpenFolder(r[0].Drive + "\\"), "\uE838").WithRefresh();
        return table;
    }

    public static IView Disks()
    {
        var table = new TableView<PhysicalDiskRow>(() => DiagnosticsEngine.GetPhysicalDiskHealth(true),
            new("ID", d => d.Id, 60),
            new("Model", d => d.FriendlyName, 300),
            new("Media", d => d.MediaType, 90),
            new("Bus", d => d.BusType, 90),
            new("Health", d => d.HealthStatus, 110, true),
            new("Status", d => d.OperationalStatus, 140, true),
            new("Capacity", d => d.Capacity))
        {
            EmptyText = "Windows Storage API returned no disks."
        };
        table.WithRefresh();
        return table;
    }

    public static IView Hardware()
    {
        var table = new TableView<HardwareRow>(() => DiagnosticsEngine.GetHardwareInventory(true),
            new("Class", h => h.Category, 110, true),
            new("Device", h => h.Name, 320),
            new("Detail", h => h.Detail1, 200),
            new("Detail 2", h => h.Detail2, 200),
            new("State", h => h.Status, 0, true));
        table.WithRefresh();
        return table;
    }

    public static IView Slots()
    {
        var table = new TableView<PcieSlotRow>(() => DiagnosticsEngine.GetPcieAndUsbTopology(true).Slots,
            new("Slot", s => s.Designation, 300),
            new("Status", s => s.Status, 160, true),
            new("Usage", s => s.Usage, 0, true))
        {
            EmptyText = "The firmware reports no expansion slots."
        };
        table.WithRefresh();
        return table;
    }

    public static IView Usb()
    {
        var table = new TableView<UsbControllerRow>(() => DiagnosticsEngine.GetPcieAndUsbTopology(true).Usb,
            new("USB controller", u => u.Name, 380),
            new("Status", u => u.Status, 100, true),
            new("Device ID", u => u.PnpDeviceId));
        table.WithRefresh();
        return table;
    }

    public static IView TempCleanup()
    {
        var table = new TableView<TempFileRow>(() => DiagnosticsEngine.ScanOldTempFiles(),
            new("File", f => f.Name, 300),
            new("Size (MB)", f => f.SizeMb, 100),
            new("Modified", f => f.ModifiedText, 140),
            new("Path", f => f.FullPath))
        {
            MultiSelect = true,
            EmptyText = "No temporary files older than 7 days.",
            Summary = files => L.F("{0:0.##} MB can be freed", files.Sum(f => f.SizeBytes) / 1048576.0)
        };
        table
            .Action("Scan", _ => table.LoadAsync(), "\uE721", ButtonKind.Primary, needsSelection: false)
            .Action("Select all", _ =>
            {
                table.SelectAll(true);
                return Task.CompletedTask;
            }, needsSelection: false)
            .Action("Delete selected", async rows =>
            {
                if (!await Host.CanChangeAsync()) return;
                var megabytes = rows.Sum(f => f.SizeBytes) / 1048576.0;
                if (!await Host.ConfirmAsync("Delete files?", L.F("{0} temporary files ({1:0.##} MB) will be permanently deleted.", rows.Count, megabytes), "Delete")) return;
                foreach (var file in table.Items) file.IsSelected = false;
                foreach (var file in rows) file.IsSelected = true;
                var (deleted, skipped, freed) = await Task.Run(() => DiagnosticsEngine.DeleteSelectedTempFiles(rows));
                await Host.InfoAsync("Cleanup finished", L.F("Deleted: {0}\nSkipped: {1}\nFreed: {2:0.##} MB", deleted, skipped, freed / 1048576.0));
                await table.LoadAsync();
            }, "\uE74D", ButtonKind.Danger);
        return table;
    }
}
