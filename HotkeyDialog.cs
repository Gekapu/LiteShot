using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace LiteShot
{
    public class HotkeyDialog : Form
    {
        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int vKey);

        private List<Keys> recordedKeys = new List<Keys>();
        private int peakCount = 0;
        private Panel keyCard;
        private Timer pollTimer;
        private Point dragStart;
        private bool isDragging = false;

        public HotkeyDialog()
        {
            AppSettings.IsRecordingHotkey = true;
            recordedKeys = new List<Keys>(AppSettings.HotkeyCombo);

            this.Size = new Size(370, 210);
            this.StartPosition = FormStartPosition.CenterScreen;
            this.FormBorderStyle = FormBorderStyle.None;
            this.BackColor = Color.FromArgb(28, 28, 32);
            this.DoubleBuffered = true;
            this.TopMost = true;
            this.ShowInTaskbar = false;

            using (GraphicsPath rp = ModernToolButton.GetRoundedRect(new Rectangle(0, 0, Width, Height), 12))
                this.Region = new Region(rp);

            ModernToolButton closeBtn = new ModernToolButton { ToolId = "close", Size = new Size(28, 28), Location = new Point(Width - 38, 10) };
            closeBtn.Click += (s, e) => this.Close();
            this.Controls.Add(closeBtn);

            keyCard = new Panel { Size = new Size(322, 48), Location = new Point(24, 72), BackColor = Color.FromArgb(40, 40, 46) };
            using (GraphicsPath kp = ModernToolButton.GetRoundedRect(new Rectangle(0, 0, keyCard.Width, keyCard.Height), 8))
                keyCard.Region = new Region(kp);
            keyCard.Paint += (s, e) =>
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (GraphicsPath path = ModernToolButton.GetRoundedRect(new Rectangle(0, 0, keyCard.Width - 1, keyCard.Height - 1), 8))
                using (Pen border = new Pen(Color.FromArgb(0, 120, 212), 1.5f))
                    g.DrawPath(border, path);

                string text = AppSettings.FormatCombo(recordedKeys);
                using (Font f = new Font("Segoe UI", 11f, FontStyle.Bold))
                    TextRenderer.DrawText(g, text, f, keyCard.ClientRectangle, Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            };
            this.Controls.Add(keyCard);

            ModernToolButton saveBtn = new ModernToolButton { LabelText = "Сохранить", IsSelected = true, Size = new Size(120, 34), Location = new Point(226, 146) };
            saveBtn.Click += (s, e) =>
            {
                if (recordedKeys.Count > 0)
                {
                    AppSettings.HotkeyCombo = new List<Keys>(recordedKeys);
                    AppSettings.Save();
                    this.DialogResult = DialogResult.OK;
                }
                this.Close();
            };
            this.Controls.Add(saveBtn);

            pollTimer = new Timer { Interval = 15 };
            pollTimer.Tick += (s, e) => PollKeys();
            pollTimer.Start();
        }

        private void PollKeys()
        {
            List<Keys> currentDown = new List<Keys>();

            // Собираем модификаторы в красивом порядке
            if ((GetAsyncKeyState(0x11) & 0x8000) != 0) currentDown.Add(Keys.ControlKey);
            if ((GetAsyncKeyState(0x12) & 0x8000) != 0) currentDown.Add(Keys.Menu);
            if ((GetAsyncKeyState(0x10) & 0x8000) != 0) currentDown.Add(Keys.ShiftKey);
            if ((GetAsyncKeyState(0x5B) & 0x8000) != 0 || (GetAsyncKeyState(0x5C) & 0x8000) != 0) currentDown.Add(Keys.LWin);

            // Собираем все остальные нажатые клавиши (до 4 штук суммарно)
            for (int vk = 8; vk <= 254; vk++)
            {
                if (vk == 0x10 || vk == 0x11 || vk == 0x12 ||
                    vk == 0xA0 || vk == 0xA1 || vk == 0xA2 || vk == 0xA3 || vk == 0xA4 || vk == 0xA5 ||
                    vk == 0x5B || vk == 0x5C || vk == 0x01 || vk == 0x02 || vk == 0x04)
                    continue;

                if ((GetAsyncKeyState(vk) & 0x8000) != 0)
                {
                    if (currentDown.Count < 4)
                        currentDown.Add((Keys)vk);
                }
            }

            if (currentDown.Count == 0)
            {
                // Все клавиши отпущены — сбрасываем счетчик пика для следующей попытки
                peakCount = 0;
            }
            else if (currentDown.Count >= peakCount)
            {
                // Фиксируем максимальный аккорд (не стирается при отпускании одной из кнопок)
                peakCount = currentDown.Count;
                recordedKeys = currentDown;
                keyCard.Invalidate();
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath path = ModernToolButton.GetRoundedRect(new Rectangle(0, 0, Width - 1, Height - 1), 12))
            using (Pen border = new Pen(Color.FromArgb(65, 65, 74), 1.2f))
                g.DrawPath(border, path);

            using (Font titleFont = new Font("Segoe UI", 10.5f, FontStyle.Bold))
                TextRenderer.DrawText(g, "Горячая клавиша", titleFont, new Point(24, 15), Color.White);

            using (Font subFont = new Font("Segoe UI", 8.8f))
                TextRenderer.DrawText(g, "Зажмите любую клавишу или комбинацию (до 4 кнопок):", subFont, new Point(24, 44), Color.FromArgb(170, 170, 180));
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left) { isDragging = true; dragStart = e.Location; }
            base.OnMouseDown(e);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (isDragging) this.Location = new Point(this.Left + e.X - dragStart.X, this.Top + e.Y - dragStart.Y);
            base.OnMouseMove(e);
        }

        protected override void OnMouseUp(MouseEventArgs e) { isDragging = false; base.OnMouseUp(e); }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            pollTimer.Stop();
            pollTimer.Dispose();
            AppSettings.IsRecordingHotkey = false;
            base.OnFormClosed(e);
        }
    }
}
