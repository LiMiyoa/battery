
using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Linq;
using System.Windows.Forms;

namespace WirelessBatteryMonitor
{
    public class MainForm : Form
    {
        private readonly ApplicationContext appContext;

        private NotifyIcon trayIcon;
        private ContextMenuStrip trayMenu;
        private System.Windows.Forms.Timer positionTimer;
        private System.Windows.Forms.Timer deviceRefreshTimer;
        private readonly DeviceManager deviceManager;
        private bool deviceRefreshInProgress = false;

        private bool exitRequested = false;

        private const int DisplayWidth = 190;
        private const int DisplayHeight = 38;

        // Windows 窗口参数
        private const int WS_EX_LAYERED = 0x00080000;
        private const int WS_EX_TOOLWINDOW = 0x00000080;
        private const int WS_EX_NOACTIVATE = 0x08000000;
        private const int WS_EX_TRANSPARENT = 0x00000020;

        private const int ULW_ALPHA = 0x00000002;

        private const byte AC_SRC_OVER = 0;
        private const byte AC_SRC_ALPHA = 1;

        private static readonly IntPtr HWND_TOPMOST =
            new IntPtr(-1);

        private const uint SWP_NOACTIVATE = 0x0010;
        private const uint SWP_SHOWWINDOW = 0x0040;

        // Windows 矩形结构
        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT
        {
            public int X;
            public int Y;

            public POINT(int x, int y)
            {
                X = x;
                Y = y;
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct SIZE
        {
            public int CX;
            public int CY;

            public SIZE(int cx, int cy)
            {
                CX = cx;
                CY = cy;
            }
        }

        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        private struct BLENDFUNCTION
        {
            public byte BlendOp;
            public byte BlendFlags;
            public byte SourceConstantAlpha;
            public byte AlphaFormat;
        }

        // Windows API
        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool UpdateLayeredWindow(
            IntPtr hwnd,
            IntPtr hdcDst,
            ref POINT pptDst,
            ref SIZE psize,
            IntPtr hdcSrc,
            ref POINT pptSrc,
            int crKey,
            ref BLENDFUNCTION pblend,
            int dwFlags
        );

        [DllImport("user32.dll")]
        private static extern IntPtr GetDC(IntPtr hwnd);

        [DllImport("user32.dll")]
        private static extern int ReleaseDC(
            IntPtr hwnd,
            IntPtr hdc
        );

        [DllImport("gdi32.dll")]
        private static extern IntPtr CreateCompatibleDC(
            IntPtr hdc
        );

        [DllImport("gdi32.dll")]
        private static extern bool DeleteDC(IntPtr hdc);

        [DllImport("gdi32.dll")]
        private static extern IntPtr SelectObject(
            IntPtr hdc,
            IntPtr hObject
        );

        [DllImport("gdi32.dll")]
        private static extern bool DeleteObject(
            IntPtr hObject
        );

        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(
            IntPtr hWnd,
            IntPtr hWndInsertAfter,
            int X,
            int Y,
            int cx,
            int cy,
            uint uFlags
        );

        [DllImport("user32.dll")]
        private static extern IntPtr FindWindow(
            string lpClassName,
            string lpWindowName
        );

        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(
            IntPtr hWnd,
            out RECT lpRect
        );

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(
            IntPtr hWnd,
            out uint processId
        );

        [DllImport("user32.dll")]
        private static extern bool IsWindowVisible(
            IntPtr hWnd
        );

        [DllImport("user32.dll")]
        private static extern bool IsZoomed(
            IntPtr hWnd
        );

        // 构造函数
        public MainForm(ApplicationContext context)
        {
            appContext = context;
            deviceManager = new DeviceManager();

            InitializeWindow();
            InitializeTray();
            InitializePositionTimer();
            InitializeDeviceRefreshTimer();
        }

        // 初始化窗口
        private void InitializeWindow()
        {
            FormBorderStyle = FormBorderStyle.None;

            ShowInTaskbar = false;
            TopMost = true;

            Width = DisplayWidth;
            Height = DisplayHeight;

            StartPosition = FormStartPosition.Manual;

            BackColor = Color.Black;
        }

        // 不激活窗口
        protected override bool ShowWithoutActivation
        {
            get { return true; }
        }

        // 窗口扩展样式
        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;

                cp.ExStyle |= WS_EX_LAYERED;
                cp.ExStyle |= WS_EX_TOOLWINDOW;
                cp.ExStyle |= WS_EX_NOACTIVATE;
                cp.ExStyle |= WS_EX_TRANSPARENT;

                return cp;
            }
        }

