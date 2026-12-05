using System.Drawing.Drawing2D;

namespace MWH.KeyPressCounter.Ui;

/// <summary>
/// Base class for custom-painted controls. Fonts are derived from the control's
/// <see cref="Control.Font"/>, which Windows Forms rescales on DPI changes, and are
/// cached until the font changes.
/// </summary>
internal abstract class BrandControl : Control
{
    private readonly Dictionary<(float Scale, FontStyle Style, string Family), Font> fonts = [];

    protected BrandControl()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
    }

    protected Font ScaledFont(float scale, FontStyle style = FontStyle.Regular, string? family = null)
    {
        family ??= Font.FontFamily.Name;
        if (!fonts.TryGetValue((scale, style, family), out Font? font))
        {
            font = new Font(family, Font.SizeInPoints * scale, style, GraphicsUnit.Point);
            fonts[(scale, style, family)] = font;
        }
        return font;
    }

    protected int Px(int logical) => LogicalToDeviceUnits(logical);

    protected override void OnFontChanged(EventArgs e)
    {
        ClearFonts();
        base.OnFontChanged(e);
        Invalidate();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) ClearFonts();
        base.Dispose(disposing);
    }

    private void ClearFonts()
    {
        foreach (Font font in fonts.Values) font.Dispose();
        fonts.Clear();
    }

    internal static GraphicsPath RoundedRect(RectangleF bounds, float radius)
    {
        var path = new GraphicsPath();
        float d = Math.Min(radius * 2, Math.Min(bounds.Width, bounds.Height));
        if (d <= 0)
        {
            path.AddRectangle(bounds);
            return path;
        }
        path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
        path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
        path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
        path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }
}

/// <summary>
/// Draws the KeyPressCounter spark mark: a rust tile with a white spark.
/// </summary>
internal static class SparkMark
{
    private static readonly PointF[] Bolt =
    [
        new(0.58f, 0.13f), new(0.29f, 0.56f), new(0.47f, 0.56f),
        new(0.41f, 0.87f), new(0.71f, 0.44f), new(0.53f, 0.44f)
    ];

    internal static void Draw(Graphics g, RectangleF bounds)
    {
        SmoothingMode previous = g.SmoothingMode;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        using (GraphicsPath tile = BrandControl.RoundedRect(bounds, bounds.Width * 0.24f))
        using (var fill = new SolidBrush(BrandTheme.Spark))
        {
            g.FillPath(fill, tile);
        }

        var points = new PointF[Bolt.Length];
        for (int i = 0; i < Bolt.Length; i++)
        {
            points[i] = new PointF(bounds.X + Bolt[i].X * bounds.Width, bounds.Y + Bolt[i].Y * bounds.Height);
        }
        using (var boltBrush = new SolidBrush(BrandTheme.HighContrast ? SystemColors.HighlightText : Color.White))
        {
            g.FillPolygon(boltBrush, points);
        }

        g.SmoothingMode = previous;
    }

    internal static Bitmap CreateBitmap(int size)
    {
        var bitmap = new Bitmap(size, size);
        using Graphics g = Graphics.FromImage(bitmap);
        g.Clear(Color.Transparent);
        Draw(g, new RectangleF(0, 0, size, size));
        return bitmap;
    }
}

/// <summary>
/// Shows the spark mark at any size, for example on the About page.
/// </summary>
internal sealed class SparkMarkView : BrandControl
{
    internal SparkMarkView()
    {
        AccessibleRole = AccessibleRole.Graphic;
        AccessibleName = $"{BrandTheme.BrandName} mark";
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(BackColor);
        int size = Math.Min(Width, Height);
        SparkMark.Draw(e.Graphics, new RectangleF((Width - size) / 2f, (Height - size) / 2f, size - 1, size - 1));
    }
}

/// <summary>
/// Branded header band with the spark mark, product lockup and a live status pill.
/// </summary>
internal sealed class BrandHeader : BrandControl
{
    private string statusText = "Starting";
    private bool statusActive;
    private string detailText = string.Empty;

    internal BrandHeader()
    {
        Dock = DockStyle.Top;
        Height = 72;
        AccessibleRole = AccessibleRole.TitleBar;
        AccessibleName = $"{BrandTheme.ProductName} by {BrandTheme.BrandName}";
    }

