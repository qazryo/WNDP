using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;

using WntdcNative;

namespace Wndp;

internal enum ButtonKind { Normal, Primary, Danger }

internal static class Ui
{
    public static readonly FontFamily Mono = new("Cascadia Mono, Consolas");

    public static SolidColorBrush Brush(string key) => (SolidColorBrush)Application.Current.Resources[key];
    public static SolidColorBrush Accent => Brush("WndpAccent");
    public static SolidColorBrush Foreground => Brush("WndpText");
    public static SolidColorBrush Muted => Brush("WndpMuted");
    public static SolidColorBrush Good => Brush("WndpGood");
    public static SolidColorBrush Warn => Brush("WndpWarn");
    public static SolidColorBrush Bad => Brush("WndpBad");
    public static SolidColorBrush Load(double pct) => pct >= 85 ? Bad : pct >= 65 ? Warn : Accent;

    public static TextBlock Text(string text, double size = 13, Brush? brush = null, bool bold = false) => new()
    {
        Text = text,
        FontSize = size,
        Foreground = brush ?? Foreground,
        FontWeight = bold ? Microsoft.UI.Text.FontWeights.SemiBold : Microsoft.UI.Text.FontWeights.Normal,
        TextTrimming = TextTrimming.CharacterEllipsis
    };

    public static Button Button(string label, Func<Task> click, string? glyph = null, ButtonKind kind = ButtonKind.Normal)
    {
        label = L.T(label);
        var content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        if (glyph is not null) content.Children.Add(new FontIcon { Glyph = glyph, FontSize = 13 });
        content.Children.Add(new TextBlock { Text = label, FontSize = 13 });
        var button = new Button { Content = content };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(button, label);
        if (kind == ButtonKind.Primary) button.Style = (Style)Application.Current.Resources["AccentButtonStyle"];
        if (kind == ButtonKind.Danger) button.Foreground = Bad;
        button.Click += async (_, _) =>
        {
            try { await click(); }
            catch (Exception ex) { Log.Error(ex); }
        };
        return button;
    }

    public static Border Card(UIElement child, string? title = null, double padding = 14)
    {
        if (title is not null)
        {
            var stack = new StackPanel { Spacing = 8 };
            stack.Children.Add(Text(L.T(title), 13, Accent, bold: true));
            stack.Children.Add(child);
            child = stack;
        }
        return new Border
        {
            Background = Brush("WndpCard"),
            BorderBrush = Brush("WndpLine"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(padding),
            Child = child
        };
    }

    /// <summary>A grid whose rows size as given: 0 means auto, anything else is a star weight.</summary>
    public static Grid Rows(params (UIElement Element, double Star)[] rows)
    {
        var grid = new Grid { RowSpacing = 10 };
        for (var i = 0; i < rows.Length; i++)
        {
            var (element, star) = rows[i];
            grid.RowDefinitions.Add(new RowDefinition { Height = star == 0 ? GridLength.Auto : new GridLength(star, GridUnitType.Star) });
            Grid.SetRow((FrameworkElement)element, i);
            grid.Children.Add(element);
        }
        return grid;
    }
}

internal sealed class KeyValueList : StackPanel
{
    private readonly Dictionary<string, TextBlock> _values = new();

    public KeyValueList() => Spacing = 5;

    public void Set(string label, string? value, Brush? brush = null)
    {
        var text = L.T(string.IsNullOrWhiteSpace(value) ? "N/A" : value);
        if (!_values.TryGetValue(label, out var block))
        {
            var row = new Grid { ColumnSpacing = 10 };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(126) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var name = Ui.Text(L.T(label), 12, Ui.Muted);
            ToolTipService.SetToolTip(name, L.T(label));
            row.Children.Add(name);
            block = Ui.Text(text, 12);
            block.FontFamily = Ui.Mono;
            block.TextWrapping = TextWrapping.Wrap;
            block.IsTextSelectionEnabled = true;
            Grid.SetColumn(block, 1);
            row.Children.Add(block);
            Children.Add(row);
            _values[label] = block;
        }
        block.Text = text;
        block.Foreground = brush ?? Ui.Foreground;
    }
}

internal sealed class Sparkline : Grid
{
    private readonly Polyline _line = new() { StrokeThickness = 2, StrokeLineJoin = PenLineJoin.Round };
    private double[] _values = [];
    private double _fill;

    /// <summary>Fixed upper bound, or 0 to scale to the largest sample.</summary>
    public double Maximum { get; init; } = 100;

    public Sparkline()
    {
        Height = 42;
        _line.Stroke = Ui.Accent;
        Children.Add(_line);
        SizeChanged += (_, _) => Redraw();
    }

    /// <summary>Draws the values, right-aligned over the part of the time window they cover.</summary>
    public void Set(double[] values, double fill)
    {
        _values = values;
        _fill = Math.Clamp(fill, 0, 1);
        Redraw();
    }

    private void Redraw()
    {
        if (ActualWidth <= 0) return;
        var max = Maximum > 0 ? Maximum : Math.Max(1, _values.DefaultIfEmpty(0).Max());
        var width = ActualWidth * _fill;
        var step = _values.Length > 1 ? width / (_values.Length - 1) : 0;
        var x = ActualWidth - width;
        var points = new PointCollection();
        foreach (var value in _values)
        {
            points.Add(new Point(x, Height - 2 - Math.Clamp(value / max, 0, 1) * (Height - 4)));
            x += step;
        }
        _line.Points = points;
    }
}
internal sealed partial class WrapRow : Panel
{
    private const double Gap = 8;

    protected override Size MeasureOverride(Size available) => Layout(available.Width, false);
    protected override Size ArrangeOverride(Size final)
    {
        Layout(final.Width, true);
        return final;
    }

    private Size Layout(double width, bool arrange)
    {
        double x = 0, y = 0, rowHeight = 0, widest = 0;
        foreach (var child in Children)
        {
            if (!arrange) child.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            var size = child.DesiredSize;
            if (size.Width == 0) continue;
            if (x > 0 && x + size.Width > width)
            {
                y += rowHeight + Gap;
                x = rowHeight = 0;
            }
            if (arrange) child.Arrange(new Rect(x, y, size.Width, size.Height));
            x += size.Width + Gap;
            rowHeight = Math.Max(rowHeight, size.Height);
            widest = Math.Max(widest, x - Gap);
        }
        return new Size(widest, y + rowHeight);
    }
}

/// <summary>Places each child in the currently shortest column; the column count follows the width.</summary>
internal sealed partial class CardColumns : Panel
{
    private const double Gap = 10;

    public double MinColumnWidth { get; init; } = 360;

    protected override Size MeasureOverride(Size available) => Layout(available.Width, false);
    protected override Size ArrangeOverride(Size final)
    {
        Layout(final.Width, true);
        return final;
    }

    private Size Layout(double width, bool arrange)
    {
        if (double.IsInfinity(width)) width = MinColumnWidth;
        var count = Math.Max(1, (int)((width + Gap) / (MinColumnWidth + Gap)));
        var column = Math.Max(0, (width - Gap * (count - 1)) / count);
        var heights = new double[count];
        foreach (var child in Children)
        {
            if (!arrange) child.Measure(new Size(column, double.PositiveInfinity));
            var i = Array.IndexOf(heights, heights.Min());
            if (arrange) child.Arrange(new Rect(i * (column + Gap), heights[i], column, child.DesiredSize.Height));
            heights[i] += child.DesiredSize.Height + Gap;
        }
        return new Size(width, Math.Max(0, heights.Max() - Gap));
    }
}
