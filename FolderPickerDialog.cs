using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;

namespace LiteShot
{
    public class FolderPickerDialog : Form
    {
        public string SelectedPath { get; private set; }
        private string currentPath;
        private Panel folderListPanel;
        private Label pathLabel;
        private Point dragStart;
        private bool isDragging = false;

        public FolderPickerDialog(string initialPath)
        {
            if (!string.IsNullOrEmpty(initialPath) && Directory.Exists(initialPath))
                currentPath = initialPath;
            else
                currentPath = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);

            this.Size = new Size(560, 410);
            this.StartPosition = FormStartPosition.CenterScreen;
            this.FormBorderStyle = FormBorderStyle.None;
            this.BackColor = Color.FromArgb(28, 28, 32);
            this.DoubleBuffered = true;
            this.TopMost = true;
            this.ShowInTaskbar = false;

            using (GraphicsPath rp = ModernToolButton.GetRoundedRect(new Rectangle(0, 0, Width, Height), 12))
                this.Region = new Region(rp);

            InitUI();
            LoadDirectory(currentPath);
        }

        private void InitUI()
        {
            ModernToolButton closeBtn = new ModernToolButton { ToolId = "close", Size = new Size(28, 28), Location = new Point(Width - 38, 10) };
            closeBtn.Click += (s, e) => this.Close();
            this.Controls.Add(closeBtn);

            // Кнопка "Наверх"
            ModernToolButton upBtn = new ModernToolButton { LabelText = "↑", Size = new Size(32, 30), Location = new Point(16, 46) };
            upBtn.Click += (s, e) => GoUp();
            this.Controls.Add(upBtn);

            // Строка текущего пути
            Panel pathBox = new Panel { Location = new Point(54, 46), Size = new Size(396, 30), BackColor = Color.FromArgb(38, 38, 44) };
            using (GraphicsPath pp = ModernToolButton.GetRoundedRect(new Rectangle(0, 0, pathBox.Width, pathBox.Height), 6))
                pathBox.Region = new Region(pp);

            pathLabel = new Label
            {
                Location = new Point(10, 0),
                Size = new Size(376, 30),
                ForeColor = Color.FromArgb(220, 220, 230),
                Font = new Font("Segoe UI", 8.8f),
                TextAlign = ContentAlignment.MiddleLeft,
                AutoEllipsis = true
            };
            pathBox.Controls.Add(pathLabel);
            this.Controls.Add(pathBox);

            // Кнопка "Новая папка"
            ModernToolButton newFolderBtn = new ModernToolButton { LabelText = "+ Папка", Size = new Size(88, 30), Location = new Point(456, 46) };
            newFolderBtn.Click += (s, e) => CreateNewFolder();
            this.Controls.Add(newFolderBtn);

            // Левая колонка быстрого доступа
            Panel sidePanel = new Panel { Location = new Point(16, 86), Size = new Size(154, 264), BackColor = Color.FromArgb(34, 34, 39) };
            using (GraphicsPath sp = ModernToolButton.GetRoundedRect(new Rectangle(0, 0, sidePanel.Width, sidePanel.Height), 8))
                sidePanel.Region = new Region(sp);

            int sy = 6;
            AddQuickLink(sidePanel, "Рабочий стол", Environment.GetFolderPath(Environment.SpecialFolder.Desktop), ref sy);
            AddQuickLink(sidePanel, "Изображения", Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), ref sy);
            AddQuickLink(sidePanel, "Документы", Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), ref sy);
            AddQuickLink(sidePanel, "Загрузки", Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads"), ref sy);

            Panel sep = new Panel { Location = new Point(10, sy + 4), Size = new Size(sidePanel.Width - 20, 1), BackColor = Color.FromArgb(54, 54, 62) };
            sidePanel.Controls.Add(sep);
            sy += 12;

            foreach (DriveInfo d in DriveInfo.GetDrives())
            {
                if (d.IsReady && sy < 235)
                {
                    AddQuickLink(sidePanel, "Диск (" + d.Name.TrimEnd('\\') + ")", d.RootDirectory.FullName, ref sy);
                }
            }
            this.Controls.Add(sidePanel);

            // Правая область списка папок
            Panel listContainer = new Panel { Location = new Point(178, 86), Size = new Size(366, 264), BackColor = Color.FromArgb(34, 34, 39) };
            using (GraphicsPath lp = ModernToolButton.GetRoundedRect(new Rectangle(0, 0, listContainer.Width, listContainer.Height), 8))
                listContainer.Region = new Region(lp);

            folderListPanel = new Panel
            {
                Location = new Point(4, 4),
                Size = new Size(358, 256),
                AutoScroll = true,
                BackColor = Color.FromArgb(34, 34, 39)
            };
            listContainer.Controls.Add(folderListPanel);
            this.Controls.Add(listContainer);

            // Нижние кнопки
            ModernToolButton cancelBtn = new ModernToolButton { LabelText = "Отмена", Size = new Size(92, 34), Location = new Point(322, 362) };
            cancelBtn.Click += (s, e) => this.Close();
            this.Controls.Add(cancelBtn);

            ModernToolButton selectBtn = new ModernToolButton { LabelText = "Выбрать папку", IsSelected = true, Size = new Size(124, 34), Location = new Point(420, 362) };
            selectBtn.Click += (s, e) =>
            {
                SelectedPath = currentPath;
                this.DialogResult = DialogResult.OK;
                this.Close();
            };
            this.Controls.Add(selectBtn);
        }
        private void AddQuickLink(Panel parent, string name, string path, ref int y)
        {
            if (string.IsNullOrEmpty(path) || !Directory.Exists(path)) return;
            FolderRowItem item = new FolderRowItem(name, true)
            {
                Location = new Point(5, y),
                Size = new Size(parent.Width - 10, 28)
            };
            item.Click += (s, e) => LoadDirectory(path);
            parent.Controls.Add(item);
            y += 30;
        }

        private void GoUp()
        {
            try
            {
                DirectoryInfo parent = Directory.GetParent(currentPath);
                if (parent != null)
                    LoadDirectory(parent.FullName);
            }
            catch { }
        }

        private void CreateNewFolder()
        {
            string name = AskNewFolderName();
            if (string.IsNullOrEmpty(name)) return;
            try
            {
                string full = Path.Combine(currentPath, name);
                Directory.CreateDirectory(full);
                LoadDirectory(full);
            }
            catch { }
        }

        private string AskNewFolderName()
        {
            using (Form prompt = new Form())
            {
                prompt.Size = new Size(310, 145);
                prompt.StartPosition = FormStartPosition.CenterParent;
                prompt.FormBorderStyle = FormBorderStyle.None;
                prompt.BackColor = Color.FromArgb(36, 36, 42);
                prompt.TopMost = true;
                using (GraphicsPath rp = ModernToolButton.GetRoundedRect(new Rectangle(0, 0, prompt.Width, prompt.Height), 10))
                    prompt.Region = new Region(rp);

                Label lbl = new Label { Text = "Имя новой папки:", Location = new Point(18, 14), AutoSize = true, ForeColor = Color.White, Font = new Font("Segoe UI", 9.5f, FontStyle.Bold) };
                prompt.Controls.Add(lbl);

                TextBox tb = new TextBox
                {
                    Text = "Скриншоты",
                    Location = new Point(18, 44),
                    Size = new Size(274, 26),
                    BackColor = Color.FromArgb(48, 48, 56),
                    ForeColor = Color.White,
                    BorderStyle = BorderStyle.FixedSingle,
                    Font = new Font("Segoe UI", 10f)
                };
                prompt.Controls.Add(tb);

                string result = null;
                ModernToolButton ok = new ModernToolButton { LabelText = "Создать", IsSelected = true, Size = new Size(96, 30), Location = new Point(196, 94) };
                ok.Click += (s, e) => { result = tb.Text.Trim(); prompt.Close(); };
                prompt.Controls.Add(ok);

                ModernToolButton cancel = new ModernToolButton { LabelText = "Отмена", Size = new Size(84, 30), Location = new Point(106, 94) };
                cancel.Click += (s, e) => prompt.Close();
                prompt.Controls.Add(cancel);

                tb.KeyDown += (s, e) =>
                {
                    if (e.KeyCode == Keys.Enter) { result = tb.Text.Trim(); prompt.Close(); }
                    else if (e.KeyCode == Keys.Escape) prompt.Close();
                };

                prompt.ShowDialog(this);
                return result;
            }
        }

        private void LoadDirectory(string path)
        {
            try
            {
                string[] dirs = Directory.GetDirectories(path);
                Array.Sort(dirs, StringComparer.OrdinalIgnoreCase);

                currentPath = path;
                pathLabel.Text = currentPath;

                folderListPanel.SuspendLayout();
                folderListPanel.Controls.Clear();

                int y = 2;
                int rowW = folderListPanel.Width - 22;

                if (dirs.Length == 0)
                {
                    Label empty = new Label
                    {
                        Text = "В этой папке нет подпапок",
                        Location = new Point(10, 14),
                        AutoSize = true,
                        ForeColor = Color.FromArgb(130, 130, 140),
                        Font = new Font("Segoe UI", 9f)
                    };
                    folderListPanel.Controls.Add(empty);
                }
                else
                {
                    foreach (string d in dirs)
                    {
                        DirectoryInfo di = new DirectoryInfo(d);
                        if ((di.Attributes & FileAttributes.Hidden) != 0 || (di.Attributes & FileAttributes.System) != 0)
                            continue;

                        string targetDir = d;
                        FolderRowItem row = new FolderRowItem(di.Name, false)
                        {
                            Location = new Point(4, y),
                            Size = new Size(rowW, 30)
                        };
                        row.Click += (s, e) => LoadDirectory(targetDir);
                        folderListPanel.Controls.Add(row);
                        y += 32;
                    }
                }
                folderListPanel.ResumeLayout();
            }
            catch { }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath path = ModernToolButton.GetRoundedRect(new Rectangle(0, 0, Width - 1, Height - 1), 12))
            using (Pen border = new Pen(Color.FromArgb(62, 62, 70), 1.2f))
                g.DrawPath(border, path);

            using (Font titleFont = new Font("Segoe UI", 10.5f, FontStyle.Bold))
                TextRenderer.DrawText(g, "Выбор папки для скриншотов", titleFont, new Point(16, 14), Color.White);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && e.Y < 42) { isDragging = true; dragStart = e.Location; }
            base.OnMouseDown(e);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (isDragging) this.Location = new Point(this.Left + e.X - dragStart.X, this.Top + e.Y - dragStart.Y);
            base.OnMouseMove(e);
        }

        protected override void OnMouseUp(MouseEventArgs e) { isDragging = false; base.OnMouseUp(e); }
    }

    public class FolderRowItem : Control
    {
        private bool hovered = false;
        private string folderName;
        private bool isQuick;

        public FolderRowItem(string name, bool quick)
        {
            this.folderName = name;
            this.isQuick = quick;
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
                using (GraphicsPath p = ModernToolButton.GetRoundedRect(new Rectangle(0, 0, Width - 1, Height - 1), 6))
                using (SolidBrush b = new SolidBrush(Color.FromArgb(52, 52, 60)))
                    g.FillPath(b, p);
            }

            // Векторная иконка папки Windows 11
            int ix = 10, iy = (Height - 12) / 2;
            using (SolidBrush fb = new SolidBrush(isQuick ? Color.FromArgb(0, 120, 212) : Color.FromArgb(245, 195, 66)))
            {
                g.FillRectangle(fb, ix, iy + 2, 14, 10);
                g.FillRectangle(fb, ix, iy, 6, 3);
            }

            using (Font f = new Font("Segoe UI", isQuick ? 8.6f : 9.1f, FontStyle.Regular))
            {
                TextRenderer.DrawText(g, folderName, f, new Rectangle(30, 0, Width - 34, Height), Color.FromArgb(240, 240, 245), TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            }
        }
    }
}
