using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using WntdcNative;

namespace Wndp;

internal static class NetworkViews
{
    public static IView Dns()
    {
        var table = new TableView<DnsResultRow>(() => DiagnosticsEngine.MeasureDnsMatrixAsync().GetAwaiter().GetResult(),
            new("Resolver", r => r.Name, 230),
            new("Server", r => r.Server, 140),
            new("Median (ms)", r => r.MedianMs, 105),
            new("Min (ms)", r => r.MinMs, 90),
            new("Max (ms)", r => r.MaxMs, 90),
            new("Response code", r => r.RCodeNote, 140),
            new("Status", r => r.Status, 0, true))
        {
            EmptyText = "Press \"Measure resolvers\" to test DNS latency."
        };

        var adapters = new ComboBox { MinWidth = 320, PlaceholderText = L.T("Network adapter") };
        var info = Ui.Text(L.T("Reading adapters..."), 12, Ui.Muted);
        info.TextWrapping = TextWrapping.Wrap;
        info.FontFamily = Ui.Mono;
        adapters.SelectionChanged += (_, _) =>
        {
            if (adapters.SelectedItem is not AdapterRow a) return;
            info.Text = $"IPv4 {a.IpAddress}/{a.PrefixLength}  \u00B7  {L.T("Gateway")} {a.Gateway}  \u00B7  DNS {a.Dns}  \u00B7  {L.T(a.DhcpEnabled ? "DHCP" : "Static")}  \u00B7  MTU {a.Mtu}  \u00B7  {a.LinkSpeed}  \u00B7  MAC {a.Mac}";
        };

        async Task LoadAdaptersAsync()
        {
            try
            {
                var selected = (adapters.SelectedItem as AdapterRow)?.IfIndex;
                var list = await Task.Run(DiagnosticsEngine.GetActivePhysicalAdapters);
                adapters.Items.Clear();
                foreach (var a in list) adapters.Items.Add(a);
                adapters.SelectedItem = list.FirstOrDefault(a => a.IfIndex == selected) ?? list.FirstOrDefault();
                if (list.Count == 0) info.Text = L.T("No active physical adapter");
            }
            catch (Exception ex) { Log.Error(ex); }
        }

        table.Action("Measure resolvers", _ => table.LoadAsync(), "\uE768", ButtonKind.Primary, needsSelection: false)
             .Action("Flush DNS cache", async _ =>
             {
                 if (await Host.CanChangeAsync()) Host.Status(DiagnosticsEngine.FlushDnsNative());
             }, "\uE74D", needsSelection: false);
        table.Toolbar.Children.Add(adapters);
        foreach (var preset in new[] { "Cloudflare", "Google", "Quad9", "DHCP" })
        {
            table.Toolbar.Children.Add(Ui.Button(preset == "DHCP" ? "Reset to DHCP" : L.F("Use {0}", preset), async () =>
            {
                if (adapters.SelectedItem is not AdapterRow a)
                {
                    Host.Status("Select a network adapter first.");
                    return;
                }
                if (!await Host.CanChangeAsync()) return;
                if (!await Host.ConfirmAsync("Change DNS?", L.F("Apply {0} DNS settings to '{1}'?", preset, a.Name), "Apply")) return;
                var (_, message) = await Task.Run(() => DiagnosticsEngine.SetAdapterDnsAsync(a.IfIndex, a.Name, preset));
                Host.Status(message);
                await Host.InfoAsync("DNS settings", message);
                await LoadAdaptersAsync();
            }));
        }
        _ = LoadAdaptersAsync();

        var card = Ui.Card(info, padding: 10);
        var root = Ui.Rows((card, 0), (table.Root, 1));
        return new ComposedView(root);
    }

    public static IView Sockets()
    {
        var table = new TableView<TcpConnectionRow>(() => DiagnosticsEngine.GetTcpConnections(),
            new("Process", r => r.ProcessName, 170),
            new("PID", r => r.Pid, 70),
            new("Local address", r => r.LocalAddress, 150),
            new("Port", r => r.LocalPort, 70),
            new("Remote address", r => r.RemoteAddress, 150),
            new("Port", r => r.RemotePort, 70),
            new("State", r => r.State, 110, true),
            new("Path", r => r.FilePath))
        {
            Key = r => (r.LocalAddress, r.LocalPort, r.RemoteAddress, r.RemotePort),
            Search = r => $"{r.ProcessName} {r.Pid} {r.LocalEndpoint} {r.RemoteEndpoint}",
            Filters =
            [
                ("All sockets", _ => true),
                ("Established, external", r => r.State == "Established" && r.IsExternal),
                ("Listening", r => r.State == "Listen"),
                ("Closing or waiting", r => r.State is "TimeWait" or "CloseWait")
            ]
        };
        table
            .Action("End owner process", r => Common.TerminateAsync(r[0].Pid, r[0].ProcessName, () => table.LoadAsync()), "\uE711", ButtonKind.Danger)
            .Action("Verify signature", r => Common.VerifyAsync(r[0].FilePath), "\uE73E")
            .Action("Open folder", r => Common.OpenFolder(r[0].FilePath), "\uE838")
            .Action("Copy endpoints", r => Common.Copy($"{r[0].LocalEndpoint} -> {r[0].RemoteEndpoint} ({r[0].State}, PID {r[0].Pid})"))
            .WithRefresh();
        return table;
    }

    public static IView Arp()
    {
        var table = new TableView<ArpRow>(() => DiagnosticsEngine.GetArpTable(),
            new("IPv4 address", r => r.IpAddress, 200),
            new("MAC address", r => r.MacAddress, 220),
            new("Type", r => r.Type, 120, true),
            new("Interface", r => r.InterfaceIndex));
        table.WithRefresh();
        return table;
    }

    public static IView HostsFile()
    {
        var view = new TextView(() =>
        {
            var lines = DiagnosticsEngine.GetHostsOverrides();
            return Task.FromResult(lines.Count > 0 ? string.Join("\r\n", lines) : L.T("No custom entries in the hosts file."));
        }, "");
        view.Toolbar.Children.Add(Ui.Button("Open hosts folder", () => Common.OpenFolder(DiagnosticsEngine.HostsFilePath), "\uE838"));
        return view;
    }

    public static IView Wifi() => new TextView(DiagnosticsEngine.GetWifiDiagnosticsAsync, "");

    public static IView Shares()
    {
        var table = new TableView<SmbShareRow>(() => DiagnosticsEngine.GetSmbShares(),
            new("Share", r => r.Name, 170),
            new("Local path", r => r.Path, 280),
            new("Type", r => r.Type, 130, true),
            new("Uses", r => r.CurrentUses, 70),
            new("Description", r => r.Description))
        {
            EmptyText = "No shared folders."
        };
        table.WithRefresh();
        return table;
    }

    public static IView Sessions()
    {
        var table = new TableView<SmbSessionRow>(() => DiagnosticsEngine.GetSmbSessions(),
            new("Client", r => r.Client, 240),
            new("User", r => r.User, 200),
            new("Open files", r => r.OpenFiles, 100),
            new("Connected (s)", r => r.ConnectedSeconds, 120),
            new("Idle (s)", r => r.IdleSeconds))
        {
            EmptyText = "No inbound sessions. Listing them may require administrator rights."
        };
        table.WithRefresh();
        return table;
    }
}

/// <summary>A view that is fully set up by its factory.</summary>
internal sealed class ComposedView(UIElement root) : IView
{
    public UIElement Root => root;
    public void Activate() { }
    public void Deactivate() { }
    public void Reload() { }
}
