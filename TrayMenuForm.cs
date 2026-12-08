using System.Collections.Generic;
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;

namespace LiteShot
{
    public class TrayMenuForm : Form
    {
        private Action onSettingsChanged;
        private Action onToggleAdmin;
        private Action onExit;
        private bool isAdmin;

        public TrayMenuForm(bool isAdminNow, Action settingsChanged, Action toggleAdmin, Action exitApp)
        {
            this.isAdmin = isAdminNow;
            this.onSettingsChanged = settingsChanged;
            this.onToggleAdmin = toggleAdmin;
            this.onExit = exitApp;

            this.FormBorderStyle = FormBorderStyle.None;
            this.StartPosition = FormStartPosition.Manual;
            this.ShowInTaskbar = false;
            this.TopMost = true;
            this.BackColor = Color.FromArgb(30, 30, 34);
            this.DoubleBuffered = true;
            this.Size = new Size(292, 260);

            BuildItems();
            this.Deactivate += (s, e) => this.Close();
        }

        private void BuildItems()
        {
            ToolTip tt = new ToolTip();
            int y = 10;

            AddSectionHeader("УПРАВЛЕНИЕ", y);
            y += 19;

            AddRow("hotkey", "Горячая клавиша", null, AppSettings.FormatHotkey(), false, false, y, null, () =>
            {
                this.Hide();
                using (HotkeyDialog dlg = new HotkeyDialog())
                {
                    if (dlg.ShowDialog() == DialogResult.OK && onSettingsChanged != null)
                        onSettingsChanged();
                }
                this.Close();
            });
            y += 35;

            AddRow("admin", "Запускать от имени админа", null, null, isAdmin, false, y, null, () =>
            {
                this.Close();
                if (onToggleAdmin != null) onToggleAdmin();
            });
                        y += 35;

            bool isAutoStart = AppSettings.IsAutoStartEnabled();
            AddRow("admin", "Запускать вместе с Windows", null, null, isAutoStart, false, y, null, () =>
            {
                AppSettings.SetAutoStart(!isAutoStart, isAdmin);
                this.Close();
            });
            y += 39;

            AddSeparator(y);
            y += 9;

            AddSectionHeader("СОХРАНЕНИЕ", y);
            y += 19;

            bool isAsk = string.IsNullOrEmpty(AppSettings.DefaultSaveFolder);

            AddRow("radio", "Спрашивать каждый раз", null, null, isAsk, false, y, null, () =>
            {
                AppSettings.DefaultSaveFolder = "";
                AppSettings.Save();
                if (onSettingsChanged != null) onSettingsChanged();
                this.Close();
            });
            y += 35;

            string folderName = isAsk ? null : Path.GetFileName(AppSettings.DefaultSaveFolder.TrimEnd('\\', '/'));
            if (!isAsk && string.IsNullOrEmpty(folderName)) folderName = AppSettings.DefaultSaveFolder;

            string subLine = isAsk ? "Нажмите, чтобы выбрать папку" : "Папка: " + folderName;
            string fullTip = isAsk ? "Выбрать папку по умолчанию" : AppSettings.DefaultSaveFolder;

            AddRow("radio", "В папку по умолчанию", subLine, null, !isAsk, false, y, new KeyValuePair<ToolTip, string>(tt, fullTip), () =>
            {
                this.Hide();
                using (FolderPickerDialog fbd = new FolderPickerDialog(AppSettings.DefaultSaveFolder)) { if (fbd.ShowDialog() == DialogResult.OK)
                    {
                        AppSettings.DefaultSaveFolder = fbd.SelectedPath;
                        AppSettings.Save();
                        if (onSettingsChanged != null) onSettingsChanged();
                    }
                }
                this.Close();
            });
            y += (!isAsk ? 46 : 42);

            AddSeparator(y);
            y += 9;

            AddRow("exit", "Закрыть программу", null, null, false, true, y, null, () =>
            {
                this.Close();
                if (onExit != null) onExit();
            });
            y += 40;

            this.Height = y + 4;
            using (GraphicsPath rp = ModernToolButton.GetRoundedRect(new Rectangle(0, 0, Width, Height), 10))
                this.Region = new Region(rp);
        }

        private void AddSectionHeader(string title, int y)
        {
            Label lbl = new Label
            {
                Text = title,
                Location = new Point(14, y),
                AutoSize = true,
                Font = new Font("Segoe UI", 7.2f, FontStyle.Bold),
                ForeColor = Color.FromArgb(128, 128, 140)
            };
            this.Controls.Add(lbl);
        }

        private void AddRow(string iconType, string title, string subTitle, string rightBadge, bool isChecked, bool isDanger, int y, object tipPair, Action onClick)
        {
            int h = string.IsNullOrEmpty(subTitle) ? 33 : 42;
            TrayMenuItemRow row = new TrayMenuItemRow(iconType, title, subTitle, rightBadge, isChecked, isDanger)
            {
                Location = new Point(6, y),
                Size = new Size(Width - 12, h)
            };
            if (tipPair is System.Collections.Generic.KeyValuePair<ToolTip, string>)
            {
                var kv = (System.Collections.Generic.KeyValuePair<ToolTip, string>)tipPair;
                kv.Key.SetToolTip(row, kv.Value);
            }
            row.Click += (s, e) => onClick();
            this.Controls.Add(row);
        }