        // 初始化托盘
        private void InitializeTray()
        {
            trayMenu = new ContextMenuStrip();

            trayMenu.Items.Add(
                "设备显示设置...",
                null,
                (s, e) =>
                {
                    using var settingsForm = new DeviceSettingsForm(deviceManager);
                    if (settingsForm.ShowDialog() == DialogResult.OK)
                    {
                        UpdateOverlayWidth();
                        UpdatePosition();
                        RenderOverlay();
                    }
                }
            );

            trayMenu.Items.Add(
                "立即刷新设备",
                null,
                async (s, e) => await RefreshDevicesAsync()
            );

            trayMenu.Items.Add(new ToolStripSeparator());

            trayMenu.Items.Add(
                "显示电量条",
                null,
                (s, e) =>
                {
                    Show();
                    UpdatePosition();
                    RenderOverlay();
                }
            );

            trayMenu.Items.Add(
                "隐藏电量条",
                null,
                (s, e) =>
                {
                    Hide();
                }
            );

            trayMenu.Items.Add(
                "退出软件",
                null,
                (s, e) =>
                {
                    ExitApplication();
                }
            );

            trayIcon = new NotifyIcon
            {
                Icon = SystemIcons.Information,
                Text = "Wireless Battery Monitor",
                Visible = true,
                ContextMenuStrip = trayMenu
            };
        }

        // 初始化定时器
        private void InitializePositionTimer()
        {
            positionTimer =
                new System.Windows.Forms.Timer();

            positionTimer.Interval = 500;

            positionTimer.Tick += (s, e) =>
            {
                // 检查是否应该隐藏
                if (ShouldHideOverlay())
                {
                    if (Visible)
                        Hide();

                    return;
                }

                // 任务栏是否存在
                IntPtr taskbar =
                    FindWindow("Shell_TrayWnd", null);

                if (taskbar == IntPtr.Zero ||
                    !IsWindowVisible(taskbar))
                {
                    if (Visible)
                        Hide();

                    return;
                }

                // 恢复显示
                if (!Visible)
                    Show();

                UpdatePosition();
                RenderOverlay();
            };

            positionTimer.Start();
        }

        // 初始化设备刷新定时器：启动立即扫描，之后每 30 秒刷新。
        private void InitializeDeviceRefreshTimer()
        {
            deviceRefreshTimer = new System.Windows.Forms.Timer();
            deviceRefreshTimer.Interval = 30_000;
            deviceRefreshTimer.Tick += async (s, e) => await RefreshDevicesAsync();
            _ = RefreshDevicesAsync();
            deviceRefreshTimer.Start();
        }

        private async Task RefreshDevicesAsync()
        {
            if (deviceRefreshInProgress || exitRequested)
                return;

            deviceRefreshInProgress = true;
            try
            {
                await deviceManager.RefreshAsync();
                UpdateOverlayWidth();
                if (Visible)
                {
                    UpdatePosition();
                    RenderOverlay();
                }
            }
            catch
            {
                // 单次扫描失败不影响任务栏窗口继续运行。
            }
            finally
            {
                deviceRefreshInProgress = false;
            }
        }

        private void UpdateOverlayWidth()
        {
            int count = deviceManager.GetSelectedDevices().Count;
            Width = count == 0 ? 135 : Math.Max(190, count * 190 + 8);
        }

