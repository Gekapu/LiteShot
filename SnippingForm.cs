using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using Microsoft.Win32;

namespace LiteShot
{
    public partial class SnippingForm : Form
    {
        private Bitmap baseBitmap;
        private Bitmap canvasBitmap;
        private Stack<Bitmap> history = new Stack<Bitmap>();
        private List<Rectangle> windowRects = new List<Rectangle>();
        private Rectangle hoveredWindowRect = Rectangle.Empty;

        private string captureMode = "region"; // region, window, fullscreen
        private ToolbarPanel topModeToolbar;
        private Dictionary<string, ModernToolButton> modeButtons = new Dictionary<string, ModernToolButton>();

        private Rectangle selectionRect = Rectangle.Empty;
        private bool isSelecting = false;
        private bool selectionDone = false;
        private Point startPoint;

        private int activeHandle = -1;
        private Point dragOrigin;
        private Rectangle rectOrigin;

        private string currentTool = "hand";
        private Color currentColor = Color.FromArgb(255, 59, 48);
        private int penWidth = 3;
        private int pixelSize = 6;
        private int gaussRadius = 10;

        private bool isDrawing = false;
        private Point drawStart;
        private Point drawCurrent;
        private List<Point> penPoints = new List<Point>();

        private ToolbarPanel vToolbar;
        private ToolbarPanel gaussToolbar;
        private ToolbarPanel sizeToolbar;
        private ToolbarPanel colorToolbar;
        private ToolbarPanel hToolbar;
        private ModernToolButton colorBtn;
        private Dictionary<string, ModernToolButton> toolButtons = new Dictionary<string, ModernToolButton>();
        private List<ModernToolButton> sizeButtons = new List<ModernToolButton>();
        private List<ModernToolButton> paletteButtons = new List<ModernToolButton>();
        private bool colorPaletteOpen = false;

        private float dimAlpha = 0f;
        private Point targetSizeLoc;
        private bool hasSizeTarget = false;

        private readonly int[] penPresets = new int[] { 2, 4, 6, 9, 13 };
        private readonly Color[] paletteColors = new Color[]
        {
            Color.FromArgb(255, 59, 48), Color.FromArgb(255, 149, 0), Color.FromArgb(255, 204, 0), Color.FromArgb(52, 199, 89), Color.FromArgb(0, 122, 255),
            Color.FromArgb(175, 82, 222), Color.FromArgb(255, 45, 85), Color.FromArgb(90, 200, 250), Color.FromArgb(255, 255, 255), Color.FromArgb(28, 28, 30)
        };

        public SnippingForm(Bitmap screenshot, Rectangle virtualBounds, List<Rectangle> windows)
        {
            LoadSettings();
            currentTool = "hand";
            this.windowRects = windows ?? new List<Rectangle>();

            this.baseBitmap = screenshot;
            this.canvasBitmap = (Bitmap)screenshot.Clone();
            this.history.Push((Bitmap)this.canvasBitmap.Clone());

            this.FormBorderStyle = FormBorderStyle.None;
            this.StartPosition = FormStartPosition.Manual;
            this.Bounds = virtualBounds;
            this.TopMost = true;
            this.DoubleBuffered = true;
            this.Cursor = Cursors.Cross;
            this.KeyPreview = true;
            this.ShowInTaskbar = false;

            InitToolbars();
            InitHighFpsAnimation();
        }

