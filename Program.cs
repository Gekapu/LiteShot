using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Windows.Forms;
using Microsoft.Win32;

namespace LiteShot
{
    static class Program
    {
        [DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        [STAThread]
        static void Main()
        {
            SetProcessDPIAware();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new TrayAppContext());
        }
    }

    public static class AppSettings
    {
        public static List<Keys> HotkeyCombo = new List<Keys> { Keys.PrintScreen };
        public static string DefaultSaveFolder = "";
        public static bool RunAsAdminPref = false;
        public static bool IsRecordingHotkey = false;

        public static void Load()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\LiteShot"))
                {
                    if (key != null)
                    {
                        string comboStr = key.GetValue("HotkeyCombo", "").ToString();
                        if (!string.IsNullOrEmpty(comboStr))
                        {
                            List<Keys> loaded = new List<Keys>();
                            foreach (string part in comboStr.Split(','))
                            {
                                int code;
                                if (int.TryParse(part, out code) && code > 0)
                                    loaded.Add((Keys)code);
                            }
                            if (loaded.Count > 0) HotkeyCombo = loaded;
                        }
                        DefaultSaveFolder = key.GetValue("DefaultSaveFolder", "").ToString();
                        RunAsAdminPref = Convert.ToInt32(key.GetValue("RunAsAdminPref", 0)) == 1;
                    }
                }
            }
            catch { }
        }

        public static void Save()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(@"Software\LiteShot"))
                {
                    if (key != null)
                    {
                        List<string> codes = new List<string>();
                        foreach (Keys k in HotkeyCombo) codes.Add(((int)k).ToString());
                        key.SetValue("HotkeyCombo", string.Join(",", codes.ToArray()));
                        key.SetValue("DefaultSaveFolder", DefaultSaveFolder ?? "");
                        key.SetValue("RunAsAdminPref", RunAsAdminPref ? 1 : 0);
                    }
                }
            }
            catch { }
        }

        public static string KeyToNiceName(Keys k)
        {
            if (k == Keys.ControlKey) return "Ctrl";
            if (k == Keys.Menu) return "Alt";
            if (k == Keys.ShiftKey) return "Shift";
            if (k == Keys.LWin || k == Keys.RWin) return "Win";
            if (k == Keys.PrintScreen) return "PrintScreen";
            if (k == Keys.OemQuestion) return "/";
            if (k == Keys.Oemtilde) return "~";
            if (k == Keys.OemMinus) return "-";
            if (k == Keys.Oemplus) return "=";
            return k.ToString();
        }

        public static string FormatCombo(List<Keys> combo)
        {
            if (combo == null || combo.Count == 0) return "Нажмите клавиши...";
            List<string> names = new List<string>();
            foreach (Keys k in combo) names.Add(KeyToNiceName(k));
            return string.Join(" + ", names.ToArray());
        }

        public static string FormatHotkey() { return FormatCombo(HotkeyCombo); }
    public static string GetAppName() { return System.IO.Path.GetFileNameWithoutExtension(Application.ExecutablePath); }

        public static bool IsAutoStartEnabled()
        {
            try
            {
                var psi = new ProcessStartInfo("schtasks.exe", "/Query /TN " + (char)34 + GetAppName() + (char)34) { CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true };
                using (var pr = Process.Start(psi)) { pr.WaitForExit(); return pr.ExitCode == 0; }
            }
            catch { return false; }
        }

        public static void SetAutoStart(bool enable, bool asAdmin)
        {
            try
            {
                string q = ((char)34).ToString();
                string taskName = GetAppName();
                string args = enable
                    ? "/Create /F /TN " + q + taskName + q + " /TR " + q + "\\" + q + Application.ExecutablePath + "\\" + q + q + " /SC ONLOGON" + (asAdmin ? " /RL HIGHEST" : "")
                    : "/Delete /F /TN " + q + taskName + q;
                var psi = new ProcessStartInfo("schtasks.exe", args) { CreateNoWindow = true, UseShellExecute = false };
                using (var pr = Process.Start(psi)) { pr.WaitForExit(); }
            }
            catch { }
        }
    }
    public class TrayAppContext : ApplicationContext
    {
        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int vKey);
        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, IntPtr ProcessId);
        [DllImport("kernel32.dll")]
        private static extern uint GetCurrentThreadId();
        [DllImport("kernel32.dll")]
        private static extern bool SetProcessWorkingSetSize(IntPtr proc, int min, int max);
        [DllImport("user32.dll")]
        private static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool fAttach);
        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);
        [DllImport("user32.dll")]
        private static extern bool BringWindowToTop(IntPtr hWnd);
        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

        [DllImport("user32.dll")]
        private static extern IntPtr GetTopWindow(IntPtr hWnd);
        [DllImport("user32.dll")]
        private static extern IntPtr GetWindow(IntPtr hWnd, uint uCmd);
        [DllImport("user32.dll")]
        private static extern bool IsWindowVisible(IntPtr hWnd);
        [DllImport("user32.dll")]
        private static extern bool IsIconic(IntPtr hWnd);
        [DllImport("user32.dll", EntryPoint = "GetWindowLong")]
        private static extern int GetWindowLong(IntPtr hWnd, int nIndex);
        [StructLayout(LayoutKind.Sequential)] private struct WinRect { public int Left, Top, Right, Bottom; }
[DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr hwnd, int dwAttribute, out WinRect pvAttribute, int cbAttribute);
        [DllImport("dwmapi.dll")]
        private static extern int DwmGetWindowAttribute(IntPtr hwnd, int dwAttribute, out int pvAttribute, int cbAttribute);

        private static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);

        private NotifyIcon trayIcon;
        private KeyboardHook keyboardHook;
        private SnippingForm currentOverlay;
        private TrayMenuForm activeTrayMenu;
        private Timer hardwarePollTimer;
        private bool wasHotkeyDown = false;
        private long lastTriggerMs = 0;
        private Stopwatch triggerWatch = Stopwatch.StartNew();

        public TrayAppContext()
        {
            AppSettings.Load();

            if (AppSettings.RunAsAdminPref && !IsAdmin())
            {
                if (RelaunchWithElevation(true)) { Environment.Exit(0); return; }
                else { AppSettings.RunAsAdminPref = false; AppSettings.Save(); }
            }

            Icon appIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            trayIcon = new NotifyIcon()
            {
                Icon = appIcon,
                Text = "LiteShot (" + AppSettings.FormatHotkey() + ")",
                Visible = true
            };

            trayIcon.MouseClick += (s, e) =>
            {
                if (e.Button == MouseButtons.Left) StartCapture();
                else if (e.Button == MouseButtons.Right) ShowCustomTrayMenu();
            };

            keyboardHook = new KeyboardHook();
            keyboardHook.HotkeyPressed += StartCapture;

            hardwarePollTimer = new Timer { Interval = 35 };
            hardwarePollTimer.Tick += (s, e) =>
            {
                if (AppSettings.IsRecordingHotkey) return;
                bool isDown = IsComboPressedAsync();
                if (isDown && !wasHotkeyDown) StartCapture();
                wasHotkeyDown = isDown;
            };
                        hardwarePollTimer.Start();

            // Сразу ужимаем рабочий набор памяти после инициализации иконки трея
            GC.Collect();
            GC.WaitForPendingFinalizers();
            SetProcessWorkingSetSize(Process.GetCurrentProcess().Handle, -1, -1);
        }

        private void ShowCustomTrayMenu()
        {
            if (activeTrayMenu != null && !activeTrayMenu.IsDisposed)
            {
                activeTrayMenu.Close();
                return;
            }

            Point cursor = Cursor.Position;
            activeTrayMenu = new TrayMenuForm(
                IsAdmin(),
                () =>
                {
                    lastTriggerMs = triggerWatch.ElapsedMilliseconds;
                    trayIcon.Text = "LiteShot (" + AppSettings.FormatHotkey() + ")";
                },
                () => ToggleAdminMode(),
                () => ExitApp()
            );

            Rectangle workArea = Screen.GetWorkingArea(cursor);
            int x = Math.Min(cursor.X, workArea.Right - activeTrayMenu.Width - 6);
            int y = cursor.Y - activeTrayMenu.Height - 8;
            if (y < workArea.Top) y = workArea.Bottom - activeTrayMenu.Height - 8;
            activeTrayMenu.Location = new Point(Math.Max(workArea.Left + 6, x), y);
            activeTrayMenu.Show();
            SetForegroundWindow(activeTrayMenu.Handle);
            activeTrayMenu.Activate();
        }

        private List<Rectangle> GetVisibleWindowRects(Rectangle virtualBounds)
        {
            List<Rectangle> rects = new List<Rectangle>();
            IntPtr hWnd = GetTopWindow(IntPtr.Zero);
            while (hWnd != IntPtr.Zero)
            {
                if (IsWindowVisible(hWnd) && !IsIconic(hWnd))
                {
                    int exStyle = GetWindowLong(hWnd, -20);
                    bool isTool = (exStyle & 0x00000080) != 0;
                    bool isTransparent = (exStyle & 0x00000020) != 0;

                    int cloaked = 0;
                    DwmGetWindowAttribute(hWnd, 14, out cloaked, sizeof(int));

                    if (!isTool && !isTransparent && cloaked == 0)
                    {
                        WinRect wr; if (DwmGetWindowAttribute(hWnd, 9, out wr, Marshal.SizeOf(typeof(WinRect))) == 0) { Rectangle r = Rectangle.FromLTRB(wr.Left, wr.Top, wr.Right, wr.Bottom);
                            r.Offset(-virtualBounds.Left, -virtualBounds.Top);
                            r = Rectangle.Intersect(r, new Rectangle(0, 0, virtualBounds.Width, virtualBounds.Height));
                            if (r.Width > 40 && r.Height > 40)
                                rects.Add(r);
                        }
                    }
                }
                hWnd = GetWindow(hWnd, 2);
            }
            return rects;
        }

        public static bool IsComboPressedAsync()
        {
            if (AppSettings.HotkeyCombo == null || AppSettings.HotkeyCombo.Count == 0) return false;
            foreach (Keys k in AppSettings.HotkeyCombo)
            {
                if (k == Keys.LWin || k == Keys.RWin)
                {
                    if ((GetAsyncKeyState(0x5B) & 0x8000) == 0 && (GetAsyncKeyState(0x5C) & 0x8000) == 0) return false;
                }
                else if ((GetAsyncKeyState((int)k) & 0x8000) == 0) return false;
            }
            return true;
        }

        private bool IsAdmin()
        {
            using (WindowsIdentity id = WindowsIdentity.GetCurrent())
                return new WindowsPrincipal(id).IsInRole(WindowsBuiltInRole.Administrator);
        }

        private void ToggleAdminMode()
        {
            bool targetAdmin = !IsAdmin();
            AppSettings.RunAsAdminPref = targetAdmin;
            AppSettings.Save();
            if (AppSettings.IsAutoStartEnabled()) AppSettings.SetAutoStart(true, targetAdmin);
            if (RelaunchWithElevation(targetAdmin)) ExitApp();
            else { AppSettings.RunAsAdminPref = IsAdmin(); AppSettings.Save(); }
        }

        private bool RelaunchWithElevation(bool asAdmin)
        {
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo();
                if (asAdmin) { psi.FileName = Application.ExecutablePath; psi.Verb = "runas"; psi.UseShellExecute = true; }
                else { psi.FileName = "explorer.exe"; psi.Arguments = (char)34 + Application.ExecutablePath + (char)34; psi.UseShellExecute = true; }
                Process.Start(psi);
                return true;
            }
            catch { return false; }
        }

        private void StartCapture()
        {
            if (AppSettings.IsRecordingHotkey) return;
            long now = triggerWatch.ElapsedMilliseconds;
            if (now - lastTriggerMs < 350) return;
            lastTriggerMs = now;

            if (currentOverlay != null && !currentOverlay.IsDisposed) return;

            Rectangle bounds = SystemInformation.VirtualScreen;
            List<Rectangle> windows = GetVisibleWindowRects(bounds);

            Bitmap screenshot = new Bitmap(bounds.Width, bounds.Height, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(screenshot))
                g.CopyFromScreen(bounds.Left, bounds.Top, 0, 0, bounds.Size);

                        currentOverlay = new SnippingForm(screenshot, bounds, windows);
            currentOverlay.FormClosed += (s, e) =>
            {
                currentOverlay.Dispose();
                currentOverlay = null;
                GC.Collect();
                GC.WaitForPendingFinalizers();
                SetProcessWorkingSetSize(Process.GetCurrentProcess().Handle, -1, -1);
            };
            currentOverlay.Show();

            IntPtr fgWnd = GetForegroundWindow();
            uint fgThread = GetWindowThreadProcessId(fgWnd, IntPtr.Zero);
            uint curThread = GetCurrentThreadId();
            if (fgThread != curThread) AttachThreadInput(curThread, fgThread, true);

            SetWindowPos(currentOverlay.Handle, HWND_TOPMOST, bounds.Left, bounds.Top, bounds.Width, bounds.Height, 0x0040);
            BringWindowToTop(currentOverlay.Handle);
            SetForegroundWindow(currentOverlay.Handle);
            currentOverlay.Activate();

            if (fgThread != curThread) AttachThreadInput(curThread, fgThread, false);
        }

        private void ExitApp()
        {
            hardwarePollTimer.Stop();
            keyboardHook.Dispose();
            trayIcon.Visible = false;
            Application.Exit();
        }
    }

    public class KeyboardHook : IDisposable
    {
        private const int WH_KEYBOARD_LL = 13;
        private const int WM_KEYDOWN = 0x0100;
        private const int WM_SYSKEYDOWN = 0x0104;

        private delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);
        private LowLevelKeyboardProc _proc;
        private IntPtr _hookID = IntPtr.Zero;
        public event Action HotkeyPressed;

        public KeyboardHook()
        {
_proc = HookCallback;
using (Process curProcess = Process.GetCurrentProcess())
using (ProcessModule curModule = curProcess.MainModule)
_hookID = SetWindowsHookEx(WH_KEYBOARD_LL, _proc, GetModuleHandle(curModule.ModuleName), 0);
}
private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
{
if (!AppSettings.IsRecordingHotkey && nCode >= 0 && (wParam == (IntPtr)WM_KEYDOWN || wParam == (IntPtr)WM_SYSKEYDOWN))
{
if (TrayAppContext.IsComboPressedAsync())
{
if (HotkeyPressed != null) HotkeyPressed();
return (IntPtr)1;
}
}
return CallNextHookEx(_hookID, nCode, wParam, lParam);
}
public void Dispose()
{
if (_hookID != IntPtr.Zero) { UnhookWindowsHookEx(_hookID); _hookID = IntPtr.Zero; }
}
[DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelKeyboardProc lpfn, IntPtr hMod, uint dwThreadId);
[DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
private static extern bool UnhookWindowsHookEx(IntPtr hhk);
[DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);
[DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
private static extern IntPtr GetModuleHandle(string lpModuleName);
}
}