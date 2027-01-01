using WntdcNative;

namespace Wndp;

internal static class Common
{
    public static string VerifyText(BinaryVerifyResult r) =>
        !r.Found ? L.F("File not found: {0}", r.Path) : Fields(
            ("Status", L.T(r.Status)),
            ("Detail", L.T(r.StatusDetail)),
            ("Path", r.Path),
            ("Size", r.SizeText),
            ("Version", $"{r.Version}  {r.Product}"),
            ("Created", r.Created),
            ("Modified", r.Modified),
            ("SHA-256", r.Sha256),
            ("Signer", L.T(r.Signer)),
            ("Issuer", r.Issuer),
            ("Thumbprint", r.Thumbprint),
            ("Valid", r.ValidRange));

    /// <summary>Aligned "label : value" lines for the monospace dialogs.</summary>
    public static string Fields(params (string Label, object? Value)[] fields)
    {
        var width = fields.Max(f => L.T(f.Label).Length);
        return string.Join(Environment.NewLine, fields.Select(f => $"{L.T(f.Label).PadRight(width)} : {f.Value}"));
    }

    public static async Task VerifyAsync(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            Host.Status("This row has no readable executable path.");
            return;
        }
        Host.Status(L.F("Verifying {0}...", System.IO.Path.GetFileName(path)));
        var result = await Task.Run(() => DiagnosticsEngine.VerifyBinarySignature(path));
        Host.Status(L.F("Signature check: {0}", L.T(result.Status)));
        await Host.DetailAsync(L.F("Signature: {0}", System.IO.Path.GetFileName(path)), VerifyText(result));
    }

    public static Task OpenFolder(string path)
    {
        if (string.IsNullOrEmpty(path)) Host.Status("This row has no path.");
        else AppDiscovery.OpenInExplorer(path);
        return Task.CompletedTask;
    }

    public static Task Copy(string text)
    {
        Host.Copy(text);
        return Task.CompletedTask;
    }

    public static async Task TerminateAsync(int pid, string name, Func<Task> reload)
    {
        if (!await Host.CanChangeAsync()) return;
        if (!await Host.ConfirmAsync("End process?", L.F("'{0}' (PID {1}) will be ended. Unsaved work in it is lost.", name, pid), "End process")) return;
        var (_, message) = await Task.Run(() => DiagnosticsEngine.TerminateProcessSafe(pid, name));
        Host.Status(message);
        await reload();
    }

    public static (string, string) EventDetail(EventRow e) => (L.F("Event {0}: {1}", e.EventId, e.Provider),
        Fields(("Record", e.RecordId), ("Time", e.TimeText), ("Level", L.T(e.Level)), ("Channel", e.LogName), ("Provider", e.Provider)) +
        $"\n\n{e.Message}" + (string.IsNullOrWhiteSpace(e.Xml) ? "" : $"\n\n{e.Xml}"));

    public static TableView<EventRow> EventTable(Func<IReadOnlyList<EventRow>> loader)
    {
        var table = new TableView<EventRow>(loader,
            new("Time", e => e.TimeText, 150),
            new("Level", e => e.Level, 80, true),
            new("Event ID", e => e.EventId, 80),
            new("Provider", e => e.Provider, 220),
            new("Message", e => e.Message))
        {
            Detail = EventDetail,
            EmptyText = "No events in this range."
        };
        table.Action("Details", rows =>
        {
            var (title, body) = EventDetail(rows[0]);
            return Host.DetailAsync(title, body);
        }, "\uE946").WithRefresh();
        return table;
    }
}
