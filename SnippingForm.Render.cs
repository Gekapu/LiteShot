using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Windows.Forms;

namespace LiteShot
{
    public partial class SnippingForm
    {
        private Rectangle lastDirtyRect = Rectangle.Empty;
        private Font badgeFont = new Font("Segoe UI", 8.5f, FontStyle.Regular);

        private void InvalidateSelectionArea()
        {
            Rectangle currentArea = Rectangle.Inflate(selectionRect, 220, 40);
            if (!lastDirtyRect.IsEmpty)
                this.Invalidate(Rectangle.Union(lastDirtyRect, currentArea));
            else
                this.Invalidate(currentArea);
            lastDirtyRect = currentArea;
            this.Update();
        }

        private Point[] GetHandlePoints(Rectangle r)
        {
            return new Point[] {
                new Point(r.Left, r.Top), new Point(r.Left + r.Width / 2, r.Top), new Point(r.Right, r.Top),
                new Point(r.Left, r.Top + r.Height / 2), new Point(r.Right, r.Top + r.Height / 2),
                new Point(r.Left, r.Bottom), new Point(r.Left + r.Width / 2, r.Bottom), new Point(r.Right, r.Bottom)
            };
        }

        private int HitTestHandle(Point p)
        {
            if (!selectionDone) return -1;
            Point[] pts = GetHandlePoints(selectionRect);
            for (int i = 0; i < pts.Length; i++)
                if (Math.Abs(p.X - pts[i].X) <= 7 && Math.Abs(p.Y - pts[i].Y) <= 7) return i;

            if (currentTool == "hand" && selectionRect.Contains(p))
                return 8;

            if (Rectangle.Inflate(selectionRect, 4, 4).Contains(p) && !Rectangle.Inflate(selectionRect, -4, -4).Contains(p))
                return 8;
            return -1;
        }

        private void SaveHistory() { history.Push((Bitmap)canvasBitmap.Clone()); }

        private void Undo()
        {
            if (history.Count > 1) { history.Pop().Dispose(); canvasBitmap.Dispose(); canvasBitmap = (Bitmap)history.Peek().Clone(); this.Invalidate(); }
        }

        private void ApplyPixelBlur(Rectangle rect)
        {
            Rectangle target = Rectangle.Intersect(rect, selectionRect);
            if (target.Width < 3 || target.Height < 3) return;
            int smallW = Math.Max(1, target.Width / pixelSize), smallH = Math.Max(1, target.Height / pixelSize);
            using (Bitmap small = new Bitmap(smallW, smallH))
            using (Graphics gSmall = Graphics.FromImage(small))
            {
                gSmall.InterpolationMode = InterpolationMode.Bilinear;
                gSmall.DrawImage(canvasBitmap, new Rectangle(0, 0, smallW, smallH), target, GraphicsUnit.Pixel);
                using (Graphics gCanvas = Graphics.FromImage(canvasBitmap))
                {
                    gCanvas.InterpolationMode = InterpolationMode.NearestNeighbor; gCanvas.PixelOffsetMode = PixelOffsetMode.Half;
                    gCanvas.DrawImage(small, target, new Rectangle(0, 0, smallW, smallH), GraphicsUnit.Pixel);
                }
            }
        }

        private void ApplyGaussianBlur(Rectangle rect)
        {
            Rectangle target = Rectangle.Intersect(rect, selectionRect);
            if (target.Width < 3 || target.Height < 3) return;
            int factor = Math.Max(2, gaussRadius / 2);
            int smallW = Math.Max(1, target.Width / factor), smallH = Math.Max(1, target.Height / factor);
            using (Bitmap temp1 = new Bitmap(smallW, smallH))
            using (Bitmap temp2 = new Bitmap(target.Width, target.Height))
            {
                using (Graphics g1 = Graphics.FromImage(temp1)) { g1.InterpolationMode = InterpolationMode.HighQualityBicubic; g1.SmoothingMode = SmoothingMode.HighQuality; g1.DrawImage(canvasBitmap, new Rectangle(0, 0, smallW, smallH), target, GraphicsUnit.Pixel); }
                using (Graphics g2 = Graphics.FromImage(temp2)) { g2.InterpolationMode = InterpolationMode.HighQualityBicubic; g2.SmoothingMode = SmoothingMode.HighQuality; g2.DrawImage(temp1, new Rectangle(0, 0, target.Width, target.Height), new Rectangle(0, 0, smallW, smallH), GraphicsUnit.Pixel); }
                using (Graphics gCanvas = Graphics.FromImage(canvasBitmap)) gCanvas.DrawImage(temp2, target.Location);
            }
        }

