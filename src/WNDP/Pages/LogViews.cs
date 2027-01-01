using WntdcNative;

namespace Wndp;

internal static class LogViews
{
    /// <summary>Actions that changed or tried to change the computer, and errors met while reading it.</summary>
    public static IView Activity()
    {
        var table = new TableView<DiagnosticLogEntry>(() => DiagnosticLogger.GetRecentEntries(),
            new("Time", e => e.Timestamp.ToString("yyyy-MM-dd HH:mm:ss"), 160),
            new("Level", e => e.Severity, 100, true),
            new("Source", e => e.Source, 240),
            new("Message", e => e.Message))
        {
            Filters =
            [
                ("All records", _ => true),
                ("Actions", e => e.Severity == LogSeverity.Audit),
                ("Warnings", e => e.Severity == LogSeverity.Warning),
                ("Errors", e => e.Severity == LogSeverity.Error)
            ],
            Detail = e => (e.Source, e.Message),
            EmptyText = "Nothing recorded since WNDP started."
        };
        table
            .Action("Details", r => Host.DetailAsync(r[0].Source, r[0].Message), "\uE946")
            .Action("Open log folder", _ => Common.OpenFolder(DiagnosticLogger.LogFilePath), "\uE838", needsSelection: false)
            .WithRefresh();
        return new LiveView(table);
    }
}

/// <summary>Reloads a table every time its page is opened.</summary>
internal sealed class LiveView(IView inner) : IView
{
    public Microsoft.UI.Xaml.UIElement Root => inner.Root;
    public void Activate() => inner.Reload();
    public void Deactivate() { }
    public void Reload() => inner.Reload();
}