        private void AddSeparator(int y)
        {
            Panel sep = new Panel
            {
                Location = new Point(14, y),
                Size = new Size(Width - 28, 1),
                BackColor = Color.FromArgb(50, 50, 58)
            };
            this.Controls.Add(sep);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath path = ModernToolButton.GetRoundedRect(new Rectangle(0, 0, Width - 1, Height - 1), 10))
            using (Pen border = new Pen(Color.FromArgb(58, 58, 66), 1f))
                g.DrawPath(border, path);
        }
    }

    public class TrayMenuItemRow : Control
    {
        private bool hovered = false;
        private string iconType;
        private string title;
        private string subTitle;
        private string rightBadge;
        private bool isChecked;
        private bool isDanger;

        public TrayMenuItemRow(string iconType, string title, string subTitle, string rightBadge, bool isChecked, bool isDanger)
        {
            this.iconType = iconType;
            this.title = title;
            this.subTitle = subTitle;
            this.rightBadge = rightBadge;
            this.isChecked = isChecked;
            this.isDanger = isDanger;

            this.SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor, true);
            this.BackColor = Color.Transparent;
            this.Cursor = Cursors.Hand;
        }

        protected override void OnMouseEnter(EventArgs e) { hovered = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hovered = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            if (hovered)
            {
                Color hoverBg = isDanger ? Color.FromArgb(50, 220, 53, 69) : Color.FromArgb(48, 48, 56);
                using (GraphicsPath p = ModernToolButton.GetRoundedRect(new Rectangle(0, 0, Width - 1, Height - 1), 7))
                using (SolidBrush b = new SolidBrush(hoverBg))
                    g.FillPath(b, p);
            }

            int icX = 16, icY = string.IsNullOrEmpty(subTitle) ? (Height / 2) : 14;
            Color accent = Color.FromArgb(0, 120, 212);
            Color fg = isDanger && hovered ? Color.FromArgb(255, 110, 110) : Color.FromArgb(240, 240, 245);

            if (iconType == "radio")
            {
                Rectangle r = new Rectangle(icX - 6, icY - 6, 12, 12);
                using (Pen p = new Pen(isChecked ? accent : Color.FromArgb(130, 130, 140), 1.5f)) g.DrawEllipse(p, r);
                if (isChecked) { using (SolidBrush b = new SolidBrush(accent)) g.FillEllipse(b, icX - 3, icY - 3, 6, 6); }
            }
            else if (iconType == "admin")
            {
                Rectangle box = new Rectangle(icX - 6, icY - 6, 12, 12);
                using (GraphicsPath bp = ModernToolButton.GetRoundedRect(box, 3))
                {
                    if (isChecked)
                    {
                        using (SolidBrush b = new SolidBrush(accent)) g.FillPath(b, bp);
                        using (Pen cp = new Pen(Color.White, 1.6f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                        {
                            g.DrawLine(cp, icX - 3, icY, icX - 1, icY + 3);
                            g.DrawLine(cp, icX - 1, icY + 3, icX + 4, icY - 3);
                        }
                    }
                    else { using (Pen p = new Pen(Color.FromArgb(130, 130, 140), 1.4f)) g.DrawPath(p, bp); }
                }
            }
            else if (iconType == "hotkey")
            {
                using (Pen p = new Pen(Color.FromArgb(190, 190, 200), 1.4f))
                {
                    g.DrawRectangle(p, icX - 7, icY - 5, 14, 10);
                    g.DrawLine(p, icX - 4, icY + 2, icX + 4, icY + 2);
                }
            }
            else if (iconType == "exit")
            {
                using (Pen p = new Pen(isDanger && hovered ? Color.FromArgb(255, 110, 110) : Color.FromArgb(190, 190, 200), 1.6f) { StartCap = LineCap.Round })
                {
g.DrawLine(p, icX - 4, icY - 4, icX + 4, icY + 4);
g.DrawLine(p, icX + 4, icY - 4, icX - 4, icY + 4);
}
}
int textRightLimit = Width - 10;
if (!string.IsNullOrEmpty(rightBadge))
{
using (Font bf = new Font("Segoe UI", 8f, FontStyle.Regular))
{
Size sz = TextRenderer.MeasureText(rightBadge, bf);
int bw = Math.Min(115, sz.Width + 12);
int bh = 20;
Rectangle badgeRect = new Rectangle(Width - bw - 8, (Height - bh) / 2, bw, bh);
textRightLimit = badgeRect.Left - 6;
using (GraphicsPath bp = ModernToolButton.GetRoundedRect(badgeRect, 5))
using (SolidBrush bb = new SolidBrush(Color.FromArgb(44, 44, 52)))
using (Pen bpen = new Pen(Color.FromArgb(65, 65, 75), 1f))
{
g.FillPath(bb, bp);
g.DrawPath(bpen, bp);
}
TextRenderer.DrawText(g, rightBadge, bf, badgeRect, Color.FromArgb(200, 205, 215), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
}
}
if (string.IsNullOrEmpty(subTitle))
{
using (Font f = new Font("Segoe UI", 9.1f, FontStyle.Regular))
TextRenderer.DrawText(g, title, f, new Rectangle(32, 0, textRightLimit - 32, Height), fg, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
}
else
{
using (Font f = new Font("Segoe UI", 9.1f, FontStyle.Regular))
TextRenderer.DrawText(g, title, f, new Rectangle(32, 4, textRightLimit - 32, 18), fg, TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.EndEllipsis);
using (Font sf = new Font("Segoe UI", 7.8f, FontStyle.Regular))
TextRenderer.DrawText(g, subTitle, sf, new Rectangle(32, 22, textRightLimit - 32, 16), isChecked ? Color.FromArgb(90, 175, 250) : Color.FromArgb(145, 145, 155), TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.EndEllipsis);
}
}
}
}