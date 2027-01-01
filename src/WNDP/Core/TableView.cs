using System.Collections.ObjectModel;
using System.Globalization;
using System.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Markup;

using WntdcNative;

namespace Wndp;

internal sealed record Col<T>(string Header, Func<T, object?> Value, double Width = 0, bool Translate = false)
{
    public string Text(T row) => Value(row) switch
    {
        null => "",
        bool b => L.T(b ? "Yes" : "No"),
        double d => d.ToString("0.##", CultureInfo.CurrentCulture),
        var v => Translate ? L.T(v.ToString() ?? "") : v.ToString() ?? ""
    };
}

/// <summary>Virtualized, sortable, filterable table with loading, empty and error states.</summary>
internal sealed class TableView<T> : IView where T : class
{
    private const double StarMinWidth = 260;

    private readonly Col<T>[] _columns;
    private readonly ObservableCollection<object> _visible = new();
    private readonly ListView _list = new() { SelectionMode = ListViewSelectionMode.Single };
    private readonly Grid _header = new() { ColumnSpacing = 8, Padding = new Thickness(10, 0, 10, 0) };
    private readonly TextBox _search = new() { PlaceholderText = L.T("Search (Ctrl+F)"), Width = 260 };
    private readonly ComboBox _filter = new() { MinWidth = 170, Visibility = Visibility.Collapsed };
    private readonly ProgressRing _ring = new() { IsActive = false, Width = 36, Height = 36 };
    private readonly TextBlock _empty = Ui.Text("", 13, Ui.Muted);
    private readonly TextBlock _count = Ui.Text("", 12, Ui.Muted);
    private readonly InfoBar _error = new() { Severity = InfoBarSeverity.Error, IsClosable = true, Title = L.T("Could not load data") };
    private readonly List<(string Label, Func<IReadOnlyList<T>, Task> Run)> _menu = new();

    private List<T> _all = new();
    private (string Label, Func<T, bool> Match)[] _filters = [];
    private int _sortColumn = -1;
    private bool _sortDescending;
    private bool _loaded;
    private bool _updating;
    private int _generation;
    private Poller? _poller;

    public Func<IReadOnlyList<T>>? Loader { get; set; }
    public Func<T, string>? Search { get; init; }
    public Func<T, object>? Key { get; init; }
    public Func<T, (string Title, string Body)>? Detail { get; init; }
    public Func<IReadOnlyList<T>, string>? Summary { get; init; }
    public string EmptyText { get; set; } = "Nothing to show.";
    public event Action<T?>? SelectionChanged;

    public WrapRow Toolbar { get; } = new();
    public UIElement Root { get; }
    public IReadOnlyList<T> Items => _all;
    public IReadOnlyList<T> Selected => _list.SelectedItems.Cast<T>().ToList();

    public bool MultiSelect
    {
        init
        {
            if (!value) return;
            _list.SelectionMode = ListViewSelectionMode.Multiple;
            _header.Padding = new Thickness(50, 0, 10, 0);
        }
    }

    public (string Label, Func<T, bool> Match)[] Filters
    {
        init
        {
            _filters = value;
            foreach (var (label, _) in value) _filter.Items.Add(L.T(label));
            _filter.SelectedIndex = 0;
            _filter.Visibility = Visibility.Visible;
        }
    }

    public double RefreshSeconds
    {
        init => _poller = new Poller(value, () => LoadAsync(quiet: true));
    }