        // 判断是否需要隐藏电量条
private bool ShouldHideOverlay()
{
    IntPtr foreground = GetForegroundWindow();

    if (foreground == IntPtr.Zero)
        return false;

    uint processId;

    GetWindowThreadProcessId(
        foreground,
        out processId
    );

    // 不检测本软件自身
    if (processId ==
        (uint)Process.GetCurrentProcess().Id)
    {
        return false;
    }

    string processName = "";

    try
    {
        using Process process =
            Process.GetProcessById((int)processId);

        processName = process.ProcessName;
    }
    catch
    {
        return false;
    }

    // Windows 桌面进程不隐藏
    if (processName.Equals(
        "explorer",
        StringComparison.OrdinalIgnoreCase))
    {
        return false;
    }

    // 检测真正覆盖整个显示器的全屏程序
    if (!GetWindowRect(
        foreground,
        out RECT rect))
    {
        return false;
    }

    Rectangle screen =
        Screen.FromHandle(foreground).Bounds;

    const int tolerance = 2;

    bool coversScreen =
        rect.Left <= screen.Left + tolerance &&
        rect.Top <= screen.Top + tolerance &&
        rect.Right >= screen.Right - tolerance &&
        rect.Bottom >= screen.Bottom - tolerance;

    return coversScreen;
}

        // 获取任务栏实际位置
        private void UpdatePosition()
        {
            UpdateOverlayWidth();
            IntPtr taskbar =
                FindWindow("Shell_TrayWnd", null);

            if (taskbar == IntPtr.Zero)
                return;

            if (!GetWindowRect(
                taskbar,
                out RECT rect))
            {
                return;
            }

            int taskbarHeight =
                rect.Bottom - rect.Top;

            int x = rect.Left + 8;

            int y = rect.Top +
                (taskbarHeight - Height) / 2;

            Location = new Point(x, y);

            if (IsHandleCreated && Visible)
            {
                SetWindowPos(
                    Handle,
                    HWND_TOPMOST,
                    x,
                    y,
                    Width,
                    Height,
                    SWP_NOACTIVATE | SWP_SHOWWINDOW
                );
            }
        }

        // 窗口首次显示
        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);