    internal void SetStatus(string text, bool active, string detail)
    {
        if (text == statusText && active == statusActive && detail == detailText) return;
        statusText = text;
        statusActive = active;
        detailText = detail;
        AccessibleDescription = $"{text}. {detail}";
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(BrandTheme.Ink);

        int pad = Px(20);
        int markSize = Px(40);
        var mark = new Rectangle(pad, (Height - markSize) / 2, markSize, markSize);
        SparkMark.Draw(g, mark);

        Font titleFont = ScaledFont(1.6f, FontStyle.Bold);
        Font subFont = ScaledFont(0.95f);
        int textX = mark.Right + Px(14);
        Size titleSize = TextRenderer.MeasureText(g, BrandTheme.ProductName, titleFont, Size.Empty, TextFormatFlags.NoPadding);
        Size subSize = TextRenderer.MeasureText(g, "Ag", subFont, Size.Empty, TextFormatFlags.NoPadding);
        int blockHeight = titleSize.Height + Px(2) + subSize.Height;
        int titleY = (Height - blockHeight) / 2;

        TextRenderer.DrawText(g, BrandTheme.ProductName, titleFont, new Point(textX, titleY), BrandTheme.ChromeText, TextFormatFlags.NoPadding);

        // "Make Bold Spark" in brand color, then "by Make Bold Solutions" muted.
        int subY = titleY + titleSize.Height + Px(2);
        Font brandFont = ScaledFont(0.95f, FontStyle.Bold);
        TextRenderer.DrawText(g, BrandTheme.BrandName, brandFont, new Point(textX, subY), BrandTheme.SparkBright, TextFormatFlags.NoPadding);
        int brandWidth = TextRenderer.MeasureText(g, BrandTheme.BrandName, brandFont, Size.Empty, TextFormatFlags.NoPadding).Width;
        TextRenderer.DrawText(g, $"  ·  by {BrandTheme.CompanyName}", subFont, new Point(textX + brandWidth, subY), BrandTheme.ChromeMuted, TextFormatFlags.NoPadding);

        DrawStatusPill(g, pad);

        // Brand accent rule along the bottom edge.
        int rule = Math.Max(2, Px(3));
        using var ruleBrush = new LinearGradientBrush(new Rectangle(0, Height - rule, Math.Max(1, Width), rule),
            BrandTheme.Spark, BrandTheme.SparkBright, LinearGradientMode.Horizontal);
        g.FillRectangle(ruleBrush, 0, Height - rule, Width, rule);
    }

    private void DrawStatusPill(Graphics g, int rightPad)
    {
        Font pillFont = ScaledFont(0.95f, FontStyle.Bold);
        Font detailFont = ScaledFont(0.85f);
        Size textSize = TextRenderer.MeasureText(g, statusText, pillFont, Size.Empty, TextFormatFlags.NoPadding);
        int dot = Px(8);
        int pillHeight = textSize.Height + Px(10);
        int pillWidth = textSize.Width + dot + Px(30);
        int detailWidth = string.IsNullOrEmpty(detailText) ? 0
            : TextRenderer.MeasureText(g, detailText, detailFont, Size.Empty, TextFormatFlags.NoPadding).Width;

        int pillX = Width - rightPad - pillWidth;
        int pillY = (Height - pillHeight) / 2;
        if (pillX < Px(360)) return; // Not enough room; the lockup takes priority.

        var pill = new RectangleF(pillX, pillY, pillWidth, pillHeight);
        using (GraphicsPath path = RoundedRect(pill, pillHeight / 2f))
        using (var fill = new SolidBrush(BrandTheme.ChromeHover))
        {
            g.FillPath(fill, path);
        }

        Color dotColor = statusActive ? BrandTheme.SparkBright : BrandTheme.ChromeMuted;
        using (var dotBrush = new SolidBrush(dotColor))
        {
            g.FillEllipse(dotBrush, pillX + Px(12), pillY + (pillHeight - dot) / 2f, dot, dot);
        }
        TextRenderer.DrawText(g, statusText, pillFont, new Point(pillX + Px(12) + dot + Px(8), pillY + Px(5)),
            BrandTheme.ChromeText, TextFormatFlags.NoPadding);

        if (detailWidth > 0 && pillX - detailWidth - Px(14) > Px(380))
        {
            Size detailSize = TextRenderer.MeasureText(g, detailText, detailFont, Size.Empty, TextFormatFlags.NoPadding);
            TextRenderer.DrawText(g, detailText, detailFont,
                new Point(pillX - detailWidth - Px(14), (Height - detailSize.Height) / 2), BrandTheme.ChromeMuted, TextFormatFlags.NoPadding);
        }
    }
}

