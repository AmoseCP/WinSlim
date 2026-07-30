using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using WinSlim.Core.Utils;

namespace WinSlim.App.Controls;

public sealed record TreeMapItem(string Label, long SizeBytes, object? Tag);

/// <summary>
/// 简化版 Squarified TreeMap：把一组 (名称, 大小) 渲染为面积成比例的矩形，
/// 用于直观展示"空间去哪了"。双击矩形可下钻（通过 ItemActivated 事件）。
/// </summary>
public sealed class TreeMapControl : FrameworkElement
{
    public static readonly DependencyProperty ItemsSourceProperty = DependencyProperty.Register(
        nameof(ItemsSource), typeof(IReadOnlyList<TreeMapItem>), typeof(TreeMapControl),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public IReadOnlyList<TreeMapItem>? ItemsSource
    {
        get => (IReadOnlyList<TreeMapItem>?)GetValue(ItemsSourceProperty);
        set => SetValue(ItemsSourceProperty, value);
    }

    /// <summary>双击某个矩形时触发（Tag 为对应节点）。</summary>
    public event EventHandler<TreeMapItem>? ItemActivated;

    private readonly List<(Rect Rect, TreeMapItem Item)> _layout = new();

    // 与应用主题一致的柔和色板（slate/emerald 系）
    private static readonly Brush[] Palette =
    {
        new SolidColorBrush(Color.FromRgb(0x0E, 0xA5, 0xE9)), // sky
        new SolidColorBrush(Color.FromRgb(0x10, 0xB9, 0x81)), // emerald
        new SolidColorBrush(Color.FromRgb(0xF5, 0x9E, 0x0B)), // amber
        new SolidColorBrush(Color.FromRgb(0x8B, 0x5C, 0xF6)), // violet
        new SolidColorBrush(Color.FromRgb(0xEC, 0x48, 0x99)), // pink
        new SolidColorBrush(Color.FromRgb(0x14, 0xB8, 0xA6)), // teal
        new SolidColorBrush(Color.FromRgb(0x84, 0xCC, 0x16)), // lime
        new SolidColorBrush(Color.FromRgb(0xF9, 0x73, 0x16)), // orange
        new SolidColorBrush(Color.FromRgb(0x64, 0x74, 0x8B)), // slate
        new SolidColorBrush(Color.FromRgb(0x06, 0xB6, 0xD4)), // cyan
    };

    static TreeMapControl()
    {
        foreach (var brush in Palette)
            brush.Freeze();
    }

    public TreeMapControl()
    {
        ClipToBounds = true;
    }

    protected override void OnRender(DrawingContext dc)
    {
        _layout.Clear();
        dc.DrawRectangle(Brushes.Transparent, null, new Rect(RenderSize)); // 命中测试需要背景

        var items = ItemsSource?.Where(i => i.SizeBytes > 0)
            .OrderByDescending(i => i.SizeBytes).ToList();
        if (items is null || items.Count == 0 || RenderSize.Width < 4 || RenderSize.Height < 4)
            return;

        LayoutStrip(items, 0, new Rect(RenderSize));

        int colorIndex = 0;
        var pen = new Pen(new SolidColorBrush(Color.FromRgb(0xFF, 0xFF, 0xFF)), 2);
        pen.Freeze();
        foreach (var (rect, item) in _layout)
        {
            dc.DrawRoundedRectangle(Palette[colorIndex++ % Palette.Length], pen, rect, 3, 3);
            if (rect.Width > 50 && rect.Height > 28)
            {
                DrawLabel(dc, item.Label, rect, bold: true, yOffset: 4);
                DrawLabel(dc, ByteFormatter.Format(item.SizeBytes), rect, bold: false, yOffset: 20);
            }
        }
    }

    /// <summary>递归条带布局：每次沿较长边切一条，放入若干项使纵横比尽量接近 1。</summary>
    private void LayoutStrip(List<TreeMapItem> items, int start, Rect area)
    {
        if (start >= items.Count || area.Width < 1 || area.Height < 1)
            return;

        double totalSize = items.Skip(start).Sum(i => (double)i.SizeBytes);
        if (totalSize <= 0)
            return;

        bool horizontal = area.Width >= area.Height;
        double shortSide = horizontal ? area.Height : area.Width;
        double areaTotal = area.Width * area.Height;

        // 贪心选条带内项数：加入下一项后最差纵横比变差就停
        int count = 1;
        double best = double.MaxValue;
        for (int n = 1; start + n <= items.Count; n++)
        {
            double stripSize = items.Skip(start).Take(n).Sum(i => (double)i.SizeBytes);
            double stripThickness = areaTotal * (stripSize / totalSize) / shortSide;
            double worst = 0;
            foreach (var item in items.Skip(start).Take(n))
            {
                double length = shortSide * (item.SizeBytes / stripSize);
                if (length < 0.5 || stripThickness < 0.5) { worst = double.MaxValue; break; }
                double ratio = Math.Max(stripThickness / length, length / stripThickness);
                worst = Math.Max(worst, ratio);
            }
            if (worst <= best) { best = worst; count = n; }
            else break;
        }

        double selectedSize = items.Skip(start).Take(count).Sum(i => (double)i.SizeBytes);
        double thickness = areaTotal * (selectedSize / totalSize) / shortSide;
        double offset = 0;
        for (int i = start; i < start + count; i++)
        {
            double length = shortSide * (items[i].SizeBytes / selectedSize);
            var rect = horizontal
                ? new Rect(area.X, area.Y + offset, thickness, length)
                : new Rect(area.X + offset, area.Y, length, thickness);
            offset += length;
            _layout.Add((rect, items[i]));
        }

        var remaining = horizontal
            ? new Rect(area.X + thickness, area.Y, Math.Max(0, area.Width - thickness), area.Height)
            : new Rect(area.X, area.Y + thickness, area.Width, Math.Max(0, area.Height - thickness));
        LayoutStrip(items, start + count, remaining);
    }

    private void DrawLabel(DrawingContext dc, string text, Rect rect, bool bold, double yOffset)
    {
        var ft = new FormattedText(text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
            new Typeface(new FontFamily("Microsoft YaHei UI"),
                FontStyles.Normal, bold ? FontWeights.SemiBold : FontWeights.Normal, FontStretches.Normal),
            12, Brushes.White, VisualTreeHelper.GetDpi(this).PixelsPerDip)
        {
            MaxTextWidth = Math.Max(1, rect.Width - 10),
            MaxLineCount = 1,
            Trimming = TextTrimming.CharacterEllipsis,
        };
        dc.DrawText(ft, new Point(rect.X + 5, rect.Y + yOffset));
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        if (e.ClickCount != 2)
            return;
        var pos = e.GetPosition(this);
        foreach (var (rect, item) in _layout)
        {
            if (rect.Contains(pos))
            {
                ItemActivated?.Invoke(this, item);
                return;
            }
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var pos = e.GetPosition(this);
        foreach (var (rect, item) in _layout)
        {
            if (rect.Contains(pos))
            {
                ToolTip = $"{item.Label}\n{ByteFormatter.Format(item.SizeBytes)}";
                return;
            }
        }
        ToolTip = null;
    }
}