            UpdatePosition();
            RenderOverlay();
        }

        // 多设备高质量透明绘制
        private void RenderOverlay()
        {
            if (!IsHandleCreated || !Visible)
                return;

            var devices = deviceManager.GetSelectedDevices();
            UpdateOverlayWidth();

            using Bitmap bitmap = new Bitmap(
                Width,
                Height,
                PixelFormat.Format32bppPArgb
            );

            using (Graphics g = Graphics.FromImage(bitmap))
            {
                g.Clear(Color.Transparent);
                g.SmoothingMode = SmoothingMode.HighQuality;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.CompositingQuality = CompositingQuality.HighQuality;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;

                using Pen blackPen = new Pen(Color.FromArgb(255, 0, 0, 0), 1.6f);
                using Brush blackBrush = new SolidBrush(Color.Black);
                using Font nameFont = new Font("Segoe UI", 9.0f, FontStyle.Regular, GraphicsUnit.Point);
                using Font percentFont = new Font("Segoe UI", 9.0f, FontStyle.Regular, GraphicsUnit.Point);
                using StringFormat format = new StringFormat
                {
                    Trimming = StringTrimming.EllipsisCharacter,
                    FormatFlags = StringFormatFlags.NoWrap
                };

                if (devices.Count == 0)
                {
                    using Font emptyFont = new Font("Segoe UI", 9.5f, FontStyle.Regular, GraphicsUnit.Point);
                    g.DrawString("未选择设备", emptyFont, blackBrush, 12, 11);
                }
                else
                {
                    for (int i = 0; i < devices.Count; i++)
                    {
                        BatteryDevice device = devices[i];
                        float x = 8 + i * 190;

                        DrawDeviceGlyph(g, device, blackPen, blackBrush, x, 9);

                        string label = string.IsNullOrWhiteSpace(device.DisplayName)
                            ? "无线设备"
                            : device.DisplayName.Trim();

                        // 不再按字符数提前截断，交给绘图区域按实际宽度处理。
                        g.DrawString(
                            label,
                            nameFont,
                            blackBrush,
                            new RectangleF(x + 25, 3, 158, 15),
                            format
                        );

                        DrawBattery(g, blackPen, device.BatteryPercent, x + 27, 21);

                        string percentText = device.BatteryPercent.HasValue
                            ? device.BatteryPercent.Value + "%"
                            : "--%";

                        g.DrawString(percentText, percentFont, blackBrush, x + 53, 17);
                    }
                }
            }

            IntPtr screenDC = GetDC(IntPtr.Zero);
            if (screenDC == IntPtr.Zero)
                return;

            IntPtr memoryDC = CreateCompatibleDC(screenDC);
            if (memoryDC == IntPtr.Zero)
            {
                ReleaseDC(IntPtr.Zero, screenDC);
                return;
            }

            IntPtr hBitmap = bitmap.GetHbitmap(Color.FromArgb(0));
            IntPtr oldBitmap = SelectObject(memoryDC, hBitmap);

            try
            {
                POINT destination = new POINT(Left, Top);
                POINT source = new POINT(0, 0);
                SIZE size = new SIZE(Width, Height);
                BLENDFUNCTION blend = new BLENDFUNCTION
                {
                    BlendOp = AC_SRC_OVER,
                    BlendFlags = 0,
                    SourceConstantAlpha = 255,
                    AlphaFormat = AC_SRC_ALPHA
                };

                UpdateLayeredWindow(
                    Handle, screenDC, ref destination, ref size,
                    memoryDC, ref source, 0, ref blend, ULW_ALPHA
                );
            }
            finally
            {
                SelectObject(memoryDC, oldBitmap);
                DeleteObject(hBitmap);
                DeleteDC(memoryDC);
                ReleaseDC(IntPtr.Zero, screenDC);
            }
        }

        private static void DrawDeviceGlyph(
            Graphics g, BatteryDevice device, Pen pen, Brush brush, float x, float y)
        {
            // 首先使用用户在设置窗口中选择的设备类型。
            // 只有类型为“其他设备”时，才根据设备原始名称进行自动判断。
            string type = (device.DeviceType ?? "").Trim();
            string text = ((device.Name ?? "") + " " +
                           (device.Model ?? "") + " " +
                           (device.Manufacturer ?? "")).ToLowerInvariant();

            bool isReceiver = type == "无线接收器" ||
                              (type != "无线鼠标" && type != "无线键盘" &&
                               type != "无线耳机" && type != "游戏手柄" &&
                               (text.Contains("receiver") || text.Contains("dongle") ||
                                text.Contains("接收器")));

            bool isMouse = type == "无线鼠标" ||
                           (type == "其他设备" &&
                            (text.Contains("mouse") || text.Contains("鼠标") ||
                             text.Contains("gpw") || text.Contains("g pro")));

            bool isKeyboard = type == "无线键盘" ||
                              (type == "其他设备" &&
                               (text.Contains("keyboard") || text.Contains("键盘")));

            bool isHeadset = type == "无线耳机" ||
                             (type == "其他设备" &&
                              (text.Contains("headset") || text.Contains("headphone") ||
                               text.Contains("耳机") || text.Contains("rog delta") ||
                               text.Contains("delta ii")));

            bool isController = type == "游戏手柄" ||
                                (type == "其他设备" &&
                                 (text.Contains("controller") || text.Contains("gamepad") ||
                                  text.Contains("手柄") || text.Contains("dualsense")));

            if (isReceiver)
            {
                // 无线接收器：USB 接口、接收器主体和无线信号。
                g.DrawRectangle(pen, x + 1, y + 6, 5, 8);
                g.DrawRectangle(pen, x + 6, y + 3, 12, 14);
                g.DrawLine(pen, x + 9, y + 7, x + 15, y + 7);
                g.DrawLine(pen, x + 9, y + 10, x + 15, y + 10);
                g.DrawArc(pen, x + 10, y - 2, 12, 12, 215, 90);
            }
            else if (isMouse)
            {
                g.DrawEllipse(pen, x + 3, y, 13, 20);
                g.DrawLine(pen, x + 9.5f, y + 1, x + 9.5f, y + 7);
                g.DrawLine(pen, x + 3, y + 7, x + 16, y + 7);
            }
            else if (isKeyboard)
            {
                g.DrawRectangle(pen, x, y + 4, 20, 13);
                for (int row = 0; row < 2; row++)
                    for (int col = 0; col < 4; col++)
                        g.DrawRectangle(pen, x + 3 + col * 4, y + 7 + row * 4, 2, 2);
            }
            else if (isHeadset)
            {
                g.DrawArc(pen, x + 2, y, 17, 19, 180, 180);
                g.DrawRectangle(pen, x + 1, y + 10, 4, 8);
                g.DrawRectangle(pen, x + 15, y + 10, 4, 8);
                g.DrawLine(pen, x + 17, y + 17, x + 20, y + 19);
            }
            else if (isController)
            {
                g.DrawArc(pen, x, y + 4, 20, 14, 190, 160);
                g.DrawLine(pen, x + 5, y + 9, x + 5, y + 15);
                g.DrawLine(pen, x + 2, y + 12, x + 8, y + 12);
                g.FillEllipse(brush, x + 13, y + 10, 2.5f, 2.5f);
                g.FillEllipse(brush, x + 16, y + 13, 2.5f, 2.5f);
            }
            else
            {
                // 其他设备：通用无线设备图标。
                g.DrawRectangle(pen, x + 2, y + 3, 14, 14);
                g.DrawArc(pen, x + 11, y - 1, 10, 10, 285, 120);
                g.DrawArc(pen, x + 14, y - 4, 12, 12, 285, 120);
            }
        }

        private static void DrawBattery(
            Graphics g, Pen outlinePen, int? percent, float x, float y)
        {
            const float width = 20;
            const float height = 10;
            g.DrawRectangle(outlinePen, x, y, width, height);
            g.FillRectangle(Brushes.Black, x + width, y + 3, 2.5f, 4);

            if (!percent.HasValue)
                return;

            int value = Math.Clamp(percent.Value, 0, 100);
            float fillWidth = (width - 4) * value / 100f;
            Color color = value <= 15 ? Color.FromArgb(220, 45, 45) :
                          value <= 30 ? Color.FromArgb(230, 150, 20) :
                          Color.FromArgb(0, 180, 70);

            using SolidBrush fillBrush = new SolidBrush(color);
            if (fillWidth > 0)
                g.FillRectangle(fillBrush, x + 2, y + 2, fillWidth, height - 4);
        }

        // 退出程序
        private void ExitApplication()
        {
            exitRequested = true;

            positionTimer?.Stop();
            deviceRefreshTimer?.Stop();

            if (trayIcon != null)
            {
                trayIcon.Visible = false;
            }

            Close();

            appContext.ExitThread();
        }

        // 点击关闭时隐藏，不退出
        protected override void OnFormClosing(
            FormClosingEventArgs e)
        {
            if (!exitRequested)
            {
                e.Cancel = true;
                Hide();
            }
            else
            {
                base.OnFormClosing(e);
            }
        }

        // 释放资源
        protected override void OnFormClosed(
            FormClosedEventArgs e)
        {
            positionTimer?.Dispose();
            deviceRefreshTimer?.Dispose();

            trayIcon?.Dispose();
            trayMenu?.Dispose();

            base.OnFormClosed(e);
        }
    }
}
