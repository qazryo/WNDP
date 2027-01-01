using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using WntdcNative;

namespace Wndp;

internal static class SecurityViews
{
    public static IView Posture()
    {
        var posture = new KeyValueList();
        posture.Set("Secure Boot", "Checking...");
        var ports = new TableView<TcpConnectionRow>(
            () => DiagnosticsEngine.GetTcpConnections().Where(t => t.State == "Listen").OrderBy(t => t.LocalPort).ToList(),
            new("Address", r => r.LocalAddress, 160),
            new("Port", r => r.LocalPort, 80),
            new("PID", r => r.Pid, 70),
            new("Process", r => r.ProcessName, 200),
            new("Path", r => r.FilePath))
        {
            Search = r => $"{r.ProcessName} {r.LocalPort}"
        };
        ports
            .Action("Verify signature", r => Common.VerifyAsync(r[0].FilePath), "\uE73E")
            .Action("Open folder", r => Common.OpenFolder(r[0].FilePath), "\uE838")
            .WithRefresh();

        async Task LoadPostureAsync()
        {
            try
            {
                var p = await Task.Run(() => DiagnosticsEngine.GetSecurityPosture());
                posture.Set("Secure Boot", p.SecureBoot, p.SecureBoot is "ON" or "ENABLED" ? Ui.Good : Ui.Warn);
                posture.Set("Defender", L.F("{0}, signatures {1}", L.T(p.Defender), p.DefenderSignature));
                posture.Set("Tamper", p.DefenderTamper, p.DefenderTamper == "ON" ? Ui.Good : Ui.Warn);
                posture.Set("Firewall", p.Firewall);
                posture.Set("VBS / HVCI", $"{L.T(p.Vbs)}, HVCI {L.T(p.Hvci)}");
                posture.Set("TPM", p.Tpm);
            }
            catch (Exception ex) { Log.Error(ex); }
        }
        _ = LoadPostureAsync();

        var root = Ui.Rows((Ui.Card(posture, "Security posture"), 0), (ports.Root, 1));
        return new DelegatingView(root, ports, () => _ = LoadPostureAsync());
    }

    public static IView FileCheck()
    {
        var path = new TextBox { PlaceholderText = L.T("File path or process ID"), Width = 460 };
        var view = new TextView(null, "Choose a file to check its SHA-256 hash and digital signature.");

        async Task CheckAsync()
        {
            var target = path.Text.Trim().Trim('"');
            if (int.TryParse(target, out var pid))
            {
                target = DiagnosticsEngine.TryGetProcessPathFast(pid);
                if (string.IsNullOrEmpty(target))
                {
                    view.Output.Text = L.F("Cannot read the executable path of process {0}.", pid);
                    return;
                }
            }
            if (target.Length == 0) return;
            view.Output.Text = L.T("Checking...");
            var result = await Task.Run(() => DiagnosticsEngine.VerifyBinarySignature(target));
            view.Output.Text = Common.VerifyText(result).ReplaceLineEndings("\r\n");
        }

        view.Toolbar.Children.Add(path);
        view.Toolbar.Children.Add(Ui.Button("Browse", async () =>
        {
            var picked = await Host.PickOpenAsync(".exe", ".dll", ".sys", "*");
            if (picked is null) return;
            path.Text = picked;
            await CheckAsync();
        }, "\uE838"));
        view.Toolbar.Children.Add(Ui.Button("Check", CheckAsync, "\uE73E", ButtonKind.Primary));
        view.Toolbar.Children.Add(Ui.Button("Copy result", () => Common.Copy(view.Output.Text), "\uE8C8"));
        return view;
    }

    public static IView Firewall()
    {
        var inboundOnly = new CheckBox { Content = L.T("Inbound allow rules only"), IsChecked = true };
        var onlyInbound = true;
        var table = new TableView<FirewallRuleRow>(() => DiagnosticsEngine.GetFirewallRules(onlyInbound),
            new("Rule", r => r.DisplayName, 280),
            new("Direction", r => r.Direction, 90, true),
            new("Action", r => r.Action, 80, true),
            new("Profiles", r => r.Profile, 140),
            new("Protocol", r => r.Protocol, 80),
            new("Ports", r => r.LocalPorts, 100),
            new("Application", r => r.Program))
        {
            Search = r => $"{r.DisplayName} {r.LocalPorts} {r.Program}"
        };
        inboundOnly.Click += async (_, _) =>
        {
            onlyInbound = inboundOnly.IsChecked == true;
            await table.LoadAsync();
        };
        table.Toolbar.Children.Add(inboundOnly);
        table.WithRefresh();
        return table;
    }

    public static IView Users()
    {
        var table = new TableView<UserAccountRow>(() => DiagnosticsEngine.GetLocalUsers(),
            new("User", u => u.Name, 170),
            new("Enabled", u => u.Enabled, 80),
            new("Locked", u => u.LockedOut, 80),
            new("Role", u => u.Privilege, 120, true),
            new("SID", u => u.Sid, 320),
            new("Comment", u => u.Comment));
        table.WithRefresh();
        return table;
    }

    public static IView Privileges()
    {
        var table = new TableView<PrivilegeRow>(() => DiagnosticsEngine.GetTokenPrivileges(),
            new("Token privilege", p => p.Name, 360),
            new("State", p => p.State, 0, true));
        table.WithRefresh();
        return table;
    }

    public static IView CodeIntegrity() => Common.EventTable(() =>
    {
        var (available, info, events) = DiagnosticsEngine.GetCodeIntegrityEvents(14);
        return available ? events : throw new InvalidOperationException(info);
    });
}

internal sealed class DelegatingView(UIElement root, IView inner, Action? reload = null) : IView
{
    public UIElement Root => root;
    public void Activate() => inner.Activate();
    public void Deactivate() => inner.Deactivate();
    public void Reload()
    {
        reload?.Invoke();
        inner.Reload();
    }
}