    public TableView(Func<IReadOnlyList<T>>? loader, params Col<T>[] columns)
    {
        Loader = loader;
        _columns = columns;

        for (var i = 0; i < columns.Length; i++)
        {
            _header.ColumnDefinitions.Add(Definition(columns[i]));
            var index = i;
            var button = new HyperlinkButton
            {
                Content = Ui.Text(L.T(columns[i].Header), 12, Ui.Muted, bold: true),
                Padding = new Thickness(0, 6, 0, 6),
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Left
            };
            button.Click += (_, _) => SortBy(index);
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(button, L.T(columns[i].Header));
            Grid.SetColumn(button, i);
            _header.Children.Add(button);
        }

        _list.ItemTemplate = (DataTemplate)XamlReader.Load(
            "<DataTemplate xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\"><Grid ColumnSpacing=\"8\" Padding=\"10,0\" Background=\"Transparent\"/></DataTemplate>");
        var containerStyle = new Style(typeof(ListViewItem)) { BasedOn = (Style)Application.Current.Resources["DefaultListViewItemStyle"] };
        containerStyle.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(0)));
        containerStyle.Setters.Add(new Setter(FrameworkElement.MinHeightProperty, 32d));
        containerStyle.Setters.Add(new Setter(Control.HorizontalContentAlignmentProperty, HorizontalAlignment.Stretch));
        _list.ItemContainerStyle = containerStyle;
        _list.ItemsSource = _visible;
        _list.ContainerContentChanging += Render;
        _list.SelectionChanged += (_, _) =>
        {
            if (!_updating) SelectionChanged?.Invoke(_list.SelectedItem as T);
        };
        _list.DoubleTapped += async (_, e) =>
        {
            if (Detail is null || (e.OriginalSource as FrameworkElement)?.DataContext is not T row) return;
            var (title, body) = Detail(row);
            await Host.DetailAsync(title, body);
        };
        _list.RightTapped += ShowMenu;

        _search.TextChanged += (_, _) => Apply();
        _filter.SelectionChanged += (_, _) => Apply();

        Toolbar.Children.Add(_search);
        Toolbar.Children.Add(_filter);

        var table = Ui.Rows((_header, 0), (_list, 1));
        table.RowSpacing = 0;
        var scroller = new ScrollViewer
        {
            Content = table,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollMode = ScrollMode.Auto,
            VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
            VerticalScrollMode = ScrollMode.Disabled
        };
        var minWidth = columns.Sum(c => c.Width > 0 ? c.Width + 8 : StarMinWidth) + 20;
        scroller.SizeChanged += (_, e) =>
        {
            table.Width = Math.Max(minWidth, e.NewSize.Width);
            table.Height = e.NewSize.Height;
        };

        var body = new Grid();
        body.Children.Add(scroller);
        _empty.HorizontalAlignment = _ring.HorizontalAlignment = HorizontalAlignment.Center;
        _empty.VerticalAlignment = _ring.VerticalAlignment = VerticalAlignment.Center;
        body.Children.Add(_empty);
        body.Children.Add(_ring);

        Root = Ui.Rows((Toolbar, 0), (_error, 0), (Ui.Card(body, padding: 6), 1), (_count, 0));
        _error.IsOpen = false;
        ((FrameworkElement)Root).Loaded += (_, _) =>
        {
            if (!_loaded) _empty.Text = L.T(EmptyText);
        };
    }

    private static ColumnDefinition Definition(Col<T> column) => new()
    {
        Width = column.Width > 0 ? new GridLength(column.Width) : new GridLength(1, GridUnitType.Star)
    };

    private void Render(ListViewBase sender, ContainerContentChangingEventArgs args)
    {
        if (args.ItemContainer.ContentTemplateRoot is not Grid grid || args.Item is not T row) return;
        if (grid.ColumnDefinitions.Count == 0)
        {
            for (var i = 0; i < _columns.Length; i++)
            {
                grid.ColumnDefinitions.Add(Definition(_columns[i]));
                var cell = Ui.Text("", 12);
                cell.VerticalAlignment = VerticalAlignment.Center;
                Grid.SetColumn(cell, i);
                grid.Children.Add(cell);
            }
        }
        for (var i = 0; i < _columns.Length; i++)
        {
            var cell = (TextBlock)grid.Children[i];
            var text = _columns[i].Text(row).ReplaceLineEndings(" ");
            cell.Text = text;
            ToolTipService.SetToolTip(cell, text.Length > 24 ? text : null);
        }
        args.Handled = true;
    }

    /// <summary>Adds a toolbar button; actions that need a selection also appear in the row menu.</summary>
    public TableView<T> Action(string label, Func<IReadOnlyList<T>, Task> run, string? glyph = null,
        ButtonKind kind = ButtonKind.Normal, bool needsSelection = true)
    {
        Toolbar.Children.Add(Ui.Button(label, async () =>
        {
            var rows = Selected;
            if (needsSelection && rows.Count == 0)
            {
                Host.Status(L.F("Select a row first to use \"{0}\".", L.T(label)));
                return;
            }
            await run(rows);
        }, glyph, kind));
        if (needsSelection) _menu.Add((label, run));
        return this;
    }

    public TableView<T> WithRefresh(bool export = true)
    {
        Toolbar.Children.Add(Ui.Button("Refresh", () => LoadAsync(), "\uE72C"));
        if (export) Toolbar.Children.Add(Ui.Button("Export CSV", ExportAsync, "\uEDE1"));
        return this;
    }

    public void FocusSearch() => _search.Focus(FocusState.Keyboard);

    public async Task LoadAsync(bool quiet = false)
    {
        if (Loader is null) return;
        _loaded = true;
        var generation = ++_generation;
        var loader = Loader;
        if (!quiet)
        {
            _ring.IsActive = true;
            _empty.Text = _all.Count == 0 ? "\n\n\n" + L.T("Loading...") : "";
        }
        try
        {
            var rows = await Task.Run(() => loader().ToList());
            if (generation != _generation) return;
            _all = rows;
            _error.IsOpen = false;
            Apply();
        }
        catch (Exception ex)
        {
            if (generation != _generation) return;
            _error.Message = ex.Message;
            _error.IsOpen = true;
            Log.Error(ex);
        }
        finally
        {
            if (generation == _generation) _ring.IsActive = false;
        }
    }

    private void SortBy(int column)
    {
        _sortDescending = _sortColumn == column && !_sortDescending;
        _sortColumn = column;
        for (var i = 0; i < _columns.Length; i++)
        {
            var arrow = i != column ? "" : _sortDescending ? "  \u25BC" : "  \u25B2";
            ((TextBlock)((HyperlinkButton)_header.Children[i]).Content).Text = L.T(_columns[i].Header) + arrow;
        }
        Apply();
    }

    private void Apply()
    {
        IEnumerable<T> rows = _all;
        var query = _search.Text.Trim();
        if (query.Length > 0)
        {
            var haystack = Search ?? (row => string.Join(' ', _columns.Select(c => c.Text(row))));
            rows = rows.Where(r => haystack(r).Contains(query, StringComparison.OrdinalIgnoreCase));
        }
        if (_filter.SelectedIndex >= 0 && _filter.SelectedIndex < _filters.Length)
            rows = rows.Where(_filters[_filter.SelectedIndex].Match);
        if (_sortColumn >= 0)
        {
            var value = _columns[_sortColumn].Value;
            rows = _sortDescending ? rows.OrderByDescending(value, Comparer<object?>.Default) : rows.OrderBy(value, Comparer<object?>.Default);
        }

        var next = rows.ToList();
        var key = Key ?? (row => row);
        var selectedKeys = Selected.Select(key).ToHashSet();

        // Replacing in place keeps the scroll position during live refresh.
        _updating = true;
        for (var i = 0; i < next.Count; i++)
        {
            if (i < _visible.Count) _visible[i] = next[i];
            else _visible.Add(next[i]);
        }
        while (_visible.Count > next.Count) _visible.RemoveAt(_visible.Count - 1);
        if (selectedKeys.Count > 0)
        {
            foreach (var row in next.Where(r => selectedKeys.Contains(key(r))))
            {
                if (_list.SelectionMode == ListViewSelectionMode.Single) _list.SelectedItem = row;
                else _list.SelectedItems.Add(row);
            }
        }
        _updating = false;

        _empty.Text = next.Count > 0 ? "" : L.T(_all.Count == 0 ? EmptyText : "No rows match the search or filter.");
        var count = next.Count == _all.Count ? L.F("{0} rows", _all.Count) : L.F("{0} of {1} rows", next.Count, _all.Count);
        _count.Text = Summary is null ? count : $"{count}  \u00B7  {Summary(_all)}";
    }

    public void SelectAll(bool selected)
    {
        if (selected) _list.SelectAll();
        else _list.SelectedItems.Clear();
    }

    private void ShowMenu(object sender, Microsoft.UI.Xaml.Input.RightTappedRoutedEventArgs e)
    {
        if ((e.OriginalSource as FrameworkElement)?.DataContext is not T row) return;
        if (_list.SelectionMode == ListViewSelectionMode.Single) _list.SelectedItem = row;
        var flyout = new MenuFlyout();
        foreach (var (label, run) in _menu)
        {
            var item = new MenuFlyoutItem { Text = L.T(label) };
            item.Click += async (_, _) =>
            {
                try { await run(_list.SelectionMode == ListViewSelectionMode.Single ? [row] : Selected); }
                catch (Exception ex) { Log.Error(ex); }
            };
            flyout.Items.Add(item);
        }
        var copy = new MenuFlyoutItem { Text = L.T("Copy row") };
        copy.Click += (_, _) => Host.Copy(string.Join(Environment.NewLine, _columns.Select(c => $"{L.T(c.Header)}: {c.Text(row)}")), "Row copied.");
        flyout.Items.Add(copy);
        flyout.ShowAt(_list, new FlyoutShowOptions { Position = e.GetPosition(_list) });
    }

    private async Task ExportAsync()
    {
        var path = await Host.PickSaveAsync($"WNDP_{DateTime.Now:yyyyMMdd_HHmmss}", (L.T("CSV file"), ".csv"));
        if (path is null) return;

        // A leading = + - @ would be run as a formula by spreadsheet apps.
        static string Escape(string value)
        {
            if (value.Length > 0 && "=+-@\t\r".Contains(value[0])) value = "'" + value;
            return "\"" + value.Replace("\"", "\"\"") + "\"";
        }

        var csv = new StringBuilder();
        csv.AppendLine(string.Join(',', _columns.Select(c => Escape(L.T(c.Header)))));
        foreach (var row in _visible.Cast<T>()) csv.AppendLine(string.Join(',', _columns.Select(c => Escape(c.Text(row)))));
        await File.WriteAllTextAsync(path, csv.ToString(), new UTF8Encoding(true));
        Host.Status(L.F("Exported {0} rows to {1}", _visible.Count, path));
    }

    public void Activate()
    {
        if (_poller is not null) _poller.Start();
        else if (!_loaded) _ = LoadAsync();
    }

    public void Deactivate() => _poller?.Stop();
    public void Reload() => _ = LoadAsync();
}
