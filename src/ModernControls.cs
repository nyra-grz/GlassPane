using System.ComponentModel;
using System.Drawing.Drawing2D;

namespace GlassPane;

internal static class Theme
{
    public static readonly Color WindowBorder = Color.FromArgb(46, 52, 64);
    public static readonly Color TopBarBg = Color.FromArgb(20, 23, 29);
    public static readonly Color SurfaceBg = Color.FromArgb(28, 32, 40);
    public static readonly Color SurfaceHover = Color.FromArgb(41, 47, 58);
    public static readonly Color SurfaceActive = Color.FromArgb(52, 60, 74);
    public static readonly Color InputBg = Color.FromArgb(14, 16, 21);
    public static readonly Color InputBorder = Color.FromArgb(48, 55, 68);
    public static readonly Color Accent = Color.FromArgb(72, 149, 239);
    public static readonly Color AccentHover = Color.FromArgb(95, 166, 248);
    public static readonly Color Danger = Color.FromArgb(220, 76, 84);
    public static readonly Color DangerBg = Color.FromArgb(54, 26, 30);
    public static readonly Color TextPrimary = Color.FromArgb(236, 240, 246);
    public static readonly Color TextMuted = Color.FromArgb(148, 158, 175);
    public static readonly Color Divider = Color.FromArgb(38, 43, 54);

    public static GraphicsPath CreateRoundedRect(Rectangle rect, int radius)
    {
        var path = new GraphicsPath();
        int d = Math.Max(1, radius * 2);
        if (d > rect.Width) d = rect.Width;
        if (d > rect.Height) d = rect.Height;

        path.AddArc(rect.X, rect.Y, d, d, 180, 90);
        path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
        path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
        path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }
}

internal enum ToolbarIconKind
{
    Back,
    Forward,
    Reload,
    Home,
    Settings
}

internal sealed class ToolbarIconButton : Control
{
    private bool _hovered;
    private bool _pressed;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public ToolbarIconKind IconKind { get; set; }

    public ToolbarIconButton(ToolbarIconKind kind, string tooltipText)
    {
        IconKind = kind;
        Size = new Size(30, 28);
        Cursor = Cursors.Hand;
        SetStyle(
            ControlStyles.AllPaintingInWmPaint
            | ControlStyles.OptimizedDoubleBuffer
            | ControlStyles.UserPaint
            | ControlStyles.ResizeRedraw
            | ControlStyles.SupportsTransparentBackColor,
            true);
        BackColor = Color.Transparent;
        AccessibleName = tooltipText;
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        base.OnMouseEnter(e);
        _hovered = true;
        Invalidate();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        _hovered = false;
        _pressed = false;
        Invalidate();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button == MouseButtons.Left)
        {
            _pressed = true;
            Invalidate();
        }
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        _pressed = false;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        if (Enabled && (_hovered || _pressed))
        {
            using var bgBrush = new SolidBrush(_pressed ? Theme.SurfaceActive : Theme.SurfaceHover);
            using var path = Theme.CreateRoundedRect(new Rectangle(1, 1, Width - 2, Height - 2), 6);
            g.FillPath(bgBrush, path);
        }

        var iconColor = !Enabled
            ? Color.FromArgb(72, 80, 94)
            : (_hovered ? Theme.TextPrimary : Color.FromArgb(196, 204, 218));

        using var pen = new Pen(iconColor, 1.65f)
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round,
            LineJoin = LineJoin.Round
        };

        float cx = Width / 2f;
        float cy = Height / 2f;

        switch (IconKind)
        {
            case ToolbarIconKind.Back:
                g.DrawLine(pen, cx + 4.5f, cy, cx - 4.5f, cy);
                g.DrawLines(pen, new[]
                {
                    new PointF(cx - 0.5f, cy - 4.2f),
                    new PointF(cx - 4.7f, cy),
                    new PointF(cx - 0.5f, cy + 4.2f)
                });
                break;

            case ToolbarIconKind.Forward:
                g.DrawLine(pen, cx - 4.5f, cy, cx + 4.5f, cy);
                g.DrawLines(pen, new[]
                {
                    new PointF(cx + 0.5f, cy - 4.2f),
                    new PointF(cx + 4.7f, cy),
                    new PointF(cx + 0.5f, cy + 4.2f)
                });
                break;

            case ToolbarIconKind.Reload:
                g.DrawArc(pen, cx - 5f, cy - 5f, 10f, 10f, 35, 295);
                g.DrawLines(pen, new[]
                {
                    new PointF(cx + 1.8f, cy - 5.2f),
                    new PointF(cx + 5.2f, cy - 4.6f),
                    new PointF(cx + 4.4f, cy - 1.2f)
                });
                break;

            case ToolbarIconKind.Home:
                g.DrawLines(pen, new[]
                {
                    new PointF(cx - 5.5f, cy - 0.5f),
                    new PointF(cx, cy - 5.5f),
                    new PointF(cx + 5.5f, cy - 0.5f)
                });
                g.DrawLines(pen, new[]
                {
                    new PointF(cx - 3.8f, cy - 1.0f),
                    new PointF(cx - 3.8f, cy + 5.0f),
                    new PointF(cx + 3.8f, cy + 5.0f),
                    new PointF(cx + 3.8f, cy - 1.0f)
                });
                break;

            case ToolbarIconKind.Settings:
                g.DrawEllipse(pen, cx - 2.3f, cy - 2.3f, 4.6f, 4.6f);
                for (int i = 0; i < 6; i++)
                {
                    double angle = i * Math.PI / 3.0;
                    float x1 = cx + (float)(Math.Cos(angle) * 4.0);
                    float y1 = cy + (float)(Math.Sin(angle) * 4.0);
                    float x2 = cx + (float)(Math.Cos(angle) * 6.0);
                    float y2 = cy + (float)(Math.Sin(angle) * 6.0);
                    g.DrawLine(pen, x1, y1, x2, y2);
                }
                break;
        }
    }
}