        private void DrawShape(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (Pen pen = new Pen(currentColor, penWidth) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            {
                if (currentTool == "pen" && penPoints.Count > 1) g.DrawLines(pen, penPoints.ToArray());
                else if (currentTool == "line") g.DrawLine(pen, drawStart, drawCurrent);
                else if (currentTool == "arrow") { using (AdjustableArrowCap bigArrow = new AdjustableArrowCap(4 + penWidth * 0.5f, 4 + penWidth * 0.5f)) { pen.CustomEndCap = bigArrow; g.DrawLine(pen, drawStart, drawCurrent); } }
                else if (currentTool == "rect") g.DrawRectangle(pen, GetNormalizedRect(drawStart, drawCurrent));
            }
        }

        private Rectangle GetNormalizedRect(Point p1, Point p2) { return new Rectangle(Math.Min(p1.X, p2.X), Math.Min(p1.Y, p2.Y), Math.Abs(p1.X - p2.X), Math.Abs(p1.Y - p2.Y)); }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            if (selectionDone && currentTool != "hand" && currentTool != "blur" && currentTool != "gauss")
            {
                penWidth = Math.Max(1, Math.Min(20, penWidth + (e.Delta > 0 ? 1 : -1)));
                UpdateSizeToolbarState(); SaveSettings(); InvalidateSelectionArea();
            }
            base.OnMouseWheel(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Right)
            {
                // По ПКМ показываем/скрываем верхнюю плашку выбора режима (Область, Окно, Весь экран)
                SetTopToolbarAnimated(!topModeShown);
                return;
            }

            if (e.Button == MouseButtons.Left)
            {
                if (colorPaletteOpen) { colorPaletteOpen = false; PositionToolbars(); }

                if (!selectionDone && captureMode == "window")
                {
                    if (!hoveredWindowRect.IsEmpty)
                    {
                        selectionRect = Rectangle.Intersect(hoveredWindowRect, this.ClientRectangle);
                        selectionDone = true;
                        PositionToolbars();
                        this.Invalidate();
                    }
                    return;
                }

                if (!selectionDone)
                {
                    isSelecting = true; startPoint = e.Location; selectionRect = new Rectangle(e.Location, Size.Empty);
                    SetTopToolbarAnimated(false);
                    InvalidateSelectionArea();
                }
                else
                {
                    int hit = HitTestHandle(e.Location);
                    if (hit != -1)
                    {
                        activeHandle = hit; dragOrigin = e.Location; rectOrigin = selectionRect;
                        HideEditToolbars();
                        InvalidateSelectionArea();
                    }
                    else if (currentTool != "hand" && selectionRect.Contains(e.Location))
                    {
                        isDrawing = true; drawStart = e.Location; drawCurrent = e.Location;
                        if (currentTool == "pen") { penPoints.Clear(); penPoints.Add(e.Location); }
                        InvalidateSelectionArea();
                    }
                }
            }
            base.OnMouseDown(e);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (!selectionDone && captureMode == "window")
            {
                Rectangle found = Rectangle.Empty;
                foreach (Rectangle wr in windowRects)
                {
                    if (wr.Contains(e.Location)) { found = wr; break; }
                }
                if (found != hoveredWindowRect)
                {
                    hoveredWindowRect = found;
                    this.Invalidate();
                }
                return;
            }

            if (isSelecting) { selectionRect = GetNormalizedRect(startPoint, e.Location); InvalidateSelectionArea(); }
            else if (activeHandle != -1)
            {
                int dx = e.X - dragOrigin.X, dy = e.Y - dragOrigin.Y, l = rectOrigin.Left, t = rectOrigin.Top, r = rectOrigin.Right, b = rectOrigin.Bottom;
                if (activeHandle == 8)
                {
                    l = Math.Max(0, Math.Min(this.ClientSize.Width - rectOrigin.Width, l + dx));
                    t = Math.Max(0, Math.Min(this.ClientSize.Height - rectOrigin.Height, t + dy));
                    selectionRect = new Rectangle(l, t, rectOrigin.Width, rectOrigin.Height);
                }
                else
                {
                    if (activeHandle == 0 || activeHandle == 3 || activeHandle == 5) l += dx;
                    if (activeHandle == 2 || activeHandle == 4 || activeHandle == 7) r += dx;
                    if (activeHandle == 0 || activeHandle == 1 || activeHandle == 2) t += dy;
                    if (activeHandle == 5 || activeHandle == 6 || activeHandle == 7) b += dy;
                    selectionRect = GetNormalizedRect(new Point(l, t), new Point(r, b));
                }
                InvalidateSelectionArea();
            }
            else if (isDrawing)
            {
drawCurrent = new Point(Math.Max(selectionRect.Left, Math.Min(e.X, selectionRect.Right)), Math.Max(selectionRect.Top, Math.Min(e.Y, selectionRect.Bottom)));
if (currentTool == "pen") penPoints.Add(drawCurrent);
InvalidateSelectionArea();
}
else if (selectionDone)
{
int hit = HitTestHandle(e.Location);
this.Cursor = (hit == 0 || hit == 7) ? Cursors.SizeNWSE : (hit == 2 || hit == 5) ? Cursors.SizeNESW : (hit == 1 || hit == 6) ? Cursors.SizeNS : (hit == 3 || hit == 4) ? Cursors.SizeWE : (hit == 8) ? Cursors.SizeAll : Cursors.Cross;
}
base.OnMouseMove(e);
}
protected override void OnMouseUp(MouseEventArgs e)
{
if (e.Button == MouseButtons.Left)
{
if (isSelecting)
{
isSelecting = false;
if (selectionRect.Width > 8 && selectionRect.Height > 8) { selectionDone = true; PositionToolbars(); }
InvalidateSelectionArea();
}
else if (activeHandle != -1) { activeHandle = -1; PositionToolbars(); InvalidateSelectionArea(); }
else if (isDrawing)
{
isDrawing = false;
if (currentTool == "blur") ApplyPixelBlur(GetNormalizedRect(drawStart, drawCurrent));
else if (currentTool == "gauss") ApplyGaussianBlur(GetNormalizedRect(drawStart, drawCurrent));
else { using (Graphics g = Graphics.FromImage(canvasBitmap)) { g.SetClip(selectionRect); DrawShape(g); } }
SaveHistory(); penPoints.Clear(); InvalidateSelectionArea();
}
}
base.OnMouseUp(e);
}
protected override void OnPaint(PaintEventArgs e)
{
Graphics g = e.Graphics;
g.CompositingMode = CompositingMode.SourceCopy;
g.DrawImage(canvasBitmap, e.ClipRectangle, e.ClipRectangle, GraphicsUnit.Pixel);
g.CompositingMode = CompositingMode.SourceOver;
if (isDrawing && selectionDone)
{
GraphicsState state = g.Save(); g.SetClip(selectionRect);
if (currentTool == "blur" || currentTool == "gauss") { using (Pen p = new Pen(Color.FromArgb(0, 120, 212), 1.5f) { DashStyle = DashStyle.Dash }) g.DrawRectangle(p, GetNormalizedRect(drawStart, drawCurrent)); }
else DrawShape(g);
g.Restore(state);
}
using (SolidBrush dimBrush = new SolidBrush(Color.FromArgb((int)dimAlpha, 0, 0, 0)))
{
Rectangle activeRect = !selectionRect.IsEmpty ? selectionRect : (captureMode == "window" ? hoveredWindowRect : Rectangle.Empty);
if (!activeRect.IsEmpty)
{
Rectangle r = activeRect;
g.FillRectangle(dimBrush, 0, 0, this.ClientSize.Width, r.Top);
g.FillRectangle(dimBrush, 0, r.Bottom, this.ClientSize.Width, this.ClientSize.Height - r.Bottom);
g.FillRectangle(dimBrush, 0, r.Top, r.Left, r.Height);
g.FillRectangle(dimBrush, r.Right, r.Top, this.ClientSize.Width - r.Right, r.Height);
Color borderColor = (captureMode == "window" && !selectionDone) ? Color.FromArgb(0, 120, 212) : Color.FromArgb(200, 255, 255, 255);
float borderW = (captureMode == "window" && !selectionDone) ? 2.5f : 1f;
using (Pen borderPen = new Pen(borderColor, borderW)) g.DrawRectangle(borderPen, r);
if (!selectionRect.IsEmpty)
{
g.SmoothingMode = SmoothingMode.AntiAlias;
int hs = 7;
foreach (Point pt in GetHandlePoints(r)) { g.FillEllipse(Brushes.White, pt.X - hs / 2, pt.Y - hs / 2, hs, hs); using (Pen hp = new Pen(Color.FromArgb(0, 120, 212), 1.5f)) g.DrawEllipse(hp, pt.X - hs / 2, pt.Y - hs / 2, hs, hs); }
string toolInfo = (currentTool == "hand") ? "Правка области" : (currentTool == "blur" ? "Пиксельный блюр" : (currentTool == "gauss" ? "Блюр по Гауссу" : "Линия: " + penWidth + "px"));
string info = r.Width + " × " + r.Height + (selectionDone ? "  •  " + toolInfo : "");
Size textSize = TextRenderer.MeasureText(info, badgeFont);
int badgeW = textSize.Width + 14, badgeH = 22, bx = r.Left, by = r.Top > badgeH + 8 ? r.Top - badgeH - 6 : r.Bottom + 8;
using (GraphicsPath badgePath = ModernToolButton.GetRoundedRect(new Rectangle(bx, by, badgeW, badgeH), 7))
using (SolidBrush badgeBg = new SolidBrush(Color.FromArgb(235, 30, 30, 34)))
using (Pen badgeBorder = new Pen(Color.FromArgb(58, 58, 66), 1)) { g.FillPath(badgeBg, badgePath); g.DrawPath(badgeBorder, badgePath); }
TextRenderer.DrawText(g, info, badgeFont, new Rectangle(bx, by, badgeW, badgeH), Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
}
}
else g.FillRectangle(dimBrush, e.ClipRectangle);
}
}
protected override void OnKeyDown(KeyEventArgs e)
{
if (e.KeyCode == Keys.Escape) this.Close();
else if (e.Control && e.KeyCode == Keys.C) CopyToClipboard();
else if (e.Control && e.KeyCode == Keys.S) SaveToFile();
else if (e.Control && e.KeyCode == Keys.Z) Undo();
base.OnKeyDown(e);
}
private Bitmap GetCroppedResult() { return canvasBitmap.Clone(selectionRect, canvasBitmap.PixelFormat); }
private void CopyToClipboard()
{
if (!selectionDone) return;
using (Bitmap cropped = GetCroppedResult()) Clipboard.SetImage(cropped);
this.Close();
}
private void SaveToFile()
{
if (!selectionDone) return;
using (Bitmap cropped = GetCroppedResult())
{
string defaultName = "Screenshot_" + DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss") + ".png";
if (!string.IsNullOrEmpty(AppSettings.DefaultSaveFolder) && Directory.Exists(AppSettings.DefaultSaveFolder))
{
string fullPath = Path.Combine(AppSettings.DefaultSaveFolder, defaultName);
cropped.Save(fullPath, ImageFormat.Png);
}
else
{
this.Hide();
using (SaveFileDialog sfd = new SaveFileDialog { Filter = "PNG Image|.png|JPEG Image|.jpg", FileName = defaultName })
{
if (sfd.ShowDialog() == DialogResult.OK)
cropped.Save(sfd.FileName, sfd.FileName.EndsWith(".jpg") ? ImageFormat.Jpeg : ImageFormat.Png);
}
}
}
this.Close();
}
protected override void Dispose(bool disposing)
{
if (disposing)
{
if (badgeFont != null) badgeFont.Dispose();
if (highFpsTimer != null) highFpsTimer.Dispose();
if (baseBitmap != null) baseBitmap.Dispose();
if (canvasBitmap != null) canvasBitmap.Dispose();
while (history.Count > 0) history.Pop().Dispose();
}
base.Dispose(disposing);
            GC.SuppressFinalize(this);
}
}
}