/// <summary>
/// Sidebar navigation button with an icon glyph and a selected indicator.
/// </summary>
internal sealed class NavButton : Button
{
    private const string GlyphFamily = "Segoe MDL2 Assets";
    private Font? glyphFont;
    private bool hovering;
    private bool selected;

    internal NavButton(string text, string glyph)
    {
        Text = text;
        Glyph = glyph;
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        Dock = DockStyle.Top;
        Height = 44;
        Cursor = Cursors.Hand;
        AccessibleRole = AccessibleRole.PageTab;
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
    }

    internal string Glyph { get; }

    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    internal bool Selected
    {
        get => selected;
        set
        {
            if (selected == value) return;
            selected = value;
            AccessibleDescription = value ? "Selected" : null;
            Invalidate();
        }
    }

    protected override void OnMouseEnter(EventArgs e) { hovering = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hovering = false; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnFontChanged(EventArgs e)
    {
        glyphFont?.Dispose();
        glyphFont = null;
        base.OnFontChanged(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        Color back = selected ? BrandTheme.ChromeSelected : hovering ? BrandTheme.ChromeHover : BrandTheme.Chrome;
        using (var backBrush = new SolidBrush(back))
        {
            g.FillRectangle(backBrush, ClientRectangle);
        }

        if (selected)
        {
            using var bar = new SolidBrush(BrandTheme.SparkBright);
            g.FillRectangle(bar, 0, LogicalToDeviceUnits(8), LogicalToDeviceUnits(4), Height - LogicalToDeviceUnits(16));
        }

        glyphFont ??= new Font(GlyphFamily, Font.SizeInPoints * 1.25f, FontStyle.Regular, GraphicsUnit.Point);
        Color fore = selected ? BrandTheme.ChromeText : BrandTheme.ChromeMuted;
        if (BrandTheme.HighContrast && (selected || hovering)) fore = SystemColors.HighlightText;

        int glyphLeft = LogicalToDeviceUnits(20);
        int glyphWidth = LogicalToDeviceUnits(24);
        var glyphRect = new Rectangle(glyphLeft, 0, glyphWidth, Height);
        TextRenderer.DrawText(g, Glyph, glyphFont, glyphRect, selected ? BrandTheme.SparkBright : fore,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

        var textRect = new Rectangle(glyphRect.Right + LogicalToDeviceUnits(12), 0, Width - glyphRect.Right, Height);
        using Font textFont = new(Font, selected ? FontStyle.Bold : FontStyle.Regular);
        TextRenderer.DrawText(g, Text, textFont, textRect, fore,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);

        if (Focused && ShowFocusCues)
        {
            Rectangle focus = ClientRectangle;
            focus.Inflate(-LogicalToDeviceUnits(4), -LogicalToDeviceUnits(4));
            ControlPaint.DrawFocusRectangle(g, focus, fore, back);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) glyphFont?.Dispose();
        base.Dispose(disposing);
    }
}

/// <summary>
/// Rounded white card with an optional small uppercase title.
/// </summary>
internal sealed class CardPanel : Panel
{
    private readonly string? title;
    private Font? titleFont;

    internal CardPanel(string? title = null)
    {
        this.title = title;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        // Children inherit the card color; the corners are painted in the parent's color.
        BackColor = BrandTheme.Card;
        ForeColor = BrandTheme.Text;
        Margin = new Padding(8);
        Padding = new Padding(18, title is null ? 16 : 44, 18, 16);
        if (title is not null) AccessibleName = title;
    }

    protected override void OnFontChanged(EventArgs e)
    {
        titleFont?.Dispose();
        titleFont = null;
        base.OnFontChanged(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Parent?.BackColor ?? BrandTheme.Canvas);

        var bounds = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        float radius = LogicalToDeviceUnits(10);
        using (GraphicsPath path = BrandControl.RoundedRect(bounds, radius))
        using (var fill = new SolidBrush(BackColor))
        using (var border = new Pen(BrandTheme.Border))
        {
            g.FillPath(fill, path);
            g.DrawPath(border, path);
        }

        if (title is not null)
        {
            titleFont ??= new Font(Font.FontFamily, Font.SizeInPoints * 0.85f, FontStyle.Bold, GraphicsUnit.Point);
            TextRenderer.DrawText(g, title.ToUpperInvariant(), titleFont,
                new Point(LogicalToDeviceUnits(18), LogicalToDeviceUnits(16)), BrandTheme.Muted, TextFormatFlags.NoPadding);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) titleFont?.Dispose();
        base.Dispose(disposing);
    }
}

/// <summary>
/// A KPI tile: caption, large value and a detail line, with a brand accent.
/// </summary>
internal sealed class MetricTile : BrandControl
{
    private string value = "—";
    private string detail = string.Empty;

    internal MetricTile(string caption, Color accent, string glyph)
    {
        Caption = caption;
        Accent = accent;
        Glyph = glyph;
        Dock = DockStyle.Fill;
        Margin = new Padding(8);
        MinimumSize = new Size(150, 104);
        AccessibleRole = AccessibleRole.StaticText;
        AccessibleName = caption;
    }

    internal string Caption { get; }
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    internal Color Accent { get; set; }
    internal string Glyph { get; }

    internal void SetValue(string newValue, string newDetail = "")
    {
        if (newValue == value && newDetail == detail) return;
        value = newValue;
        detail = newDetail;
        AccessibleName = string.IsNullOrEmpty(newDetail) ? $"{Caption}: {newValue}" : $"{Caption}: {newValue}, {newDetail}";
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Parent?.BackColor ?? BrandTheme.Canvas);

        var bounds = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        using (GraphicsPath path = RoundedRect(bounds, Px(10)))
        using (var fill = new SolidBrush(BrandTheme.Card))
        using (var border = new Pen(BrandTheme.Border))
        {
            g.FillPath(fill, path);
            g.DrawPath(border, path);
        }

        int pad = Px(16);
        int badge = Px(28);
        var badgeRect = new RectangleF(Width - pad - badge, pad, badge, badge);
        using (GraphicsPath badgePath = RoundedRect(badgeRect, Px(7)))
        using (var badgeBrush = new SolidBrush(BrandTheme.HighContrast ? SystemColors.Window : Color.FromArgb(28, Accent)))
        {
            g.FillPath(badgeBrush, badgePath);
        }
        TextRenderer.DrawText(g, Glyph, ScaledFont(1.05f, FontStyle.Regular, "Segoe MDL2 Assets"), Rectangle.Round(badgeRect), Accent,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

        Font captionFont = ScaledFont(0.92f, FontStyle.Bold);
        TextRenderer.DrawText(g, Caption, captionFont, new Rectangle(pad, pad, Width - pad * 2 - badge, Px(22)), BrandTheme.Muted,
            TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

        Font valueFont = ScaledFont(2.25f, FontStyle.Bold);
        Size valueSize = TextRenderer.MeasureText(g, value, valueFont, Size.Empty, TextFormatFlags.NoPadding);
        int valueY = pad + Px(24);
        TextRenderer.DrawText(g, value, valueFont, new Rectangle(pad, valueY, Width - pad * 2, valueSize.Height), BrandTheme.Text,
            TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

        if (!string.IsNullOrEmpty(detail))
        {
            TextRenderer.DrawText(g, detail, ScaledFont(0.92f), new Rectangle(pad, valueY + valueSize.Height + Px(4), Width - pad * 2, Px(22)),
                BrandTheme.Muted, TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }

        using var accentPen = new Pen(Accent, Math.Max(2, Px(3)));
        g.DrawLine(accentPen, pad, Height - Px(1) - accentPen.Width / 2, pad + Px(40), Height - Px(1) - accentPen.Width / 2);
    }
}

/// <summary>
/// One line on a <see cref="LiveChart"/>. Holds a bounded history of samples.
/// </summary>
internal sealed class ChartSeries(string name, Color color, int capacity)
{
    private readonly Queue<float> values = new(capacity);

    internal string Name { get; } = name;
    internal Color Color { get; set; } = color;
    internal int Capacity { get; } = capacity;
    internal float Latest { get; private set; }

    internal void Add(float value)
    {
        if (float.IsNaN(value) || float.IsInfinity(value) || value < 0) value = 0;
        values.Enqueue(value);
        while (values.Count > Capacity) values.Dequeue();
        Latest = value;
    }

    internal float[] Snapshot() => [.. values];

    internal void Clear()
    {
        values.Clear();
        Latest = 0;
    }
}

/// <summary>
/// A dark, live line chart with a legend, grid and optional fixed scale.
/// </summary>
internal sealed class LiveChart : BrandControl
{
    private readonly List<ChartSeries> series = [];

    internal LiveChart(string title)
    {
        Title = title;
        Dock = DockStyle.Fill;
        Margin = new Padding(8);
        MinimumSize = new Size(200, 160);
        AccessibleRole = AccessibleRole.Chart;
        AccessibleName = title;
    }

    internal string Title { get; }
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    internal float? FixedMax { get; init; }
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    internal Func<float, string> Format { get; init; } = v => v.ToString("0.#", System.Globalization.CultureInfo.CurrentCulture);
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    internal string Caption { get; init; } = string.Empty;

    internal ChartSeries AddSeries(string name, Color color, int capacity)
    {
        var s = new ChartSeries(name, color, capacity);
        series.Add(s);
        return s;
    }

    internal void Refresh(bool updateAccessibleText)
    {
        if (updateAccessibleText)
        {
            AccessibleDescription = string.Join(", ", series.Select(s => $"{s.Name} {Format(s.Latest)}"));
        }
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Parent?.BackColor ?? BrandTheme.Canvas);

        var bounds = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        using (GraphicsPath path = RoundedRect(bounds, Px(10)))
        using (var fill = new SolidBrush(BrandTheme.Plot))
        {
            g.FillPath(fill, path);
            if (BrandTheme.HighContrast)
            {
                using var border = new Pen(SystemColors.WindowText);
                g.DrawPath(border, path);
            }
        }

        int pad = Px(16);
        Font titleFont = ScaledFont(1.0f, FontStyle.Bold);
        Font smallFont = ScaledFont(0.85f);
        Color titleColor = BrandTheme.HighContrast ? SystemColors.WindowText : Color.FromArgb(0xF2, 0xF0, 0xED);
        TextRenderer.DrawText(g, Title, titleFont, new Point(pad, pad), titleColor, TextFormatFlags.NoPadding);
        Size titleSize = TextRenderer.MeasureText(g, Title, titleFont, Size.Empty, TextFormatFlags.NoPadding);
        int headerBottom = pad + titleSize.Height;
        if (!string.IsNullOrEmpty(Caption))
        {
            TextRenderer.DrawText(g, Caption, smallFont, new Point(pad, headerBottom + Px(2)), BrandTheme.PlotText, TextFormatFlags.NoPadding);
            headerBottom += Px(2) + TextRenderer.MeasureText(g, Caption, smallFont, Size.Empty, TextFormatFlags.NoPadding).Height;
        }

        // The legend sits beside the title when there is room, otherwise on its own line.
        (int legendWidth, int legendHeight) = MeasureLegend(g, smallFont);
        if (Width - pad - legendWidth >= pad + titleSize.Width + Px(24))
        {
            DrawLegend(g, pad, smallFont);
        }
        else
        {
            DrawLegendAt(g, Width - pad, headerBottom + Px(8), smallFont);
            headerBottom += Px(8) + legendHeight;
        }

        float[][] data = series.Select(s => s.Snapshot()).ToArray();
        float max = FixedMax ?? NiceCeiling(data.SelectMany(d => d).DefaultIfEmpty(0).Max() * 1.1f);
        if (max <= 0) max = 1;

        int labelWidth = TextRenderer.MeasureText(g, Format(max), smallFont, Size.Empty, TextFormatFlags.NoPadding).Width + Px(8);
        var plot = new Rectangle(pad + labelWidth, headerBottom + Px(14), Width - pad * 2 - labelWidth, Height - headerBottom - Px(14) - pad);
        if (plot.Width < 20 || plot.Height < 20) return;

        using (var gridPen = new Pen(BrandTheme.PlotGrid) { DashStyle = DashStyle.Dot })
        {
            for (int i = 0; i <= 4; i++)
            {
                float y = plot.Bottom - plot.Height * i / 4f;
                g.DrawLine(gridPen, plot.Left, y, plot.Right, y);
                string label = Format(max * i / 4f);
                Size size = TextRenderer.MeasureText(g, label, smallFont, Size.Empty, TextFormatFlags.NoPadding);
                TextRenderer.DrawText(g, label, smallFont, new Point(plot.Left - size.Width - Px(6), (int)(y - size.Height / 2f)),
                    BrandTheme.PlotText, TextFormatFlags.NoPadding);
            }
        }

        for (int s = 0; s < series.Count; s++)
        {
            DrawSeries(g, plot, data[s], series[s].Capacity, max, series[s].Color);
        }
    }

    private (int Width, int Height) MeasureLegend(Graphics g, Font font)
    {
        int width = 0;
        int height = 0;
        foreach (ChartSeries s in series)
        {
            Size size = TextRenderer.MeasureText(g, $"{s.Name}  {Format(s.Latest)}", font, Size.Empty, TextFormatFlags.NoPadding);
            width += size.Width + Px(10) + Px(6) + Px(18);
            height = Math.Max(height, size.Height);
        }
        return (Math.Max(0, width - Px(18)), height);
    }

    private void DrawLegend(Graphics g, int pad, Font font) => DrawLegendAt(g, Width - pad, pad, font);

    private void DrawLegendAt(Graphics g, int right, int y, Font font)
    {
        int x = right;
        for (int i = series.Count - 1; i >= 0; i--)
        {
            ChartSeries s = series[i];
            string text = $"{s.Name}  {Format(s.Latest)}";
            Size size = TextRenderer.MeasureText(g, text, font, Size.Empty, TextFormatFlags.NoPadding);
            x -= size.Width;
            TextRenderer.DrawText(g, text, font, new Point(x, y), BrandTheme.HighContrast ? SystemColors.WindowText : Color.FromArgb(0xE6, 0xE3, 0xDF), TextFormatFlags.NoPadding);
            int swatch = Px(10);
            x -= swatch + Px(6);
            using (var brush = new SolidBrush(s.Color))
            {
                g.FillEllipse(brush, x, y + (size.Height - swatch) / 2f, swatch, swatch);
            }
            x -= Px(18);
        }
    }

    private static void DrawSeries(Graphics g, Rectangle plot, float[] values, int capacity, float max, Color color)
    {
        if (values.Length < 2) return;
        float step = plot.Width / (float)Math.Max(1, capacity - 1);
        float startX = plot.Right - step * (values.Length - 1);
        var points = new PointF[values.Length];
        for (int i = 0; i < values.Length; i++)
        {
            float v = Math.Min(values[i], max);
            points[i] = new PointF(startX + step * i, plot.Bottom - plot.Height * (v / max));
        }

        if (!BrandTheme.HighContrast)
        {
            using var area = new GraphicsPath();
            area.AddLine(points[0].X, plot.Bottom, points[0].X, points[0].Y);
            area.AddLines(points);
            area.AddLine(points[^1].X, points[^1].Y, points[^1].X, plot.Bottom);
            area.CloseFigure();
            using var areaBrush = new LinearGradientBrush(plot, Color.FromArgb(70, color), Color.FromArgb(0, color), LinearGradientMode.Vertical);
            g.FillPath(areaBrush, area);
        }

        using var pen = new Pen(color, 2f) { LineJoin = LineJoin.Round };
        g.DrawLines(pen, points);
    }

    internal static float NiceCeiling(float value)
    {
        if (value <= 0) return 1;
        double magnitude = Math.Pow(10, Math.Floor(Math.Log10(value)));
        double normalized = value / magnitude;
        double nice = normalized <= 1 ? 1 : normalized <= 2 ? 2 : normalized <= 2.5 ? 2.5 : normalized <= 5 ? 5 : 10;
        return (float)(nice * magnitude);
    }
}

/// <summary>
/// A labeled horizontal usage bar, used for drive space.
/// </summary>
internal sealed class UsageBar : BrandControl
{
    private readonly string label;
    private readonly string valueText;
    private readonly float fraction;

    internal UsageBar(string label, string valueText, float fraction)
    {
        this.label = label;
        this.valueText = valueText;
        this.fraction = Math.Clamp(fraction, 0f, 1f);
        Dock = DockStyle.Top;
        Height = 52;
        AccessibleRole = AccessibleRole.ProgressBar;
        AccessibleName = $"{label}: {valueText}";
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(BrandTheme.Card);

        Font bold = ScaledFont(1.0f, FontStyle.Bold);
        Font regular = ScaledFont(0.92f);
        TextRenderer.DrawText(g, label, bold, new Point(0, Px(4)), BrandTheme.Text, TextFormatFlags.NoPadding);
        Size valueSize = TextRenderer.MeasureText(g, valueText, regular, Size.Empty, TextFormatFlags.NoPadding);
        TextRenderer.DrawText(g, valueText, regular, new Point(Width - valueSize.Width, Px(5)), BrandTheme.Muted, TextFormatFlags.NoPadding);

        int barY = Px(28);
        int barHeight = Px(10);
        var track = new RectangleF(0, barY, Width - 1, barHeight);
        using (GraphicsPath trackPath = RoundedRect(track, barHeight / 2f))
        using (var trackBrush = new SolidBrush(BrandTheme.HighContrast ? SystemColors.Window : BrandTheme.Border))
        {
            g.FillPath(trackBrush, trackPath);
            if (BrandTheme.HighContrast)
            {
                using var pen = new Pen(SystemColors.WindowText);
                g.DrawPath(pen, trackPath);
            }
        }

        if (fraction > 0)
        {
            var fill = new RectangleF(0, barY, Math.Max(barHeight, (Width - 1) * fraction), barHeight);
            using GraphicsPath fillPath = RoundedRect(fill, barHeight / 2f);
            using var fillBrush = new SolidBrush(fraction >= 0.9f ? BrandTheme.Spark : BrandTheme.Mouse);
            g.FillPath(fillBrush, fillPath);
        }
    }
}

/// <summary>
/// Page title with a muted subtitle line that can change while the page is open.
/// </summary>
internal sealed class PageHeading : BrandControl
{
    private string subtitle;

    internal PageHeading(string title, string subtitle)
    {
        Title = title;
        this.subtitle = subtitle;
        Dock = DockStyle.Fill;
        Height = 68;
        Margin = new Padding(8, 4, 8, 4);
        AccessibleRole = AccessibleRole.StaticText;
        AccessibleName = title;
        AccessibleDescription = subtitle;
    }

    internal string Title { get; }

    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    internal string Subtitle
    {
        get => subtitle;
        set
        {
            if (value == subtitle) return;
            subtitle = value;
            AccessibleDescription = value;
            Invalidate();
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.Clear(Parent?.BackColor ?? BrandTheme.Canvas);
        Font titleFont = ScaledFont(1.75f, FontStyle.Bold);
        TextRenderer.DrawText(g, Title, titleFont, new Point(0, Px(6)), BrandTheme.Text, TextFormatFlags.NoPadding);
        int titleHeight = TextRenderer.MeasureText(g, Title, titleFont, Size.Empty, TextFormatFlags.NoPadding).Height;
        TextRenderer.DrawText(g, subtitle, ScaledFont(1.0f), new Rectangle(0, Px(10) + titleHeight, Width, Height),
            BrandTheme.Muted, TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
    }
}

/// <summary>
/// A double-buffered list view, so periodic refreshes do not flicker.
/// </summary>
internal sealed class BufferedListView : ListView
{
    internal BufferedListView()
    {
        DoubleBuffered = true;
    }
}

/// <summary>
/// Brand colors for the tray context menu.
/// </summary>
internal sealed class BrandMenuColors : ProfessionalColorTable
{
    private static readonly Color Hover = Color.FromArgb(0xF8, 0xE7, 0xE0);
    private static readonly Color Edge = Color.FromArgb(0xE3, 0xB7, 0xA6);

    public override Color MenuItemSelected => Hover;
    public override Color MenuItemSelectedGradientBegin => Hover;
    public override Color MenuItemSelectedGradientEnd => Hover;
    public override Color MenuItemBorder => Edge;
    public override Color MenuBorder => Color.FromArgb(0xD6, 0xD1, 0xCB);
    public override Color ToolStripDropDownBackground => Color.White;
    public override Color ImageMarginGradientBegin => Color.FromArgb(0xF6, 0xF4, 0xF1);
    public override Color ImageMarginGradientMiddle => Color.FromArgb(0xF6, 0xF4, 0xF1);
    public override Color ImageMarginGradientEnd => Color.FromArgb(0xF6, 0xF4, 0xF1);
    public override Color SeparatorDark => Color.FromArgb(0xE3, 0xDF, 0xDA);
    public override Color CheckBackground => Hover;
    public override Color CheckSelectedBackground => Edge;
    public override Color CheckPressedBackground => Edge;
}