internal sealed class OpacitySliderControl : Control
{
    private static readonly Font LabelFont = new("Segoe UI", 8.2f, FontStyle.Regular);
    private int _value = 92;
    private bool _dragging;
    private bool _hovered;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int Minimum { get; set; } = 15;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int Maximum { get; set; } = 100;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int Value
    {
        get => _value;
        set
        {
            var clamped = Math.Clamp(value, Minimum, Maximum);
            if (_value != clamped)
            {
                _value = clamped;
                Invalidate();
                ValueChanged?.Invoke(this, EventArgs.Empty);
            }
        }
    }

    public event EventHandler? ValueChanged;

    public OpacitySliderControl()
    {
        Size = new Size(126, 28);
        Cursor = Cursors.Hand;
        SetStyle(
            ControlStyles.AllPaintingInWmPaint
            | ControlStyles.OptimizedDoubleBuffer
            | ControlStyles.UserPaint
            | ControlStyles.ResizeRedraw
            | ControlStyles.SupportsTransparentBackColor,
            true);
        BackColor = Color.Transparent;
    }

    private Rectangle TrackRect => new(10, (Height - 4) / 2, Math.Max(32, Width - 52), 4);

    private void UpdateFromMouseX(int x)
    {
        var track = TrackRect;
        float ratio = Math.Clamp((x - track.Left) / (float)track.Width, 0f, 1f);
        Value = (int)Math.Round(Minimum + ratio * (Maximum - Minimum));
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        base.OnMouseEnter(e);
        _hovered = true;
        Invalidate();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        _hovered = false;
        Invalidate();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button == MouseButtons.Left)
        {
            _dragging = true;
            Capture = true;
            UpdateFromMouseX(e.X);
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_dragging)
        {
            UpdateFromMouseX(e.X);
        }
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (_dragging)
        {
            _dragging = false;
            Capture = false;
        }
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        Value += e.Delta > 0 ? 5 : -5;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        var track = TrackRect;
        float ratio = (Value - Minimum) / (float)(Maximum - Minimum);
        int fillWidth = (int)Math.Round(track.Width * ratio);

        using (var trackBg = new SolidBrush(Color.FromArgb(48, 55, 68)))
        using (var path = Theme.CreateRoundedRect(track, 2))
        {
            g.FillPath(trackBg, path);
        }

        if (fillWidth > 0)
        {
            var fillRect = new Rectangle(track.X, track.Y, Math.Max(4, fillWidth), track.Height);
            using var accentBrush = new SolidBrush(_hovered || _dragging ? Theme.AccentHover : Theme.Accent);
            using var fillPath = Theme.CreateRoundedRect(fillRect, 2);
            g.FillPath(accentBrush, fillPath);
        }

        int thumbRadius = (_hovered || _dragging) ? 6 : 5;
        int thumbX = track.Left + fillWidth;
        int thumbY = track.Top + track.Height / 2;
        using (var thumbBrush = new SolidBrush(Theme.TextPrimary))
        {
            g.FillEllipse(thumbBrush, thumbX - thumbRadius, thumbY - thumbRadius, thumbRadius * 2, thumbRadius * 2);
        }

        var textRect = new Rectangle(track.Right + 6, 0, Width - track.Right - 6, Height);
        TextRenderer.DrawText(
            g,
            $"{Value}%",
            LabelFont,
            textRect,
            Theme.TextMuted,
            TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPadding);
    }
}

