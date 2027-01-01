using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Windows.Storage.Pickers;
using Windows.ApplicationModel.DataTransfer;

namespace Wndp;

internal static class Log
{
    public static string FilePath { get; } = System.IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WNDP", "error.log");

    public static void Error(Exception ex)
    {
        try
        {
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(FilePath)!);
            File.AppendAllText(FilePath, $"{DateTime.Now:s}  {ex}{Environment.NewLine}");
        }
        catch (Exception) { }
        Host.Status($"Error: {ex.Message}");
    }
}

/// <summary>Window-level services shared by every view.</summary>
internal static class Host
{
    private static readonly SemaphoreSlim DialogGate = new(1, 1);

    /// <summary>Set once the window is gone; background work must not touch the UI after that.</summary>
    public static bool Closing { get; set; }
    public static XamlRoot? XamlRoot { get; set; }
    public static WindowId WindowId { get; set; }
    public static Action<string> StatusSink { get; set; } = _ => { };
    public static Action<string> Navigate { get; set; } = _ => { };

    public static void Status(string text) => StatusSink(text);

    public static void Copy(string text, string what = "Copied to clipboard.")
    {
        var package = new DataPackage();
        package.SetText(text);
        Clipboard.SetContent(package);
        Status(what);
    }

    private static async Task<ContentDialogResult> ShowAsync(ContentDialog dialog)
    {
        await DialogGate.WaitAsync();
        try
        {
            dialog.XamlRoot = XamlRoot;
            dialog.RequestedTheme = ElementTheme.Dark;
            return await dialog.ShowAsync();
        }
        finally { DialogGate.Release(); }
    }

    public static async Task<bool> ConfirmAsync(string title, string message, string confirmText) =>
        await ShowAsync(new ContentDialog
        {
            Title = title,
            Content = new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap },
            PrimaryButtonText = confirmText,
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Close
        }) == ContentDialogResult.Primary;

    public static Task InfoAsync(string title, string message) =>
        ShowAsync(new ContentDialog
        {
            Title = title,
            Content = new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap, IsTextSelectionEnabled = true },
            CloseButtonText = "Close"
        });

    public static async Task DetailAsync(string title, string body)
    {
        var dialog = new ContentDialog
        {
            Title = title,
            Content = new ScrollViewer
            {
                MaxHeight = 460,
                Content = new TextBlock
                {
                    Text = body,
                    FontFamily = Ui.Mono,
                    FontSize = 12,
                    TextWrapping = TextWrapping.Wrap,
                    IsTextSelectionEnabled = true,
                    Width = 760
                }
            },
            PrimaryButtonText = "Copy",
            CloseButtonText = "Close"
        };
        dialog.Resources["ContentDialogMaxWidth"] = 860d;
        if (await ShowAsync(dialog) == ContentDialogResult.Primary) Copy(body);
    }

    public static async Task<string?> PickOpenAsync(params string[] extensions)
    {
        var picker = new FileOpenPicker(WindowId);
        foreach (var ext in extensions) picker.FileTypeFilter.Add(ext);
        return (await picker.PickSingleFileAsync())?.Path;
    }

    public static async Task<string?> PickSaveAsync(string suggestedName, params (string Label, string Extension)[] types)
    {
        var picker = new FileSavePicker(WindowId) { SuggestedFileName = suggestedName };
        foreach (var (label, ext) in types) picker.FileTypeChoices.Add(label, new List<string> { ext });
        return (await picker.PickSaveFileAsync())?.Path;
    }
}
