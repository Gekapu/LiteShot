using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace LiteShot
{
    public class ModernToolButton : Control
    {
        public string ToolId { get; set; }
        public string LabelText { get; set; }
        public bool IsSelected { get; set; }
        public bool IsColorSwatch { get; set; }
        public bool IsMiniColor { get; set; }
        public Color SwatchColor { get; set; }
        public int SizeDotRadius { get; set; }

        private float hoverProgress = 0f;
        private bool isHovered = false;
        private bool isPressed = false;
        private Timer animTimer;

        public ModernToolButton()
        {
            this.SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor, true);
            this.BackColor = Color.Transparent;
            this.Cursor = Cursors.Hand;

            animTimer = new Timer { Interval = 4 };
            animTimer.Tick += (s, e) =>
            {
                float target = isHovered ? 1f : 0f;
                if (Math.Abs(hoverProgress - target) < 0.05f) { hoverProgress = target; animTimer.Stop(); }
                else hoverProgress += (target - hoverProgress) * 0.25f;
                Invalidate();
            };
        }

        protected override void OnMouseEnter(EventArgs e) { isHovered = true; animTimer.Start(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { isHovered = false; isPressed = false; animTimer.Start(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { isPressed = true; Invalidate(); } base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { isPressed = false; Invalidate(); base.OnMouseUp(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            int pad = isPressed ? 2 : 1;
            Rectangle btnRect = new Rectangle(pad, pad, Width - pad * 2 - 1, Height - pad * 2 - 1);

            if (IsSelected)
            {
                using (GraphicsPath path = GetRoundedRect(btnRect, 7))
                using (SolidBrush b = new SolidBrush(IsMiniColor ? Color.FromArgb(65, 65, 75) : Color.FromArgb(0, 120, 212)))
                    g.FillPath(b, path);
            }
            else if (hoverProgress > 0.01f)
            {
                using (GraphicsPath path = GetRoundedRect(btnRect, 7))
                using (SolidBrush b = new SolidBrush(Color.FromArgb((int)(32 * hoverProgress), 255, 255, 255)))
                    g.FillPath(b, path);
            }

            if (IsMiniColor)
            {
                int m = IsSelected ? 5 : 6;
                Rectangle r = new Rectangle(m, m, Width - m * 2 - 1, Height - m * 2 - 1);
                using (SolidBrush sb = new SolidBrush(SwatchColor)) g.FillEllipse(sb, r);
                using (Pen p = new Pen(IsSelected ? Color.White : Color.FromArgb(90, 255, 255, 255), IsSelected ? 2f : 1f)) g.DrawEllipse(p, r);
                return;
            }

            if (IsColorSwatch)
            {
                Rectangle r = new Rectangle(7, 7, Width - 15, Height - 15);
                using (SolidBrush sb = new SolidBrush(SwatchColor)) g.FillEllipse(sb, r);
                using (Pen p = new Pen(Color.FromArgb(200, 255, 255, 255), 1.5f)) g.DrawEllipse(p, r);
                return;
            }

            if (SizeDotRadius > 0)
            {
                int d = SizeDotRadius * 2;
                using (SolidBrush sb = new SolidBrush(Color.FromArgb(245, 245, 248)))
                    g.FillEllipse(sb, (Width - d) / 2, (Height - d) / 2, d, d);
                return;
            }

            if (!string.IsNullOrEmpty(LabelText))
            {
                using (Font f = new Font("Segoe UI", 8.5f, FontStyle.Regular))
                    TextRenderer.DrawText(g, LabelText, f, ClientRectangle, Color.FromArgb(240, 240, 245), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                return;
            }

            using (Pen p = new Pen(Color.FromArgb(240, 240, 245), 1.7f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            {
                int cx = Width / 2, cy = Height / 2;
                if (ToolId == "hand")
                {
                    // Крестовина перемещения (Рука / Курсор)
                    g.DrawLine(p, cx, cy - 7, cx, cy + 7);
                    g.DrawLine(p, cx - 7, cy, cx + 7, cy);
                    g.DrawLine(p, cx - 3, cy - 4, cx, cy - 7); g.DrawLine(p, cx + 3, cy - 4, cx, cy - 7);
                    g.DrawLine(p, cx - 3, cy + 4, cx, cy + 7); g.DrawLine(p, cx + 3, cy + 4, cx, cy + 7);
                    g.DrawLine(p, cx - 4, cy - 3, cx - 7, cy); g.DrawLine(p, cx - 4, cy + 3, cx - 7, cy);
                    g.DrawLine(p, cx + 4, cy - 3, cx + 7, cy); g.DrawLine(p, cx + 4, cy + 3, cx + 7, cy);
                }
                else if (ToolId == "blur")
                {
                    using (SolidBrush b1 = new SolidBrush(Color.FromArgb(240, 240, 245)))
                    using (SolidBrush b2 = new SolidBrush(Color.FromArgb(135, 135, 145)))
                    {
                        g.FillRectangle(b1, cx - 7, cy - 7, 6, 6); g.FillRectangle(b2, cx + 1, cy - 7, 6, 6);
                        g.FillRectangle(b2, cx - 7, cy + 1, 6, 6); g.FillRectangle(b1, cx + 1, cy + 1, 6, 6);
                    }
                }
                else if (ToolId == "gauss")
                {
                    using (GraphicsPath gp = new GraphicsPath())
                    {
                        gp.AddEllipse(cx - 8, cy - 8, 16, 16);
                        using (PathGradientBrush pgb = new PathGradientBrush(gp))
                        {
                            pgb.CenterColor = Color.White;
                            pgb.SurroundColors = new Color[] { Color.FromArgb(25, 255, 255, 255) };
                            g.FillEllipse(pgb, cx - 8, cy - 8, 16, 16);
                        }
                    }
                }
                else if (ToolId == "pen")
                {
                    g.DrawLine(p, cx - 6, cy + 6, cx + 5, cy - 5); g.DrawLine(p, cx + 5, cy - 5, cx + 7, cy - 3);
                    g.DrawLine(p, cx + 7, cy - 3, cx - 4, cy + 8); g.DrawLine(p, cx - 6, cy + 6, cx - 7, cy + 8);
                }
                else if (ToolId == "line") g.DrawLine(p, cx - 7, cy + 7, cx + 7, cy - 7);
                else if (ToolId == "arrow")
                {
                    g.DrawLine(p, cx - 7, cy + 7, cx + 7, cy - 7);
                    g.DrawLine(p, cx + 1, cy - 7, cx + 7, cy - 7); g.DrawLine(p, cx + 7, cy - 1, cx + 7, cy - 7);
                }
                else if (ToolId == "rect") g.DrawRectangle(p, cx - 7, cy - 6, 14, 12);
                else if (ToolId == "undo")
                {
                    g.DrawArc(p, cx - 6, cy - 4, 12, 10, 200, 220);
                    g.DrawLine(p, cx - 6, cy - 2, cx - 6, cy - 6); g.DrawLine(p, cx - 6, cy - 2, cx - 2, cy - 2);
                }
                else if (ToolId == "plus") { g.DrawLine(p, cx - 5, cy, cx + 5, cy); g.DrawLine(p, cx, cy - 5, cx, cy + 5); }
                else if (ToolId == "close") { p.Color = Color.FromArgb(255, 105, 105); g.DrawLine(p, cx - 5, cy - 5, cx + 5, cy + 5); g.DrawLine(p, cx + 5, cy - 5, cx - 5, cy + 5); }
            }
        }

        public static GraphicsPath GetRoundedRect(Rectangle bounds, int radius)
        {
            int d = radius * 2;
            GraphicsPath path = new GraphicsPath();
            path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
            path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
            path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
            path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }

    public class ToolbarPanel : Panel
    {
        public ToolbarPanel()
        {
            this.SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
            this.BackColor = Color.FromArgb(30, 30, 34);
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            if (Width > 0 && Height > 0)
            {
                using (GraphicsPath regionPath = ModernToolButton.GetRoundedRect(new Rectangle(0, 0, Width, Height), 10))
                    this.Region = new Region(regionPath);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath path = ModernToolButton.GetRoundedRect(new Rectangle(0, 0, Width - 1, Height - 1), 10))
            using (SolidBrush bg = new SolidBrush(Color.FromArgb(30, 30, 34)))
            using (Pen border = new Pen(Color.FromArgb(58, 58, 66), 1f))
            {
                g.FillPath(bg, path);
                g.DrawPath(border, path);
            }
        }
    }
}