internal sealed class HotkeyBadgeButton : Control
{
    private static readonly Font BadgeFont = new("Segoe UI Semibold", 8.0f, FontStyle.Regular);
    private bool _hovered;
    private string _labelText = "Strg+⇧+H";

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string LabelText
    {
        get => _labelText;
        set
        {
            if (_labelText != value)
            {
                _labelText = value;
                UpdatePreferredWidth();
                Invalidate();
            }
        }
    }

    public HotkeyBadgeButton()
    {
        Size = new Size(86, 24);
        Cursor = Cursors.Hand;
        SetStyle(
            ControlStyles.AllPaintingInWmPaint
            | ControlStyles.OptimizedDoubleBuffer
            | ControlStyles.UserPaint
            | ControlStyles.ResizeRedraw
            | ControlStyles.SupportsTransparentBackColor,
            true);
        BackColor = Color.Transparent;
        UpdatePreferredWidth();
    }

    private void UpdatePreferredWidth()
    {
        var measured = TextRenderer.MeasureText(_labelText, BadgeFont);
        Width = Math.Clamp(measured.Width + 16, 70, 170);
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        base.OnMouseEnter(e);
        _hovered = true;
        Invalidate();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        _hovered = false;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        var rect = new Rectangle(0, 0, Width - 1, Height - 1);
        using var path = Theme.CreateRoundedRect(rect, 6);
        using var bg = new SolidBrush(_hovered ? Theme.SurfaceHover : Theme.SurfaceBg);
        using var border = new Pen(_hovered ? Theme.Accent : Theme.InputBorder, 1f);
        g.FillPath(bg, path);
        g.DrawPath(border, path);

        TextRenderer.DrawText(
            g,
            _labelText,
            BadgeFont,
            new Rectangle(4, 0, Width - 8, Height),
            _hovered ? Theme.TextPrimary : Theme.TextMuted,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
    }
}

internal sealed class DragGripControl : Control
{
    public DragGripControl()
    {
        Size = new Size(18, 28);
        Cursor = Cursors.SizeAll;
        SetStyle(
            ControlStyles.AllPaintingInWmPaint
            | ControlStyles.OptimizedDoubleBuffer
            | ControlStyles.UserPaint
            | ControlStyles.SupportsTransparentBackColor,
            true);
        BackColor = Color.Transparent;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var brush = new SolidBrush(Color.FromArgb(95, 106, 124));

        int startX = 5;
        int startY = (Height - 12) / 2;
        for (int row = 0; row < 3; row++)
        {
            for (int col = 0; col < 2; col++)
            {
                g.FillEllipse(brush, startX + col * 5, startY + row * 5, 2.4f, 2.4f);
            }
        }
    }
}

internal sealed class ModernButton : Button
{
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool IsPrimary { get; set; }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool IsDanger { get; set; }
    private bool _hovered;

    public ModernButton()
    {
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        Cursor = Cursors.Hand;
        Font = new Font("Segoe UI Semibold", 9.0f);
        ForeColor = Theme.TextPrimary;
        Height = 34;
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        base.OnMouseEnter(e);
        _hovered = true;
        Invalidate();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        _hovered = false;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs pevent)
    {
        var g = pevent.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Parent?.BackColor ?? Theme.TopBarBg);

        Color fill;
        Color borderColor;
        Color textColor = Theme.TextPrimary;

        if (!Enabled)
        {
            fill = Color.FromArgb(32, 36, 44);
            borderColor = Color.FromArgb(44, 50, 62);
            textColor = Color.FromArgb(100, 108, 122);
        }
        else if (IsPrimary)
        {
            fill = _hovered ? Theme.AccentHover : Theme.Accent;
            borderColor = fill;
            textColor = Color.White;
        }
        else if (IsDanger)
        {
            fill = _hovered ? Color.FromArgb(185, 56, 64) : Theme.DangerBg;
            borderColor = Theme.Danger;
            textColor = _hovered ? Color.White : Color.FromArgb(245, 145, 152);
        }
        else
        {
            fill = _hovered ? Theme.SurfaceHover : Theme.SurfaceBg;
            borderColor = Theme.InputBorder;
        }

        var rect = new Rectangle(0, 0, Width - 1, Height - 1);
        using var path = Theme.CreateRoundedRect(rect, 7);
        using var brush = new SolidBrush(fill);
        using var pen = new Pen(borderColor, 1f);
        g.FillPath(brush, path);
        g.DrawPath(pen, path);

        TextRenderer.DrawText(
            g,
            Text,
            Font,
            rect,
            textColor,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
    }
}
