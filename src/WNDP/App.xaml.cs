using Microsoft.UI.Xaml;

using WntdcNative;

namespace Wndp;

public partial class App : Application
{
    private Window? _window;

    public App()
    {
        L.Language = LanguageSetting.Load();
        InitializeComponent();
        UnhandledException += (_, e) =>
        {
            e.Handled = true;
            Log.Error(e.Exception);
        };
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        _window = new MainWindow();
        _window.Activate();
    }
}
