using WntdcNative;

namespace Wndp;

internal static class Common
{
    public static string VerifyText(BinaryVerifyResult r) =>
        !r.Found ? $"File not found: {r.Path}" : string.Join(Environment.NewLine,
            $"Status      : {r.Status}",
            $"Detail      : {r.StatusDetail}",
            $"Path        : {r.Path}",
            $"Size        : {r.SizeText}",
            $"Version     : {r.Version}  {r.Product}",
            $"Created     : {r.Created}",
            $"Modified    : {r.Modified}",
            $"SHA-256     : {r.Sha256}",
            $"Signer      : {r.Signer}",
            $"Issuer      : {r.Issuer}",
            $"Thumbprint  : {r.Thumbprint}",
            $"Valid       : {r.ValidRange}");

    public static async Task VerifyAsync(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            Host.Status("This row has no readable executable path.");
            return;
        }
        Host.Status($"Verifying {System.IO.Path.GetFileName(path)}...");
        var result = await Task.Run(() => DiagnosticsEngine.VerifyBinarySignature(path));
        Host.Status($"Signature check: {result.Status}");
        await Host.DetailAsync($"Signature: {System.IO.Path.GetFileName(path)}", VerifyText(result));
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
        if (!await Host.ConfirmAsync("End process?", $"'{name}' (PID {pid}) will be terminated. Unsaved work in it is lost.", "End process")) return;
        var (_, message) = await Task.Run(() => DiagnosticsEngine.TerminateProcessSafe(pid, name));
        Host.Status(message);
        await reload();
    }

    public static (string, string) EventDetail(EventRow e) => ($"Event {e.EventId}: {e.Provider}",
        $"Record    : {e.RecordId}\nTime      : {e.TimeText}\nLevel     : {e.Level}\nChannel   : {e.LogName}\nProvider  : {e.Provider}\n\n{e.Message}" +
        (string.IsNullOrWhiteSpace(e.Xml) ? "" : $"\n\n{e.Xml}"));

    public static TableView<EventRow> EventTable(Func<IReadOnlyList<EventRow>> loader)
    {
        var table = new TableView<EventRow>(loader,
            new("Time", e => e.TimeText, 150),
            new("Level", e => e.Level, 80),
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
