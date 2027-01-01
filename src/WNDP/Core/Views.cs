using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

using WntdcNative;

namespace Wndp;

internal interface IView
{
    UIElement Root { get; }
    void Activate();
    void Deactivate();
    void Reload();
}

/// <summary>Timer that never overlaps its own work.</summary>
internal sealed class Poller
{
    private readonly DispatcherTimer _timer = new();
    private readonly Func<Task> _work;
    private bool _busy;

    public Poller(double seconds, Func<Task> work)
    {
        _work = work;
        _timer.Interval = TimeSpan.FromSeconds(seconds);
        _timer.Tick += async (_, _) => await RunAsync();
    }

    public async Task RunAsync()
    {
        if (_busy) return;
        _busy = true;
        try { await _work(); }
        catch (Exception ex)
        {
            if (!Host.Closing) Log.Error(ex);
        }
        finally { _busy = false; }
    }

    public void Start()
    {
        _timer.Start();
        _ = RunAsync();
    }

    public void Stop() => _timer.Stop();
}

/// <summary>A navigation section: a tab strip whose tabs are built on first visit.</summary>
internal sealed class SectionView : IView
{
    private readonly List<(string Name, Func<IView> Create)> _tabs;
    private readonly Dictionary<int, IView> _views = new();
    private readonly SelectorBar _bar = new();
    private readonly Grid _host = new();
    private IView? _current;
    private bool _active;

    public UIElement Root { get; }

    public SectionView(params (string Name, Func<IView> Create)[] tabs)
    {
        _tabs = tabs.ToList();
        foreach (var (name, _) in _tabs) _bar.Items.Add(new SelectorBarItem { Text = L.T(name) });
        _bar.SelectionChanged += (_, _) => Show(_bar.Items.IndexOf(_bar.SelectedItem));
        Root = Ui.Rows((_bar, 0), (_host, 1));
        _bar.SelectedItem = _bar.Items[0];
        Show(0);
    }

    private void Show(int index)
    {
        if (index < 0) return;
        if (!_views.TryGetValue(index, out var view)) _views[index] = view = _tabs[index].Create();
        if (ReferenceEquals(view, _current)) return;
        _current?.Deactivate();
        _current = view;
        _host.Children.Clear();
        _host.Children.Add(view.Root);
        if (_active) view.Activate();
    }

    public void Activate()
    {
        _active = true;
        _current?.Activate();
    }

    public void Deactivate()
    {
        _active = false;
        _current?.Deactivate();
    }

    public void Reload() => _current?.Reload();
}

internal sealed class SplitView : IView
{
    private readonly IView _top;
    private readonly IView _bottom;

    public UIElement Root { get; }

    public SplitView(IView top, IView bottom, double topWeight = 1.4)
    {
        _top = top;
        _bottom = bottom;
        Root = Ui.Rows((top.Root, topWeight), (bottom.Root, 1));
    }

    public void Activate()
    {
        _top.Activate();
        _bottom.Activate();
    }

    public void Deactivate()
    {
        _top.Deactivate();
        _bottom.Deactivate();
    }

    public void Reload() => _top.Reload();
}

/// <summary>Toolbar plus a read-only monospace text area.</summary>
internal sealed class TextView : IView
{
    private readonly Func<Task<string>>? _load;
    private bool _loaded;

    public WrapRow Toolbar { get; } = new();
    public TextBox Output { get; } = new()
    {
        IsReadOnly = true,
        AcceptsReturn = true,
        TextWrapping = TextWrapping.Wrap,
        FontFamily = Ui.Mono,
        FontSize = 12
    };
    public UIElement Root { get; }

    public TextView(Func<Task<string>>? load, string placeholder)
    {
        _load = load;
        Output.Text = L.T(placeholder);
        ScrollViewer.SetVerticalScrollBarVisibility(Output, ScrollBarVisibility.Auto);
        if (load is not null) Toolbar.Children.Add(Ui.Button("Refresh", LoadAsync, "\uE72C"));
        Root = Ui.Rows((Toolbar, 0), (Output, 1));
    }

    public async Task LoadAsync()
    {
        if (_load is null) return;
        _loaded = true;
        Output.Text = L.T("Loading...");
        try { Output.Text = await Task.Run(_load); }
        catch (Exception ex)
        {
            Output.Text = ex.Message;
            Log.Error(ex);
        }
    }

    public void Append(string line)
    {
        Output.Text += line + "\r\n";
        Output.Select(Output.Text.Length, 0);
    }

    public void Activate()
    {
        if (!_loaded) _ = LoadAsync();
    }

    public void Deactivate() { }
    public void Reload() => _ = LoadAsync();
}