        private void LoadSettings()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\LiteShot"))
                {
                    if (key != null)
                    {
                        currentColor = Color.FromArgb(Convert.ToInt32(key.GetValue("Color", Color.FromArgb(255, 59, 48).ToArgb())));
                        penWidth = Convert.ToInt32(key.GetValue("PenWidth", 3));
                    }
                }
            }
            catch { }
        }

        private void SaveSettings()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(@"Software\LiteShot"))
                {
                    if (key != null)
                    {
                        key.SetValue("Color", currentColor.ToArgb());
                        key.SetValue("PenWidth", penWidth);
                    }
                }
            }
            catch { }
        }

        private void InitToolbars()
        {
            ToolTip tt = new ToolTip();

            // Верхняя плашка выбора режима (Область, Окно, Весь экран) в стиле Windows 11
            Rectangle primary = Screen.PrimaryScreen.Bounds;
            int topX = (primary.Left - this.Left) + (primary.Width - 332) / 2;
            int topY = (primary.Top - this.Top) + 14;

            topModeToolbar = new ToolbarPanel { Size = new Size(332, 44), Location = new Point(topX, topY), Visible = true };
            ModernToolButton regBtn = new ModernToolButton { LabelText = "Область", Size = new Size(86, 32), Location = new Point(6, 6) };
            regBtn.Click += (s, e) => SetCaptureMode("region");
            topModeToolbar.Controls.Add(regBtn);
            modeButtons["region"] = regBtn;

            ModernToolButton winBtn = new ModernToolButton { LabelText = "Окно", Size = new Size(76, 32), Location = new Point(96, 6) };
            winBtn.Click += (s, e) => SetCaptureMode("window");
            topModeToolbar.Controls.Add(winBtn);
            modeButtons["window"] = winBtn;

            ModernToolButton fullBtn = new ModernToolButton { LabelText = "Весь экран", Size = new Size(108, 32), Location = new Point(176, 6) };
            fullBtn.Click += (s, e) => SetCaptureMode("fullscreen");
            topModeToolbar.Controls.Add(fullBtn);
            modeButtons["fullscreen"] = fullBtn;

            ModernToolButton topCloseBtn = new ModernToolButton { ToolId = "close", Size = new Size(32, 32), Location = new Point(292, 6) };
            topCloseBtn.Click += (s, e) => this.Close();
            topModeToolbar.Controls.Add(topCloseBtn);
            this.Controls.Add(topModeToolbar);

            // Вертикальная панель инструментов
            vToolbar = new ToolbarPanel { Size = new Size(44, 296), Visible = false };
            string[,] tools = new string[,]
            {
                { "hand", "Перемещение и правка рамки" },
                { "blur", "Пиксельный блюр" },
                { "pen", "Карандаш" },
                { "line", "Линия" },
                { "arrow", "Стрелка" },
                { "rect", "Прямоугольник" }
            };

            int y = 6;
            for (int i = 0; i < tools.GetLength(0); i++)
            {
                string id = tools[i, 0];
                ModernToolButton btn = new ModernToolButton { ToolId = id, Size = new Size(32, 32), Location = new Point(6, y) };
                btn.Click += (s, e) => SelectTool(id);
                tt.SetToolTip(btn, tools[i, 1]);
                vToolbar.Controls.Add(btn);
                toolButtons[id] = btn;
                y += 36;
            }

            colorBtn = new ModernToolButton { IsColorSwatch = true, SwatchColor = currentColor, Size = new Size(32, 32), Location = new Point(6, y) };
            colorBtn.Click += (s, e) => ToggleColorPalette();
            tt.SetToolTip(colorBtn, "Выбор цвета");
            vToolbar.Controls.Add(colorBtn);
            y += 36;

            ModernToolButton undoBtn = new ModernToolButton { ToolId = "undo", Size = new Size(32, 32), Location = new Point(6, y) };
            undoBtn.Click += (s, e) => Undo();
            tt.SetToolTip(undoBtn, "Отменить (Ctrl+Z)");
            vToolbar.Controls.Add(undoBtn);
            vToolbar.Height = y + 38;
            this.Controls.Add(vToolbar);

            gaussToolbar = new ToolbarPanel { Size = new Size(44, 44), Visible = false };
            ModernToolButton gaussBtn = new ModernToolButton { ToolId = "gauss", Size = new Size(32, 32), Location = new Point(6, 6) };
            gaussBtn.Click += (s, e) => SelectTool("gauss");
            tt.SetToolTip(gaussBtn, "Размытие по Гауссу");
            gaussToolbar.Controls.Add(gaussBtn);
            toolButtons["gauss"] = gaussBtn;
            this.Controls.Add(gaussToolbar);

            sizeToolbar = new ToolbarPanel { Size = new Size(188, 44), Visible = false };
            int[] radii = new int[] { 2, 4, 6, 8, 10 };
            for (int i = 0; i < 5; i++)
            {
                int idx = i;
                ModernToolButton sBtn = new ModernToolButton { SizeDotRadius = radii[i], Size = new Size(32, 32), Location = new Point(6 + i * 36, 6) };
                sBtn.Click += (s, e) => SelectSizePreset(idx);
                tt.SetToolTip(sBtn, "Толщина: " + penPresets[i] + "px");
                sizeToolbar.Controls.Add(sBtn);
                sizeButtons.Add(sBtn);
            }
            this.Controls.Add(sizeToolbar);

            colorToolbar = new ToolbarPanel { Size = new Size(224, 80), Visible = false };
            for (int i = 0; i < paletteColors.Length; i++)
            {
                Color c = paletteColors[i];
                ModernToolButton cBtn = new ModernToolButton { IsMiniColor = true, SwatchColor = c, Size = new Size(32, 32), Location = new Point(6 + (i % 5) * 36, 6 + (i / 5) * 36) };
                cBtn.Click += (s, e) => ApplyPickedColor(c);
                colorToolbar.Controls.Add(cBtn);
                paletteButtons.Add(cBtn);
            }
            ModernToolButton customColorBtn = new ModernToolButton { ToolId = "plus", Size = new Size(32, 68), Location = new Point(6 + 5 * 36, 6) };
            customColorBtn.Click += (s, e) => ChooseCustomColor();
            tt.SetToolTip(customColorBtn, "Свой оттенок...");
            colorToolbar.Controls.Add(customColorBtn);
this.Controls.Add(colorToolbar);
hToolbar = new ToolbarPanel { Size = new Size(326, 44), Visible = false };
ModernToolButton saveBtn = new ModernToolButton { LabelText = "Сохранить (Ctrl+S)", Size = new Size(136, 32), Location = new Point(6, 6) };
saveBtn.Click += (s, e) => SaveToFile();
hToolbar.Controls.Add(saveBtn);
ModernToolButton copyBtn = new ModernToolButton { LabelText = "Копировать (Ctrl+C)", Size = new Size(142, 32), Location = new Point(146, 6) };
copyBtn.Click += (s, e) => CopyToClipboard();
hToolbar.Controls.Add(copyBtn);
ModernToolButton closeBtn = new ModernToolButton { ToolId = "close", Size = new Size(32, 32), Location = new Point(292, 6) };
closeBtn.Click += (s, e) => this.Close();
hToolbar.Controls.Add(closeBtn);
this.Controls.Add(hToolbar);
SetCaptureMode("region");
UpdatePaletteSelection();
SelectTool("hand");
}
private void SetCaptureMode(string mode)
{
captureMode = mode;
foreach (var kv in modeButtons) { kv.Value.IsSelected = (kv.Key == mode); kv.Value.Invalidate(); }
if (mode == "fullscreen")
{
selectionRect = new Rectangle(0, 0, this.ClientSize.Width, this.ClientSize.Height);
selectionDone = true;
SetTopToolbarAnimated(false);
PositionToolbars();
}
else if (mode == "window")
{
selectionRect = Rectangle.Empty;
selectionDone = false;
HideEditToolbars();
this.Cursor = Cursors.Hand;
}
else
{
hoveredWindowRect = Rectangle.Empty;
this.Cursor = Cursors.Cross;
}
this.Invalidate();
}
private void HideEditToolbars()
{
vToolbar.Visible = false;
gaussToolbar.Visible = false; hasGaussTarget = false;
sizeToolbar.Visible = false; hasSizeTarget = false;
colorToolbar.Visible = false; hasColorTarget = false;
hToolbar.Visible = false;
}
private void SelectTool(string toolId)
{
currentTool = toolId;
colorPaletteOpen = false;
foreach (var kv in toolButtons) { kv.Value.IsSelected = (kv.Key == toolId); kv.Value.Invalidate(); }
UpdateSizeToolbarState();
if (selectionDone) PositionToolbars();
this.Invalidate();
}
private void SelectSizePreset(int idx) { penWidth = penPresets[idx]; UpdateSizeToolbarState(); SaveSettings(); this.Invalidate(); }
private void UpdateSizeToolbarState()
{
if (sizeButtons.Count < 5) return;
int bestIdx = 0, minDiff = int.MaxValue;
for (int i = 0; i < penPresets.Length; i++)
{
int diff = Math.Abs(penPresets[i] - penWidth);
if (diff < minDiff) { minDiff = diff; bestIdx = i; }
}
for (int i = 0; i < sizeButtons.Count; i++) { sizeButtons[i].IsSelected = (i == bestIdx); sizeButtons[i].Invalidate(); }
}
private void ToggleColorPalette() { colorPaletteOpen = !colorPaletteOpen; if (selectionDone) PositionToolbars(); }
private void ApplyPickedColor(Color c)
{
currentColor = c; colorBtn.SwatchColor = currentColor; colorBtn.Invalidate();
UpdatePaletteSelection(); colorPaletteOpen = false; SaveSettings();
if (selectionDone) PositionToolbars();
}
private void UpdatePaletteSelection()
{
foreach (var btn in paletteButtons) { btn.IsSelected = (btn.SwatchColor.ToArgb() == currentColor.ToArgb()); btn.Invalidate(); }
}
private void ChooseCustomColor()
{
colorPaletteOpen = false;
if (selectionDone) PositionToolbars();
using (ColorDialog cd = new ColorDialog { Color = currentColor, FullOpen = true })
if (cd.ShowDialog() == DialogResult.OK) ApplyPickedColor(cd.Color);
}
private void PositionToolbars()
{
if (!selectionDone) return;
SetTopToolbarAnimated(false);
int margin = 10;
bool placeRight = (selectionRect.Right + margin + vToolbar.Width <= this.ClientSize.Width);
int vx = placeRight ? (selectionRect.Right + margin) : Math.Max(margin, selectionRect.Left - vToolbar.Width - margin);
if (selectionRect.Width >= this.ClientSize.Width - 20) vx = this.ClientSize.Width - vToolbar.Width - margin;
int vy = Math.Max(margin, Math.Min(selectionRect.Bottom - vToolbar.Height, this.ClientSize.Height - vToolbar.Height - margin));
vToolbar.Location = new Point(vx, vy);
vToolbar.Visible = true;
vToolbar.BringToFront();
int offsetDir = placeRight ? -16 : 16;
if (colorPaletteOpen)
{
gaussToolbar.Visible = false; hasGaussTarget = false;
sizeToolbar.Visible = false; hasSizeTarget = false;
int cy = Math.Min(vy + colorBtn.Top - 6, this.ClientSize.Height - colorToolbar.Height - margin);
int cx = placeRight ? (vx + vToolbar.Width + 6) : (vx - colorToolbar.Width - 6);
if (cx + colorToolbar.Width > this.ClientSize.Width - margin) cx = vx - colorToolbar.Width - 6;
if (cx < margin) cx = vx + vToolbar.Width + 6;
targetColorLoc = new Point(cx, cy);
if (!colorToolbar.Visible || !hasColorTarget) { colorToolbar.Location = new Point(cx + offsetDir, cy); colorToolbar.Visible = true; }
hasColorTarget = true;
colorToolbar.BringToFront();
}
else if (currentTool == "hand")
{
colorToolbar.Visible = false; hasColorTarget = false;
gaussToolbar.Visible = false; hasGaussTarget = false;
sizeToolbar.Visible = false; hasSizeTarget = false;
}
else if (currentTool == "blur" || currentTool == "gauss")
{
colorToolbar.Visible = false; hasColorTarget = false;
sizeToolbar.Visible = false; hasSizeTarget = false;
int gy = vy + toolButtons["blur"].Top - 6;
int gx = placeRight ? (vx + vToolbar.Width + 6) : (vx - gaussToolbar.Width - 6);
if (gx + gaussToolbar.Width > this.ClientSize.Width - margin) gx = vx - gaussToolbar.Width - 6;
if (gx < margin) gx = vx + vToolbar.Width + 6;
targetGaussLoc = new Point(gx, gy);
if (!gaussToolbar.Visible || !hasGaussTarget) { gaussToolbar.Location = new Point(gx + offsetDir, gy); gaussToolbar.Visible = true; }
hasGaussTarget = true;
gaussToolbar.BringToFront();
}
else if (toolButtons.ContainsKey(currentTool))
{
colorToolbar.Visible = false; hasColorTarget = false;
ModernToolButton activeBtn = toolButtons[currentTool];
int sy = vy + activeBtn.Top - 6;
int sx = placeRight ? (vx + vToolbar.Width + 6) : (vx - sizeToolbar.Width - 6);
if (sx + sizeToolbar.Width > this.ClientSize.Width - margin) sx = vx - sizeToolbar.Width - 6;
if (sx < margin) sx = vx + vToolbar.Width + 6;
targetSizeLoc = new Point(sx, sy);
if (!sizeToolbar.Visible || !hasSizeTarget)
{
int startY = gaussToolbar.Visible ? gaussToolbar.Top : sy;
sizeToolbar.Location = new Point(sx + offsetDir, startY);
sizeToolbar.Visible = true;
}
gaussToolbar.Visible = false; hasGaussTarget = false;
hasSizeTarget = true;
sizeToolbar.BringToFront();
}
int hx = Math.Max(margin, Math.Min(selectionRect.Right - hToolbar.Width, this.ClientSize.Width - hToolbar.Width - margin));
int hy = selectionRect.Bottom + margin;
if (hy + hToolbar.Height > this.ClientSize.Height) hy = selectionRect.Top - hToolbar.Height - margin;
if (selectionRect.Height >= this.ClientSize.Height - 20) hy = this.ClientSize.Height - hToolbar.Height - margin;
hToolbar.Location = new Point(hx, Math.Max(margin, hy));
hToolbar.Visible = true;
hToolbar.BringToFront();
}
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Escape)
            {
                this.Close();
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

}
}