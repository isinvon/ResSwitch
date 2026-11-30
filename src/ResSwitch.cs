using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace ResSwitchApp
{
    // ══════════════════════  Win32 ══════════════════════
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Ansi)]
    public struct DEVMODE
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmDeviceName;
        public ushort dmSpecVersion;
        public ushort dmDriverVersion;
        public ushort dmSize;
        public ushort dmDriverExtra;
        public uint dmFields;
        public int dmPositionX;
        public int dmPositionY;
        public uint dmDisplayOrientation;
        public uint dmDisplayFixedOutput;
        public short dmColor;
        public short dmDuplex;
        public short dmYResolution;
        public short dmTTOption;
        public short dmCollate;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmFormName;
        public ushort dmLogPixels;
        public uint dmBitsPerPel;
        public uint dmPelsWidth;
        public uint dmPelsHeight;
        public uint dmDisplayFlags;
        public uint dmDisplayFrequency;
        public uint dmICMMethod;
        public uint dmICMIntent;
        public uint dmMediaType;
        public uint dmDitherType;
        public uint dmReserved1;
        public uint dmReserved2;
        public uint dmPanningWidth;
        public uint dmPanningHeight;
    }

    static class Native
    {
        [DllImport("user32.dll", CharSet = CharSet.Ansi)]
        public static extern bool EnumDisplaySettings(string deviceName, int modeNum, ref DEVMODE devMode);

        [DllImport("user32.dll", CharSet = CharSet.Ansi)]
        public static extern int ChangeDisplaySettingsEx(string deviceName, ref DEVMODE devMode, IntPtr hwnd, uint flags, IntPtr lParam);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern IntPtr FindWindow(string cls, string title);

        [DllImport("user32.dll")]
        public static extern bool SetForegroundWindow(IntPtr h);

        [DllImport("user32.dll")]
        public static extern bool ShowWindow(IntPtr h, int cmd);

        [DllImport("user32.dll")]
        public static extern bool ReleaseCapture();

        [DllImport("user32.dll")]
        public static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, IntPtr l);

        // 给进程一个自己的 AppUserModelID：Windows 的托盘气泡（Win11 会变成通知）、
        // 任务栏分组、任务管理器都靠它认「这是哪个应用」，不设的话会退回通用占位图标。
        [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)]
        public static extern void SetCurrentProcessExplicitAppUserModelID([MarshalAs(UnmanagedType.LPWStr)] string appId);

        public const int WM_NCLBUTTONDOWN = 0xA1;
        public const int HTCAPTION = 2;
        public const int SW_RESTORE = 9;

        public const int ENUM_CURRENT_SETTINGS = -1;

        public const uint DM_BITSPERPEL = 0x00040000;
        public const uint DM_PELSWIDTH = 0x00080000;
        public const uint DM_PELSHEIGHT = 0x00100000;
        public const uint DM_DISPLAYFREQUENCY = 0x00400000;
        public const uint CDS_UPDATEREGISTRY = 0x00000001;
        public const uint CDS_TEST = 0x00000002;

        public const int DISP_CHANGE_SUCCESSFUL = 0;
        public const int DISP_CHANGE_RESTART = 1;
    }

    // ══════════════════════  数据 ══════════════════════
    class Mode
    {
        public int Width;
        public int Height;
        public int Refresh;
        public Mode() { }
        public Mode(int w, int h) { Width = w; Height = h; }
        public string Label { get { return Width + " \u00D7 " + Height; } }
        public bool Same(Mode m) { return m != null && m.Width == Width && m.Height == Height; }
    }

    // ══════════════════════  主题 ══════════════════════
    static class T
    {
        public static float UI = 1f;
        public static int Z(int v) { return (int)Math.Round(v * UI); }
        public static Color Bg = Color.FromArgb(246, 247, 250);
        public static Color Panel = Color.White;
        public static Color Border = Color.FromArgb(222, 226, 233);
        public static Color Text = Color.FromArgb(22, 25, 31);
        public static Color Sub = Color.FromArgb(88, 96, 112);
        public static Color Accent = Color.FromArgb(45, 108, 223);
        public static Color AccentDark = Color.FromArgb(31, 86, 190);
        public static Color AccentSoft = Color.FromArgb(230, 239, 253);
        public static Color Ok = Color.FromArgb(22, 140, 86);
        public static Color Warn = Color.FromArgb(176, 110, 8);
        // 正在使用中的分辨率：绿点 + 浅绿底
        public static Color Active = Color.FromArgb(28, 158, 88);
        public static Color ActiveSoft = Color.FromArgb(233, 248, 238);
        public static Font Base = new Font("Microsoft YaHei UI", 10f);
        public static Font Small = new Font("Microsoft YaHei UI", 9f);
        public static Font Bold = new Font("Microsoft YaHei UI", 10f, FontStyle.Bold);
        public static Font Title = new Font("Microsoft YaHei UI", 12f, FontStyle.Bold);
    }

    static class Draw
    {
        public static GraphicsPath Round(Rectangle r, int radius)
        {
            GraphicsPath p = new GraphicsPath();
            int d = radius * 2;
            if (d > r.Width) d = r.Width;
            if (d > r.Height) d = r.Height;
            if (d <= 0) { p.AddRectangle(r); return p; }
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static void FillRound(Graphics g, Color c, Rectangle r, int radius)
        {
            using (GraphicsPath p = Round(r, radius))
            using (SolidBrush b = new SolidBrush(c))
                g.FillPath(b, p);
        }

        public static void StrokeRound(Graphics g, Color c, Rectangle r, int radius)
        {
            using (GraphicsPath p = Round(r, radius))
            using (Pen pen = new Pen(c, 1f))
                g.DrawPath(pen, p);
        }
    }

    class FlatButton : Control
    {
        public Color Fill = Color.White;
        public Color Hover = Color.FromArgb(240, 242, 246);
        public Color Down = Color.FromArgb(228, 232, 240);
        public Color TextColor = Color.FromArgb(28, 32, 40);
        public int Radius = 8;
        public bool Outlined = true;
        bool hover, press;

        public FlatButton()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint
                | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Font = T.Base;
            Cursor = Cursors.Hand;
            Height = T.Z(34);
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; press = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { press = true; Invalidate(); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { press = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            Color fill;
            if (!Enabled) fill = Color.FromArgb(242, 244, 247);
            else fill = press ? Down : (hover ? Hover : Fill);
            Draw.FillRound(g, fill, r, T.Z(Radius));
            if (Outlined) Draw.StrokeRound(g, T.Border, r, T.Z(Radius));
            TextRenderer.DrawText(g, Text, Font, r, Enabled ? TextColor : Color.FromArgb(170, 176, 186),
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }
    }

    // 双缓冲卡片：避免重绘闪烁导致的“发虚”
    class CardPanel : Panel
    {
        public CardPanel()
        {
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            DoubleBuffered = true;
        }
    }

    // 双缓冲列表：彻底避免选中态残影与重绘闪烁
    class BufferedList : ListBox
    {
        public BufferedList()
        {
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
            DoubleBuffered = true;
        }
    }

    // 统一样式的确认 / 提示框（与主窗口同一套配色、圆角、按钮）
    class RsDialog : Form
    {
        public static bool Confirm(IWin32Window owner, string title, string msg, string okText, bool danger)
        {
            using (RsDialog d = new RsDialog(title, msg, okText, danger, true))
                return d.ShowDialog(owner) == DialogResult.OK;
        }

        public static void Warn(IWin32Window owner, string title, string msg)
        {
            using (RsDialog d = new RsDialog(title, msg, "知道了", false, false))
                d.ShowDialog(owner);
        }

        RsDialog(string title, string msg, string okText, bool danger, bool cancel)
        {
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            BackColor = T.Bg;
            Font = T.Base;
            DoubleBuffered = true;

            // 高度按实际文字量算，长文案（比如重置那三条说明）不会被裁掉
            int textW = T.Z(364);
            Size ms = TextRenderer.MeasureText(msg, T.Base, new Size(textW, 4000),
                TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
            int bodyH = Math.Max(T.Z(44), ms.Height + T.Z(8));
            ClientSize = new Size(T.Z(408), T.Z(52) + bodyH + T.Z(54) + T.Z(20));
            Region = new Region(Draw.Round(new Rectangle(0, 0, ClientSize.Width, ClientSize.Height), T.Z(12)));
            Paint += delegate(object s, PaintEventArgs e)
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
                Draw.FillRound(e.Graphics, Color.White, r, T.Z(12));
                Draw.StrokeRound(e.Graphics, T.Border, r, T.Z(12));
            };

            Label tl = new Label();
            tl.Text = title; tl.AutoSize = false;
            tl.SetBounds(T.Z(22), T.Z(18), T.Z(340), T.Z(28));
            tl.Font = T.Title; tl.ForeColor = T.Text; tl.BackColor = Color.White;
            Controls.Add(tl);

            Label bd = new Label();
            bd.Text = msg; bd.AutoSize = false;
            bd.SetBounds(T.Z(22), T.Z(50), textW, bodyH);
            bd.ForeColor = T.Sub; bd.BackColor = Color.White;
            Controls.Add(bd);

            int by = ClientSize.Height - T.Z(54);
            if (cancel)
            {
                FlatButton no = new FlatButton();
                no.Text = "取消";
                no.SetBounds(ClientSize.Width - T.Z(206), by, T.Z(84), T.Z(34));
                no.Hover = Color.FromArgb(240, 242, 246);
                no.Down = Color.FromArgb(228, 232, 240);
                no.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };
                Controls.Add(no);
            }

            FlatButton yes = new FlatButton();
            yes.Text = okText;
            yes.SetBounds(ClientSize.Width - T.Z(112), by, T.Z(90), T.Z(34));
            if (danger)
            {
                yes.Fill = Color.FromArgb(198, 58, 58);
                yes.Hover = Color.FromArgb(174, 46, 46);
                yes.Down = Color.FromArgb(150, 38, 38);
            }
            else
            {
                yes.Fill = T.Accent;
                yes.Hover = T.AccentDark;
                yes.Down = Color.FromArgb(24, 70, 160);
            }
            yes.TextColor = Color.White; yes.Outlined = false;
            yes.Click += delegate { DialogResult = DialogResult.OK; Close(); };
            Controls.Add(yes);

            KeyPreview = true;
            KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Escape) { DialogResult = DialogResult.Cancel; Close(); }
            };
        }
    }

    // ══════════════════════  主窗口 ══════════════════════
    class MainForm : Form
    {
        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ClassStyle |= 0x00020000; // CS_DROPSHADOW
                return cp;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try
            {
                int round = 2; // DWMWCP_ROUND
                DwmSetWindowAttribute(Handle, 33, ref round, sizeof(int));
            }
            catch { }
            ApplyRoundRegion();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            // Application.Run(form) 会主动把窗口显示出来；不需要窗口时立刻收进托盘，
            // 用 Opacity=0 挡住这一帧，避免开机时闪一下。
            if (!startVisible)
            {
                Opacity = 0;
                Hide();
                Opacity = 1;
            }
        }

        void ApplyRoundRegion()
        {
            try
            {
                using (GraphicsPath gp = Draw.Round(new Rectangle(0, 0, ClientSize.Width, ClientSize.Height), T.Z(10)))
                    Region = new Region(gp);
            }
            catch { }
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            ApplyRoundRegion();
        }

        const string IniName = "ResSwitch.ini";
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string RunValue = "ResSwitch";

        NotifyIcon tray;
        ContextMenuStrip trayMenu;

        string iniPath;
        List<Mode> presets = new List<Mode>();
        List<Mode> defaultPresets = new List<Mode>();
        Dictionary<string, List<int>> modeMap = new Dictionary<string, List<int>>();
        Mode current = new Mode();
        int initialW, initialH, lastW, lastH;
        bool applyOnStart;
        bool showOnBoot;      // 开机自启动时是否弹出主窗口（false = 静默驻留托盘）
        bool reallyExit;

        ListBox list;
        Label lbCurrent, lbStatus;
        Panel cardTop, cardBottom;
        NumericUpDown numW, numH;
        FlatButton btnApply, btnDel, btnRestore;

        // 宽高下限，低于此值一律拒绝（有的驱动会静默把 500×500 变成 600×600，所以入口就挡掉）
        const int MinSide = 600;
        bool lowWarnPending;

        bool startVisible;

        public MainForm(bool showWindow, bool bootStart)
        {
            using (Graphics g = CreateGraphics()) T.UI = g.DpiX / 96f;
            try
            {
                string icoPath = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(Application.ExecutablePath), "ResSwitch.ico");
                if (System.IO.File.Exists(icoPath)) Icon = new System.Drawing.Icon(icoPath, SystemInformation.SmallIconSize);
                if (Icon == null) Icon = System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            }
            catch { }
            ApplyAppIdentity();
            startVisible = showWindow;
            iniPath = Path.Combine(Path.GetDirectoryName(Application.ExecutablePath), IniName);
            LoadConfig();
            // 由启动项拉起来（--boot）时，按 ini 里的 showOnBoot 决定弹不弹窗口；手动启动不受影响
            if (bootStart) startVisible = showOnBoot;
            RefreshModes();
            ReadCurrent();
            // 原始分辨率只在这一台机器上取一次；换了机器（ini 里的原始分辨率在这台机器上不存在）就重新取
            if (current.Width > 0 && (initialW == 0 || initialH == 0 || !HasMode(initialW, initialH)))
            {
                initialW = current.Width; initialH = current.Height;
                SaveConfig();
            }

            BuildWindow();
            BuildTray();
            Reload();

            if (startVisible || (applyOnStart && lastW > 0))
            {
                System.Windows.Forms.Timer boot = new System.Windows.Forms.Timer();
                boot.Interval = 120;
                boot.Tick += delegate
                {
                    boot.Stop(); boot.Dispose();
                    if (startVisible) OpenWindow();
                    // 上次分辨率 == 当前分辨率时什么都不做，避免无意义的切换调用
                    if (applyOnStart && lastW > 0 && !(lastW == current.Width && lastH == current.Height))
                        ApplyMode(lastW, lastH, true);
                };
                boot.Start();
            }
        }

        // ────────── 布局（上：预设列表 / 下：操作条） ──────────
        void BuildWindow()
        {
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(T.Z(570), T.Z(400));
            BackColor = T.Bg;
            DoubleBuffered = true;
            AutoScaleMode = AutoScaleMode.None;
            Text = "ResSwitch";
            Font = T.Base;

            Panel header = new Panel();
            header.Height = T.Z(52);
            header.Dock = DockStyle.Top;
            header.BackColor = Color.White;
            header.Paint += PaintHeader;
            header.MouseDown += DragWindow;
            Controls.Add(header);

            Label close = new Label();
            close.Text = "\u2715";
            close.SetBounds(ClientSize.Width - T.Z(38), T.Z(12), T.Z(26), T.Z(26));
            close.TextAlign = ContentAlignment.MiddleCenter;
            close.ForeColor = T.Sub; close.Cursor = Cursors.Hand;
            close.MouseEnter += delegate { close.ForeColor = Color.FromArgb(200, 60, 60); };
            close.MouseLeave += delegate { close.ForeColor = T.Sub; };
            close.Click += delegate { HideToTray(); };
            header.Controls.Add(close);

            Label min = new Label();
            min.Text = "\u2013";
            min.SetBounds(ClientSize.Width - T.Z(66), T.Z(12), T.Z(26), T.Z(26));
            min.TextAlign = ContentAlignment.MiddleCenter;
            min.ForeColor = T.Sub; min.Cursor = Cursors.Hand;
            min.MouseEnter += delegate { min.ForeColor = T.Text; };
            min.MouseLeave += delegate { min.ForeColor = T.Sub; };
            min.Click += delegate { WindowState = FormWindowState.Minimized; };
            header.Controls.Add(min);

            // ① 上区块
            cardTop = MakeCard(12, 62, 546, 202);
            cardTop.Controls.Add(SectionTitle("分辨率预设", 12, 12));

            lbCurrent = new Label();
            lbCurrent.SetBounds(196, 10, 334, 26);
            lbCurrent.TextAlign = ContentAlignment.MiddleRight;
            lbCurrent.AutoEllipsis = false;
            lbCurrent.ForeColor = T.Sub; lbCurrent.Font = T.Small;
            cardTop.Controls.Add(lbCurrent);

            list = new BufferedList();
            list.SetBounds(6, 40, 534, 152);
            list.BorderStyle = BorderStyle.None;
            list.DrawMode = DrawMode.OwnerDrawFixed;
            list.ItemHeight = T.Z(32);
            list.BackColor = Color.White;
            list.IntegralHeight = false;
            list.ScrollAlwaysVisible = false;
            list.HorizontalScrollbar = false;
            list.Font = T.Base;
            list.DrawItem += DrawRow;
            list.DoubleClick += delegate
            {
                if (list.SelectedIndex < 0) return;
                Mode m = presets[list.SelectedIndex];
                if (!Usable(m))
                {
                    RsDialog.Warn(this, "这条预设已禁用",
                        m.Label + " 的宽或高低于 " + MinSide + "，无法应用。\n"
                        + "请在 ResSwitch.ini 里把它改成 ≥ " + MinSide + " 的尺寸。");
                    return;
                }
                ApplyMode(m.Width, m.Height, false);
            };
            list.SelectedIndexChanged += delegate { list.Invalidate(); UpdateButtons(); };
            cardTop.Controls.Add(list);

            // ② 下区块
            cardBottom = MakeCard(12, 272, 546, 116);

            numW = NumBox(100, 7680, 1856, 12, 10, 78);
            numW.Leave += delegate { CheckLowLimit(numW, "宽"); };
            cardBottom.Controls.Add(numW);

            Label lx = new Label();
            lx.Text = "\u00D7"; lx.AutoSize = false;
            lx.SetBounds(94, 15, 14, 18);
            lx.TextAlign = ContentAlignment.MiddleCenter;
            lx.ForeColor = T.Sub; lx.Font = T.Small;
            cardBottom.Controls.Add(lx);
            lx.BringToFront();

            numH = NumBox(100, 4320, 1600, 112, 10, 72);
            numH.Leave += delegate { CheckLowLimit(numH, "高"); };
            cardBottom.Controls.Add(numH);

            FlatButton btnAdd = MkButton("添加到列表", 220, 10, 100, true);
            btnAdd.Click += delegate { AddOrCreate((int)numW.Value, (int)numH.Value); };
            cardBottom.Controls.Add(btnAdd);

            btnApply = MkButton("应用", 328, 10, 62, false);
            btnApply.Click += delegate
            {
                int i = list.SelectedIndex;
                if (i < 0) { SetStatus("先在列表里选一个分辨率", false); return; }
                ApplyMode(presets[i].Width, presets[i].Height, false);
            };
            cardBottom.Controls.Add(btnApply);

            btnDel = MkButton("删除", 398, 10, 62, false);
            btnDel.Click += delegate { DeleteSelected(); };
            cardBottom.Controls.Add(btnDel);

            FlatButton btnReset = MkButton("重置", 468, 10, 68, false);
            btnReset.Click += delegate { ResetToDefaults(); };
            cardBottom.Controls.Add(btnReset);

            FlatButton btnModes = MkButton("查看驱动模式", 12, 46, 104, false);
            btnModes.Click += delegate { ShowModeList(); };
            cardBottom.Controls.Add(btnModes);

            btnRestore = MkButton("还原 " + initialW + " × " + initialH, 124, 46, 146, false);
            btnRestore.Click += delegate { ApplyMode(initialW, initialH, false); };
            cardBottom.Controls.Add(btnRestore);

            lbStatus = new Label();
            lbStatus.SetBounds(12, 82, 522, 22);
            lbStatus.ForeColor = T.Sub; lbStatus.Font = T.Small;
            lbStatus.AutoSize = false;
            lbStatus.AutoEllipsis = false;
            lbStatus.TextAlign = ContentAlignment.MiddleLeft;
            lbStatus.Text = "双击预设即可切换，或选中后点“应用”";
            cardBottom.Controls.Add(lbStatus);

            // 行内对齐：左到右依次排布，保证基线一致、互不遮挡
            int gap = T.Z(8);
            int rx = T.Z(12);
            numW.Left = rx; numW.Top = T.Z(13); rx = numW.Right + T.Z(7);
            lx.Left = rx; lx.Top = T.Z(17); rx = lx.Right + T.Z(7);
            numH.Left = rx; numH.Top = T.Z(13); rx = numH.Right + T.Z(16);
            btnAdd.Left = rx; rx = btnAdd.Right + gap;
            btnApply.Left = rx; rx = btnApply.Right + gap;
            btnDel.Left = rx; rx = btnDel.Right + gap;
            btnReset.Left = rx;
            int shift = (cardBottom.Width - T.Z(12)) - btnReset.Right;
            if (shift > 0) { btnAdd.Left += shift; btnApply.Left += shift; btnDel.Left += shift; btnReset.Left += shift; }
            int ry = T.Z(46);
            btnModes.Top = ry; btnRestore.Top = ry;
            btnRestore.Left = btnModes.Right + gap;
            lbStatus.Left = T.Z(12);
            lbStatus.Top = T.Z(84);
            lbStatus.Width = cardBottom.Width - T.Z(24);

            FormClosing += delegate(object s, FormClosingEventArgs e)
            {
                if (!reallyExit) { e.Cancel = true; HideToTray(); }
            };
        }

        // 失焦时检查是否低于 600：低于就把值拉回 600 并弹提示（不在用户不知情的情况下“变小”或创建）
        void CheckLowLimit(NumericUpDown n, string what)
        {
            if (lowWarnPending) return;
            if ((int)n.Value >= MinSide) return;
            int bad = (int)n.Value;
            lowWarnPending = true;
            try
            {
                n.Value = MinSide;
                RsDialog.Warn(this, what + "不能低于 " + MinSide,
                    "你输入的是 " + bad + "，已被改回 " + MinSide + "。\n\n"
                    + "宽和高都必须 ≥ " + MinSide
                    + "：太小的尺寸显卡多半算不出时序，\n有的驱动还会悄悄改成别的尺寸。");
            }
            finally { lowWarnPending = false; }
        }

        void SB(Control c, int x, int y, int w, int h)        {
            c.SetBounds(T.Z(x), T.Z(y), T.Z(w), T.Z(h));
        }

        Panel MakeCard(int x, int y, int w, int h)
        {
            Panel p = new CardPanel();
            SB(p, x, y, w, h);
            p.BackColor = T.Bg;
            p.ControlAdded += delegate(object s, ControlEventArgs ce)
            {
                if (ce.Control is Label) ce.Control.BackColor = Color.White;
            };
            p.Paint += delegate(object s, PaintEventArgs e)
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                Rectangle r = new Rectangle(0, 0, p.Width - 1, p.Height - 1);
                Draw.FillRound(e.Graphics, T.Panel, r, T.Z(12));
                Draw.StrokeRound(e.Graphics, T.Border, r, T.Z(12));
            };
            Controls.Add(p);
            return p;
        }

        void PaintHeader(object s, PaintEventArgs e)
        {
            Panel header = (Panel)s;
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (Pen p = new Pen(T.Border)) e.Graphics.DrawLine(p, 0, header.Height - 1, header.Width, header.Height - 1);
            Draw.FillRound(e.Graphics, T.Accent, new Rectangle(T.Z(14), T.Z(14), T.Z(24), T.Z(24)), T.Z(6));
            using (Font f = new Font("Segoe UI", 10f, FontStyle.Bold))
                TextRenderer.DrawText(e.Graphics, "R", f, new Rectangle(T.Z(14), T.Z(14), T.Z(24), T.Z(24)), Color.White,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            TextRenderer.DrawText(e.Graphics, "ResSwitch", T.Title, new Point(T.Z(46), T.Z(13)), T.Text);
        }
        void DragWindow(object s, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                Native.ReleaseCapture();
                Native.SendMessage(Handle, Native.WM_NCLBUTTONDOWN, (IntPtr)Native.HTCAPTION, IntPtr.Zero);
            }
        }

        Label SectionTitle(string text, int x, int y)
        {
            Label l = new Label();
            l.Text = text; l.AutoSize = true; l.Left = x; l.Top = y;
            l.ForeColor = T.Text; l.Font = T.Bold;
            return l;
        }

        FlatButton MkButton(string text, int x, int y, int w, bool primary)
        {
            FlatButton b = new FlatButton();
            b.Text = text; SB(b, x, y, w, 32);
            if (primary)
            {
                b.Fill = T.Accent; b.Hover = T.AccentDark; b.Down = Color.FromArgb(24, 70, 160);
                b.TextColor = Color.White; b.Outlined = false;
            }
            else
            {
                b.Fill = Color.White; b.Hover = T.AccentSoft; b.Down = Color.FromArgb(212, 226, 250);
            }
            return b;
        }

        NumericUpDown NumBox(int min, int max, int val, int x, int y, int w)
        {
            NumericUpDown n = new NumericUpDown();
            n.Minimum = min; n.Maximum = max; n.Value = val;
            SB(n, x, y, w, 26);
            n.Font = T.Base;
            n.BorderStyle = BorderStyle.FixedSingle;
            return n;
        }

        // ────────── 列表绘制 ──────────
        void DrawRow(object s, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= presets.Count) return;
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Mode m = presets[e.Index];
            bool sel = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
            bool active = m.Same(current);
            bool usable = m.Width >= MinSide && m.Height >= MinSide;

            using (SolidBrush wb = new SolidBrush(Color.White))
                g.FillRectangle(wb, e.Bounds);

            Rectangle row = new Rectangle(T.Z(2), e.Bounds.Top + T.Z(2), list.Width - T.Z(8), e.Bounds.Height - T.Z(4));
            // 正在使用的这条：浅绿底 + 绿点；其余选中：浅蓝底
            if (active) Draw.FillRound(g, T.ActiveSoft, row, T.Z(8));
            else if (sel) Draw.FillRound(g, T.AccentSoft, row, T.Z(8));

            int cy = row.Y + row.Height / 2;
            int dot = T.Z(8);
            if (active)
            {
                using (SolidBrush b = new SolidBrush(T.Active))
                    g.FillEllipse(b, row.X + T.Z(14), cy - dot / 2, dot, dot);
            }
            else
            {
                using (Pen p = new Pen(Color.FromArgb(198, 205, 216), 1.3f))
                    g.DrawEllipse(p, row.X + T.Z(14), cy - dot / 2, dot, dot);
            }

            Color labelColor = usable ? T.Text : Color.FromArgb(166, 172, 182);
            TextRenderer.DrawText(g, m.Label, active ? T.Bold : T.Base,
                new Rectangle(row.X + T.Z(36), row.Y, T.Z(200), row.Height), labelColor,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix);

            bool exists = HasMode(m.Width, m.Height);
            string badge;
            Color badgeColor;
            if (!usable) { badge = "宽高需 ≥ " + MinSide + "，已禁用"; badgeColor = Color.FromArgb(196, 106, 32); }
            else if (exists) { badge = TopRefresh(m.Width, m.Height) + " Hz"; badgeColor = T.Sub; }
            else { badge = "应用中自动创建"; badgeColor = T.Warn; }

            TextRenderer.DrawText(g, badge, T.Small,
                new Rectangle(row.Right - T.Z(150), row.Y, T.Z(138), row.Height), badgeColor,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Right | TextFormatFlags.NoPrefix);

            using (Pen p = new Pen(Color.FromArgb(240, 242, 246)))
                g.DrawLine(p, row.X + T.Z(14), row.Bottom, row.Right - T.Z(14), row.Bottom);
        }

        // ────────── 数据 ──────────
        void RefreshModes()
        {
            modeMap.Clear();
            DEVMODE dm = new DEVMODE();
            dm.dmSize = (ushort)Marshal.SizeOf(typeof(DEVMODE));
            int i = 0;
            while (Native.EnumDisplaySettings(null, i, ref dm))
            {
                if (dm.dmBitsPerPel == 32 || dm.dmBitsPerPel == 0)
                {
                    string key = dm.dmPelsWidth + "x" + dm.dmPelsHeight;
                    if (!modeMap.ContainsKey(key)) modeMap[key] = new List<int>();
                    int f = (int)dm.dmDisplayFrequency;
                    if (f > 0 && !modeMap[key].Contains(f)) modeMap[key].Add(f);
                }
                i++;
                if (i > 4000) break;
            }
        }

        bool HasMode(int w, int h) { return modeMap.ContainsKey(w + "x" + h); }

        int TopRefresh(int w, int h)
        {
            if (!modeMap.ContainsKey(w + "x" + h)) return 0;
            int best = 0;
            foreach (int f in modeMap[w + "x" + h]) if (f > best) best = f;
            return best;
        }

        void ReadCurrent()
        {
            DEVMODE dm = new DEVMODE();
            dm.dmSize = (ushort)Marshal.SizeOf(typeof(DEVMODE));
            if (Native.EnumDisplaySettings(null, Native.ENUM_CURRENT_SETTINGS, ref dm))
            {
                current.Width = (int)dm.dmPelsWidth;
                current.Height = (int)dm.dmPelsHeight;
                current.Refresh = (int)dm.dmDisplayFrequency;
            }
            else { current.Width = 0; current.Height = 0; current.Refresh = 0; }
        }

        bool Usable(Mode m) { return m != null && m.Width >= MinSide && m.Height >= MinSide; }

        static bool SameList(List<Mode> a, List<Mode> b)
        {
            if (a == null || b == null || a.Count != b.Count) return false;
            for (int i = 0; i < a.Count; i++) if (!a[i].Same(b[i])) return false;
            return true;
        }

        void Reload()
        {
            RefreshModes();
            ReadCurrent();

            list.BeginUpdate();
            list.Items.Clear();
            foreach (Mode m in presets) list.Items.Add(m.Label);
            list.EndUpdate();

            lbCurrent.Text = current.Width > 0
                ? "当前  " + current.Width + " × " + current.Height + "  ·  " + current.Refresh + " Hz"
                : "当前分辨率未知";

            for (int i = 0; i < presets.Count; i++)
                if (presets[i].Same(current)) list.SelectedIndex = i;

            // 原始分辨率是从这台机器取到的那一次，按钮文案跟着它走（不是写死的 2560×1600）
            if (btnRestore != null && initialW > 0)
            {
                btnRestore.Text = "还原 " + initialW + " × " + initialH;
                btnRestore.Enabled = !(current.Width == initialW && current.Height == initialH);
            }

            UpdateButtons();
            FitWindow();
        }

        // 窗口高度跟着列表走，不留空白
        void FitWindow()
        {
            int rows = presets.Count;
            if (rows < 3) rows = 3;
            if (rows > 5) rows = 5;          // 5 条及以上固定高度，用滚动列表
            int lh = rows * T.Z(32);
            list.SetBounds(T.Z(6), T.Z(40), T.Z(534), lh);
            cardTop.Height = T.Z(40) + lh + T.Z(10);
            cardBottom.Top = cardTop.Bottom + T.Z(10);
            ClientSize = new Size(T.Z(570), cardBottom.Bottom + T.Z(10));
            ApplyRoundRegion();
        }
        void UpdateButtons()
        {
            int i = list.SelectedIndex;
            bool has = i >= 0 && i < presets.Count;
            bool okSel = has && Usable(presets[i]);
            btnApply.Enabled = okSel;
            btnDel.Enabled = has;
        }

        void SetStatus(string text, bool ok)
        {
            lbStatus.Text = text;
            lbStatus.ForeColor = ok ? T.Ok : T.Sub;
        }

        // ────────── 切换 ──────────
        void ApplyMode(int w, int h, bool silent)
        {
            RefreshModes();
            if (w <= 0 || h <= 0) return;
            if (w < MinSide || h < MinSide) return;   // ini 里被禁用的条目，托盘误点也不去创建

            if (!HasMode(w, h))
            {
                if (!silent) { SetStatus("显卡正在创建 " + w + " × " + h + " …", true); Application.DoEvents(); }
                if (NvDisp.Create(w, h, current.Refresh > 0 ? current.Refresh : 240) == 0)
                {
                    RefreshModes();
                    if (HasMode(w, h) && Commit(w, h, ChooseRefresh(w, h)))
                    {
                        AfterSwitch(w, h, silent);
                        if (!silent) SetStatus("已创建并切换到 " + w + " × " + h, true);
                        return;
                    }
                }

                Mode near = Nearest(w, h);
                if (near != null && !(near.Width == w && near.Height == h)
                    && Commit(near.Width, near.Height, ChooseRefresh(near.Width, near.Height)))
                {
                    AfterSwitch(near.Width, near.Height, silent);
                    if (!silent) SetStatus("驱动没有 " + w + " × " + h + "，已用最接近的 " + near.Label, false);
                    return;
                }
                if (!silent) SetStatus("切换失败：驱动不接受 " + w + " × " + h, false);
                return;
            }

            int freq = ChooseRefresh(w, h);
            if (Commit(w, h, freq)) AfterSwitch(w, h, silent);
            else if (!silent) SetStatus("切换失败：显卡驱动拒绝了该模式", false);
        }

        int ChooseRefresh(int w, int h)
        {
            List<int> fs = modeMap[w + "x" + h];
            if (current.Refresh > 0 && fs.Contains(current.Refresh)) return current.Refresh;
            return TopRefresh(w, h);
        }

        int ProbeAnyRefresh(int w, int h)
        {
            int[] cand = new int[] { 240, 165, 144, 120, 100, 90, 75, 60, 59, 50, 30 };
            foreach (int f in cand)
            {
                DEVMODE dm = BuildDm(w, h, f, 32);
                if (Native.ChangeDisplaySettingsEx(null, ref dm, IntPtr.Zero, Native.CDS_TEST, IntPtr.Zero) == Native.DISP_CHANGE_SUCCESSFUL)
                    return f;
            }
            DEVMODE d2 = BuildDm(w, h, 0, 32);
            if (Native.ChangeDisplaySettingsEx(null, ref d2, IntPtr.Zero, Native.CDS_TEST, IntPtr.Zero) == Native.DISP_CHANGE_SUCCESSFUL)
                return -1;
            return 0;
        }

        DEVMODE BuildDm(int w, int h, int freq, int bpp)
        {
            DEVMODE dm = new DEVMODE();
            dm.dmSize = (ushort)Marshal.SizeOf(typeof(DEVMODE));
            dm.dmPelsWidth = (uint)w;
            dm.dmPelsHeight = (uint)h;
            dm.dmBitsPerPel = (uint)bpp;
            dm.dmFields = Native.DM_PELSWIDTH | Native.DM_PELSHEIGHT | Native.DM_BITSPERPEL;
            if (freq > 0) { dm.dmDisplayFrequency = (uint)freq; dm.dmFields |= Native.DM_DISPLAYFREQUENCY; }
            return dm;
        }

        bool Commit(int w, int h, int freq)
        {
            DEVMODE dm = BuildDm(w, h, freq, 32);
            int res = Native.ChangeDisplaySettingsEx(null, ref dm, IntPtr.Zero, Native.CDS_UPDATEREGISTRY, IntPtr.Zero);
            return res == Native.DISP_CHANGE_SUCCESSFUL || res == Native.DISP_CHANGE_RESTART;
        }

        void AfterSwitch(int w, int h, bool silent)
        {
            lastW = w; lastH = h; SaveConfig();
            Reload();
            if (!silent)
            {
                SetStatus("已切换到 " + w + " × " + h + "  ·  " + current.Refresh + " Hz", true);
                try { tray.ShowBalloonTip(1600, "已切换分辨率", w + " × " + h, ToolTipIcon.None); } catch { }
            }
        }

        // 找驱动里最接近的可用模式：先保高度，再比宽度
        Mode Nearest(int w, int h)
        {
            Mode best = null;
            long bestScore = long.MaxValue;
            foreach (KeyValuePair<string, List<int>> kv in modeMap)
            {
                string[] p = kv.Key.Split('x');
                if (p.Length != 2) continue;
                int mw, mh;
                if (!int.TryParse(p[0], out mw) || !int.TryParse(p[1], out mh)) continue;

                long dw = Math.Abs((long)mw - w);
                long dh = Math.Abs((long)mh - h);
                long score = dh == 0 ? dw : dw * 4 + dh * 20;
                if (score < bestScore || (score == bestScore && best != null && mw < best.Width))
                {
                    bestScore = score;
                    best = new Mode(mw, mh);
                }
            }
            return best;
        }

        // 添加：驱动没有的尺寸，先真正创建出来，再放进列表（不切换）
        void AddOrCreate(int w, int h)
        {
            if (w <= 0 || h <= 0) return;
            if (w < MinSide || h < MinSide) { SetStatus("宽和高都不能低于 " + MinSide, false); return; }
            RefreshModes();

            if (!HasMode(w, h))
            {
                int keepW = current.Width, keepH = current.Height;
                SetStatus("正在让显卡创建 " + w + " × " + h + " …", true);
                Application.DoEvents();
                int r = NvDisp.Create(w, h, current.Refresh > 0 ? current.Refresh : 240);
                if (r != 0)
                {
                    SetStatus("创建失败：" + NvDisp.LastError, false);
                    return;
                }
                // 创建后驱动会直接切过去，先切回原来的，等用户点「应用」
                if (keepW > 0) Commit(keepW, keepH, ChooseRefresh(keepW, keepH));
                RefreshModes();
                if (!HasMode(w, h))
                {
                    SetStatus("驱动没有接受 " + w + " × " + h + "，显示器可能不支持该时序", false);
                    return;
                }
            }

            AddPreset(new Mode(w, h));
            SetStatus("已创建 " + w + " × " + h + "，选中后点「应用」即可切换", true);
        }
        void CreateAndApply(int w, int h)
        {
            RefreshModes();
            if (w <= 0 || h <= 0) return;

            if (HasMode(w, h))
            {
                AddPreset(new Mode(w, h));
                ApplyMode(w, h, false);
                return;
            }

            SetStatus("正在尝试 " + w + " × " + h + " …", true);
            Application.DoEvents();

            int f = ProbeAnyRefresh(w, h);
            if (f != 0 && Commit(w, h, f))
            {
                AddPreset(new Mode(w, h));
                AfterSwitch(w, h, false);
                return;
            }

            Mode near = Nearest(w, h);
            if (near != null && Commit(near.Width, near.Height, ChooseRefresh(near.Width, near.Height)))
            {
                AfterSwitch(near.Width, near.Height, true);
                SetStatus("驱动不提供 " + w + " × " + h + "，已切到最接近的 " + near.Label, false);
                try
                {
                    tray.ShowBalloonTip(2600, "已切换到 " + near.Label,
                        "显卡驱动没有 " + w + " × " + h + " 这个模式，这是最接近的可用尺寸。", ToolTipIcon.None);
                }
                catch { }
                return;
            }
            SetStatus("切换失败：驱动不接受 " + w + " × " + h, false);
        }

        void ShowModeList()
        {
            RefreshModes();
            List<string> keys = new List<string>(modeMap.Keys);
            keys.Sort(delegate(string a, string b)
            {
                string[] pa = a.Split('x'), pb = b.Split('x');
                long va = long.Parse(pa[0]) * 100000 + long.Parse(pa[1]);
                long vb = long.Parse(pb[0]) * 100000 + long.Parse(pb[1]);
                return va.CompareTo(vb);
            });

            Form f = new Form();
            f.Text = "驱动支持的分辨率";
            f.ClientSize = new Size(T.Z(372), T.Z(452));
            f.StartPosition = FormStartPosition.CenterParent;
            f.BackColor = T.Bg;
            f.Font = T.Base;
            f.FormBorderStyle = FormBorderStyle.FixedSingle;
            f.MaximizeBox = false; f.MinimizeBox = false;

            TextBox tb = new TextBox();
            tb.Multiline = true; tb.ReadOnly = true; tb.ScrollBars = ScrollBars.Vertical;
            SB(tb, 16, 16, 340, 384);
            tb.BorderStyle = BorderStyle.FixedSingle;
            tb.BackColor = Color.White;
            tb.Font = new Font("Consolas", 9f);

            StringBuilder sb = new StringBuilder();
            foreach (string k in keys)
            {
                List<int> fs = modeMap[k];
                fs.Sort();
                sb.Append(k.Replace("x", " × "));
                sb.Append("   ");
                for (int i = fs.Count - 1; i >= 0; i--) { sb.Append(fs[i]); sb.Append("Hz  "); }
                sb.AppendLine();
            }
            tb.Text = sb.ToString();
            f.Controls.Add(tb);

            FlatButton btnClose = MkButton("关闭", 268, 410, 88, true);
            btnClose.Click += delegate { f.Close(); };
            f.Controls.Add(btnClose);

            f.ShowDialog(this);
        }

        // ────────── 预设 ──────────
        // 重置：把驱动里除默认预设（ini 里的 defaultN）之外的自定义分辨率全删掉；缺失的补建回来
        void ResetToDefaults()
        {
            // 每次重置前重读 ini：用户可能刚改过 defaultN，改几条就是几条
            List<Mode> fromIni = ReadDefaultsFromIni();
            if (fromIni.Count > 0) defaultPresets = fromIni;

            List<Mode> defs = new List<Mode>();
            int dropped = 0;
            foreach (Mode d in defaultPresets)
            {
                if (d.Width >= MinSide && d.Height >= MinSide) defs.Add(d);
                else dropped++;
            }
            if (defs.Count == 0) { defs = BuiltinDefaultList(); dropped = 0; }

            string ask = "重置会做三件事：\n\n"
                + "1. 把预设列表恢复成 ini 里的 " + defs.Count + " 条默认预设；\n"
                + "2. 删除显卡驱动里其它所有自定义分辨率；\n"
                + "3. 缺失的默认预设会重新创建。\n\n"
                + (dropped > 0 ? "注意：有 " + dropped + " 条默认预设低于 " + MinSide + "，本次会被跳过。\n\n" : "")
                + "确定继续吗？";
            if (!RsDialog.Confirm(this, "重置为默认预设", ask, "重置", true)) return;

            Cursor = Cursors.WaitCursor;
            SetStatus("正在清理多余的自定义分辨率…", true);
            Application.DoEvents();

            // 若当前正停在非默认的自定义分辨率上，先切回初始分辨率，否则那条删不掉
            RefreshModes();
            ReadCurrent();
            bool onDef = false;
            foreach (Mode d in defs) if (d.Width == current.Width && d.Height == current.Height) onDef = true;
            if (!onDef && initialW > 0 && initialH > 0 && HasMode(initialW, initialH))
                Commit(initialW, initialH, ChooseRefresh(initialW, initialH));

            int removed = 0;
            string err = null;
            int failed = 0;
            HashSet<string> skip = new HashSet<string>();
            for (int guard = 0; guard < 300; guard++)
            {
                List<int[]> cur = NvDisp.ListCustom();
                if (cur.Count == 0) break;

                int[] victim = null;
                HashSet<string> kept = new HashSet<string>();
                foreach (int[] s in cur)
                {
                    string key = s[0] + "x" + s[1];
                    if (skip.Contains(key)) { kept.Add(key); continue; }
                    bool isDef = false;
                    foreach (Mode d in defs) if (d.Width == s[0] && d.Height == s[1]) { isDef = true; break; }
                    if (!isDef) { victim = s; break; }                       // 非默认 -> 删
                    if (!kept.Add(key)) { victim = s; break; }               // 默认项重复 -> 删多余那条
                }
                if (victim == null) break;

                string vkey = victim[0] + "x" + victim[1];
                int r = NvDisp.DeleteCustom(victim[0], victim[1]);
                if (r != 0)
                {
                    // 驱动把这条留在“试应用”状态时会拒绝删除：先 revert 再试
                    NvDisp.RevertTrial();
                    System.Threading.Thread.Sleep(250);
                    Application.DoEvents();
                    r = NvDisp.DeleteCustom(victim[0], victim[1]);
                }
                if (r != 0)
                {
                    // 还不行就切回初始分辨率再试一次
                    if (initialW > 0 && initialH > 0 && HasMode(initialW, initialH))
                    {
                        Commit(initialW, initialH, ChooseRefresh(initialW, initialH));
                        System.Threading.Thread.Sleep(350);
                        Application.DoEvents();
                        r = NvDisp.DeleteCustom(victim[0], victim[1]);
                    }
                }
                if (r != 0)
                {
                    failed++;
                    skip.Add(vkey);
                    if (err == null) err = vkey.Replace("x", " × ") + " 删不掉（" + NvDisp.LastError + "）";
                    continue;
                }
                removed++;
                Application.DoEvents();
            }

            // 五项预设若在驱动里已经不存在（被删过 / 被挤掉），补建回来。
            // 注意不能用 HasMode 判断：时序删掉后 Windows 的模式列表还会残留一会儿。
            int rebuilt = 0;
            HashSet<string> inDriver = new HashSet<string>();
            foreach (int[] s in NvDisp.ListCustom()) inDriver.Add(s[0] + "x" + s[1]);
            foreach (Mode d in defs)
            {
                if (inDriver.Contains(d.Width + "x" + d.Height)) continue;
                if (NvDisp.Create(d.Width, d.Height, current.Refresh > 0 ? current.Refresh : 240) == 0)
                {
                    rebuilt++;
                    RefreshModes();
                    if (initialW > 0 && initialH > 0 && HasMode(initialW, initialH))
                        Commit(initialW, initialH, ChooseRefresh(initialW, initialH));
                }
                Application.DoEvents();
            }

            // 收尾：把显示切回初始分辨率（删时序后驱动有时会自己换一个模式）
            RefreshModes();
            ReadCurrent();
            if (initialW > 0 && initialH > 0 && HasMode(initialW, initialH)
                && (current.Width != initialW || current.Height != initialH))
                Commit(initialW, initialH, ChooseRefresh(initialW, initialH));

            presets = defs;
            SaveConfig();
            RefreshModes();
            Reload();
            BuildTrayMenu();
            Cursor = Cursors.Default;

            string msg = removed > 0 ? "已清理 " + removed + " 个多余的自定义分辨率" : "没有多余的自定义分辨率";
            if (rebuilt > 0) msg += "，补建 " + rebuilt + " 项预设";
            if (failed > 0) { SetStatus(err + "，其余 " + removed + " 项已清理", false); return; }
            SetStatus(msg + "，预设已恢复为 " + defs.Count + " 项", true);
        }

        void AddPreset(Mode m)
        {
            foreach (Mode p in presets) if (p.Same(m)) return;
            presets.Add(m);
            SaveConfig();
            Reload();
            BuildTrayMenu();   // 托盘列表跟着变，不用等下次开窗口才同步
        }

        // 删除：既从本程序的预设列表移除，也把显卡驱动里对应的自定义分辨率删掉
        void DeleteSelected()
        {
            int i = list.SelectedIndex;
            if (i < 0) return;
            Mode m = presets[i];

            bool inDriver = false;
            try
            {
                foreach (int[] s in NvDisp.ListCustom())
                    if (s[0] == m.Width && s[1] == m.Height) { inDriver = true; break; }
            }
            catch { }

            // 删除是不可撤销的（驱动里那条也会消失），先确认
            string ask = "确定删除 " + m.Label + " 这条预设吗？"
                + (inDriver ? "\n\n这条分辨率存在于显卡驱动中，会一并从 NVIDIA 的自定义分辨率里删除。" : "")
                + (m.Same(current) ? "\n\n它正是当前正在使用的分辨率，删除前会先切回原始分辨率。" : "");
            if (!RsDialog.Confirm(this, "删除预设", ask, "删除", true)) return;

            string tail = "";
            bool ok = true;
            if (inDriver)
            {
                Cursor = Cursors.WaitCursor;
                SetStatus("正在从显卡驱动删除 " + m.Label + "…", true);
                Application.DoEvents();

                // 当前停在这条上时驱动必定拒绝删除，先切走（初始分辨率优先，其次任一非本条的预设）
                int swW = 0, swH = 0;
                if (initialW > 0 && initialH > 0 && (initialW != m.Width || initialH != m.Height)
                    && HasMode(initialW, initialH))
                { swW = initialW; swH = initialH; }
                else
                {
                    foreach (Mode d in defaultPresets)
                        if ((d.Width != m.Width || d.Height != m.Height) && HasMode(d.Width, d.Height))
                        { swW = d.Width; swH = d.Height; break; }
                }

                ReadCurrent();
                if (current.Width == m.Width && current.Height == m.Height && swW > 0)
                {
                    Commit(swW, swH, ChooseRefresh(swW, swH));
                    System.Threading.Thread.Sleep(400);
                    Application.DoEvents();
                }

                int r = NvDisp.DeleteCustom(m.Width, m.Height);
                if (r != 0)
                {
                    // 被驱动留在“试应用”状态的条目：先 revert 再删
                    NvDisp.RevertTrial();
                    System.Threading.Thread.Sleep(250);
                    Application.DoEvents();
                    r = NvDisp.DeleteCustom(m.Width, m.Height);
                }
                if (r != 0 && swW > 0)
                {
                    Commit(swW, swH, ChooseRefresh(swW, swH));
                    System.Threading.Thread.Sleep(400);
                    Application.DoEvents();
                    r = NvDisp.DeleteCustom(m.Width, m.Height);
                }

                if (r == 0) tail = "，已从显卡驱动移除";
                else { tail = "（显卡驱动里那条删不掉：" + NvDisp.LastError + "）"; ok = false; }

                RefreshModes();
                Cursor = Cursors.Default;
            }

            presets.RemoveAt(i);
            SaveConfig();
            Reload();
            BuildTrayMenu();
            SetStatus("已删除 " + m.Label + tail, ok);
        }

        // ────────── 配置 ──────────
        // ini 里的 defaultN = 「默认预设」，用户可以直接改；presetN = 当前列表快照（程序维护）
        static readonly int[,] BuiltinDefaults = new int[,]
        {
            { 1856, 1600 }, { 1568, 1600 }, { 1440, 1600 }, { 1280, 1600 }, { 1280, 882 }
        };

        List<Mode> BuiltinDefaultList()
        {
            List<Mode> l = new List<Mode>();
            for (int i = 0; i < BuiltinDefaults.GetLength(0); i++)
                l.Add(new Mode(BuiltinDefaults[i, 0], BuiltinDefaults[i, 1]));
            return l;
        }

        // 只从 ini 里读 defaultN（用户可能刚刚手改过，所以每次重置前都重读一次）
        List<Mode> ReadDefaultsFromIni()
        {
            List<Mode> l = new List<Mode>();
            if (!File.Exists(iniPath)) return l;
            try
            {
                foreach (string raw in File.ReadAllLines(iniPath, Encoding.UTF8))
                {
                    string line = raw.Trim();
                    if (line.Length == 0 || line.StartsWith("#")) continue;
                    int eq = line.IndexOf('=');
                    if (eq < 0) continue;
                    string k = line.Substring(0, eq).Trim().ToLowerInvariant();
                    if (!k.StartsWith("default")) continue;
                    string[] p = line.Substring(eq + 1).Trim().Split('x');
                    if (p.Length != 2) continue;
                    int w = ToInt(p[0]), h = ToInt(p[1]);
                    if (w > 0 && h > 0) l.Add(new Mode(w, h));
                }
            }
            catch { }
            return l;
        }

        void LoadConfig()
        {
            presets = new List<Mode>();
            if (!File.Exists(iniPath))
            {
                defaultPresets = BuiltinDefaultList();
                presets = new List<Mode>(defaultPresets);
                SaveConfig();
                return;
            }
            try
            {
                foreach (string raw in File.ReadAllLines(iniPath, Encoding.UTF8))
                {
                    string line = raw.Trim();
                    if (line.Length == 0 || line.StartsWith("#")) continue;
                    int eq = line.IndexOf('=');
                    if (eq < 0) continue;
                    string k = line.Substring(0, eq).Trim();
                    string v = line.Substring(eq + 1).Trim();
                    if (k == "initialW") initialW = ToInt(v);
                    else if (k == "initialH") initialH = ToInt(v);
                    else if (k == "lastW") lastW = ToInt(v);
                    else if (k == "lastH") lastH = ToInt(v);
                    else if (k == "applyOnStart") applyOnStart = v == "1";
                    else if (k == "showOnBoot") showOnBoot = v == "1";
                    else if (k.StartsWith("preset"))
                    {
                        string[] p = v.Split('x');
                        if (p.Length == 2)
                        {
                            int w = ToInt(p[0]), h = ToInt(p[1]);
                            if (w > 0 && h > 0) presets.Add(new Mode(w, h));
                        }
                    }
                }
            }
            catch { }
            defaultPresets = ReadDefaultsFromIni();
            if (defaultPresets.Count == 0) defaultPresets = BuiltinDefaultList();
            if (presets.Count == 0) presets = new List<Mode>(defaultPresets);
        }

        static int ToInt(string s)
        {
            int r;
            return int.TryParse(s, out r) ? r : 0;
        }

        void SaveConfig()
        {
            try
            {
                // 用户可能刚手改过 ini 里的 defaultN，写回前先按文件内容同步一次，别把他的手改冲掉
                List<Mode> diskDefs = ReadDefaultsFromIni();
                if (diskDefs.Count > 0) defaultPresets = diskDefs;

                StringBuilder sb = new StringBuilder();
                sb.AppendLine("# ═══════════════════════════════════════════════════════════════");
                sb.AppendLine("# ResSwitch 配置文件（UTF-8）。删掉这个文件 = 恢复出厂设置。");
                sb.AppendLine("# 格式一律是「键=值」；以 # 开头的是注释，可以随便写、随便删。");
                sb.AppendLine("# ═══════════════════════════════════════════════════════════════");
                sb.AppendLine();
                sb.AppendLine("# ── 这台电脑的原始分辨率 ──");
                sb.AppendLine("# 第一次启动时自动读取并存下，之后不再改。它决定窗口里那个「还原」按钮");
                sb.AppendLine("# 以及托盘里「还原 W × H」是切回哪个分辨率。换机器（或驱动不再提供这个尺寸）");
                sb.AppendLine("# 时程序会自动重新读取一次。一般不需要手改。");
                sb.AppendLine("initialW=" + initialW);
                sb.AppendLine("initialH=" + initialH);
                sb.AppendLine();
                sb.AppendLine("# ── 上一次应用的分辨率 ──");
                sb.AppendLine("# 程序自己记录用；勾选「启动时应用上次分辨率」时，开机就切回这里。");
                sb.AppendLine("# 如果它已经等于当前分辨率，启动时不会再做任何切换动作。");
                sb.AppendLine("lastW=" + lastW);
                sb.AppendLine("lastH=" + lastH);
                sb.AppendLine();
                sb.AppendLine("# ── 开机自动应用上次分辨率 ──");
                sb.AppendLine("# 1 = 开，0 = 关（等价于托盘菜单里那个勾选项）。");
                sb.AppendLine("applyOnStart=" + (applyOnStart ? "1" : "0"));
                sb.AppendLine();
                sb.AppendLine("# ── 开机启动时要不要弹出主窗口 ──");
                sb.AppendLine("# 1 = 开机后直接弹出主窗口；0 = 静默驻留托盘，不弹窗（默认）。");
                sb.AppendLine("# 只在勾选了「开机自启动」时才有意义，等价于托盘菜单里那一条。");
                sb.AppendLine("showOnBoot=" + (showOnBoot ? "1" : "0"));
                sb.AppendLine();
                sb.AppendLine("# ── 默认预设（点「重置」时列表恢复成这几条） ──");
                sb.AppendLine("# 想几条就写几条：default0、default1、default2…（编号要连续，别跳号）。");
                sb.AppendLine("# 点「重置」时程序还会清理显卡驱动里多出来的自定义分辨率，只保留这里列出的尺寸。");
                sb.AppendLine("#");
                sb.AppendLine("# ★ 注意：宽和高都不得低于 " + MinSide + "。低于 " + MinSide + " 的尺寸多半算不出时序，");
                sb.AppendLine("#   程序会把这一条判为无效（列表里灰掉、不能应用），请不要写低于 " + MinSide + " 的值。");
                sb.AppendLine("#   单条最多 5 条时窗口正好放得下，超过 5 条会变成可滚动列表。");
                for (int i = 0; i < defaultPresets.Count; i++)
                    sb.AppendLine("default" + i + "=" + defaultPresets[i].Width + "x" + defaultPresets[i].Height);
                sb.AppendLine();
                sb.AppendLine("# ── 当前预设列表（程序自动维护，一般不用手改） ──");
                sb.AppendLine("# 你在窗口里添加 / 删除条目后，这里会跟着变；重置时会恢复成上面的 defaultN。");
                for (int i = 0; i < presets.Count; i++)
                    sb.AppendLine("preset" + i + "=" + presets[i].Width + "x" + presets[i].Height);
                File.WriteAllText(iniPath, sb.ToString(), Encoding.UTF8);
            }
            catch { }
        }

        // ────────── 托盘 ──────────
        // 自己注册一个 AppUserModelID：托盘气泡（Win11 上是通知）、任务栏分组、
        // 任务管理器都靠它判断「这是哪个应用、该用哪个图标」。
        const string Aumid = "ResSwitch.Tray.1";

        void ApplyAppIdentity()
        {
            try { Native.SetCurrentProcessExplicitAppUserModelID(Aumid); } catch { }
            try
            {
                string exe = Application.ExecutablePath;
                string icoFile = Path.Combine(Path.GetDirectoryName(exe), "ResSwitch.ico");
                string iconUri = File.Exists(icoFile) ? icoFile : exe;

                using (RegistryKey k = Registry.CurrentUser.CreateSubKey(@"Software\Classes\AppUserModelId\" + Aumid))
                {
                    if (k == null) return;
                    if (!Equals(k.GetValue("DisplayName"), "ResSwitch"))
                        k.SetValue("DisplayName", "ResSwitch", RegistryValueKind.String);
                    if (!Equals(k.GetValue("IconUri"), iconUri))
                        k.SetValue("IconUri", iconUri, RegistryValueKind.String);
                }
            }
            catch { }
        }

        void BuildTray()
        {
            tray = new NotifyIcon();
            tray.Icon = Icon != null ? Icon : SystemIcons.Application;
            tray.Text = "ResSwitch";
            tray.Visible = true;
            tray.MouseClick += delegate(object s, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left) OpenWindow();
            };
            BuildTrayMenu();
        }

        // 托盘菜单里需要「每次弹出前同步」的几项（分辨率可能在窗口里、命令行里、
        // 甚至别的软件里被改过，菜单不能拿着开机时那份状态一直用）
        ToolStripMenuItem trayHeadItem, trayRestoreItem, trayAutoItem, trayBootShowItem;
        readonly List<ToolStripMenuItem> trayPresetItems = new List<ToolStripMenuItem>();
        bool trayOpeningHooked;

        void RefreshTrayMenuState()
        {
            // 只刷新「当前是哪个分辨率」这类动态状态，不重建 Items，避免正在弹出时被清空
            Reload();
            if (trayHeadItem != null)
                trayHeadItem.Text = current.Width > 0
                    ? "当前 " + current.Width + " × " + current.Height + "  ·  " + current.Refresh + " Hz"
                    : "当前分辨率未知";
            for (int i = 0; i < trayPresetItems.Count && i < presets.Count; i++)
            {
                Mode mm = presets[i];
                trayPresetItems[i].Checked = mm.Same(current);
                trayPresetItems[i].Enabled = Usable(mm);
            }
            if (trayRestoreItem != null)
            {
                trayRestoreItem.Text = "还原 " + initialW + " × " + initialH;
                trayRestoreItem.Enabled = initialW > 0 && !(current.Width == initialW && current.Height == initialH);
            }
            if (trayAutoItem != null) trayAutoItem.Checked = IsAutostartOn();
            if (trayBootShowItem != null)
            {
                bool auto = IsAutostartOn();
                trayBootShowItem.Checked = showOnBoot;
                trayBootShowItem.Enabled = auto;
                trayBootShowItem.ToolTipText = auto
                    ? (showOnBoot ? "开机后会直接弹出主窗口" : "开机后只驻留托盘，不弹窗口")
                    : "先勾选「开机自启动」";
            }
        }

        void BuildTrayMenu()
        {
            if (trayMenu == null) trayMenu = new ContextMenuStrip();
            if (!trayOpeningHooked)
            {
                trayOpeningHooked = true;
                trayMenu.Opening += delegate { try { RefreshTrayMenuState(); } catch { } };
            }
            trayMenu.Items.Clear();
            trayMenu.Font = T.Base;
            trayPresetItems.Clear();

            ToolStripMenuItem head = new ToolStripMenuItem(current.Width > 0
                ? "当前 " + current.Width + " × " + current.Height + "  ·  " + current.Refresh + " Hz"
                : "当前分辨率未知");
            head.Enabled = false;
            trayHeadItem = head;
            trayMenu.Items.Add(head);
            trayMenu.Items.Add(new ToolStripSeparator());

            foreach (Mode m in presets)
            {
                Mode mm = m;
                ToolStripMenuItem it = new ToolStripMenuItem(mm.Label);
                it.Checked = mm.Same(current);
                if (!Usable(mm)) { it.Enabled = false; it.ToolTipText = "宽高低于 " + MinSide + "，已在 ini 里禁用"; }
                else if (!HasMode(mm.Width, mm.Height)) it.ToolTipText = "驱动未提供";
                it.Click += delegate
                {
                    ApplyMode(mm.Width, mm.Height, false);
                    BuildTrayMenu();   // 切完就把「当前」「还原」等状态同步掉
                };
                trayPresetItems.Add(it);
                trayMenu.Items.Add(it);
            }

            ToolStripMenuItem restore = new ToolStripMenuItem("还原 " + initialW + " × " + initialH);
            restore.Enabled = initialW > 0 && !(current.Width == initialW && current.Height == initialH);
            restore.Click += delegate
            {
                ApplyMode(initialW, initialH, false);
                BuildTrayMenu();
            };
            trayRestoreItem = restore;
            trayMenu.Items.Add(restore);

            trayMenu.Items.Add(new ToolStripSeparator());

            ToolStripMenuItem open = new ToolStripMenuItem("打开主窗口");
            open.Font = new Font(T.Base, FontStyle.Bold);
            open.Click += delegate { OpenWindow(); };
            trayMenu.Items.Add(open);

            ToolStripMenuItem auto = new ToolStripMenuItem("开机自启动");
            auto.Checked = IsAutostartOn();
            auto.Click += delegate { SetAutostart(!auto.Checked); BuildTrayMenu(); };
            trayMenu.Items.Add(auto);

            // 开机启动后：弹出主窗口，还是只在托盘里安静待着
            ToolStripMenuItem bootShow = new ToolStripMenuItem("开机启动后显示窗口");
            bootShow.Checked = showOnBoot;
            bootShow.Enabled = IsAutostartOn();
            bootShow.ToolTipText = IsAutostartOn()
                ? (showOnBoot ? "开机后会直接弹出主窗口" : "开机后只驻留托盘，不弹窗口")
                : "先勾选「开机自启动」";
            bootShow.Click += delegate
            {
                showOnBoot = !showOnBoot;
                SaveConfig();
                BuildTrayMenu();
                SetStatus(showOnBoot ? "开机启动后会弹出主窗口" : "开机启动后只驻留托盘，不弹窗口", true);
            };
            trayMenu.Items.Add(bootShow);

            ToolStripMenuItem aa = new ToolStripMenuItem("启动时应用上次分辨率");
            aa.Checked = applyOnStart;
            aa.Click += delegate { applyOnStart = !applyOnStart; SaveConfig(); BuildTrayMenu(); };
            trayMenu.Items.Add(aa);

            trayMenu.Items.Add(new ToolStripSeparator());
            ToolStripMenuItem quit = new ToolStripMenuItem("退出 ResSwitch");
            quit.Click += delegate { QuitApp(); };
            trayMenu.Items.Add(quit);

            trayAutoItem = auto;
            trayBootShowItem = bootShow;
            tray.ContextMenuStrip = trayMenu;
        }

        bool animating;

        // 逐帧推进（不依赖消息循环的 WM_TIMER，保证每一帧都真的画出来）
        void StartAnim(bool show)
        {
            if (animating) return;
            animating = true;
            int frames = show ? 14 : 10;
            int from = Top;
            int dist = show ? T.Z(16) : T.Z(10);
            int stepTop = show ? from + dist : from;
            int endTop = show ? from : from + dist;
            if (show) { Top = stepTop; Opacity = 0; }

            for (int i = 1; i <= frames; i++)
            {
                double t = (double)i / frames;
                double k = 1 - Math.Pow(1 - t, 3);   // ease-out cubic：起步快、收尾稳
                if (show) { Opacity = k; Top = stepTop + (int)Math.Round((endTop - stepTop) * k); }
                else { Opacity = 1 - k; Top = stepTop + (int)Math.Round((endTop - stepTop) * k); }
                Application.DoEvents();
                System.Threading.Thread.Sleep(show ? 7 : 6);
            }

            Opacity = show ? 1 : 0;
            Top = endTop;
            if (!show) Hide();
            Opacity = 1;
            Top = show ? from : from;
            animating = false;
        }
        void OpenWindow()
        {
            // 有模态确认框（删除/重置/低值提示）正开着时，主窗体和它自己的控件是禁用状态，
            // 这时候别去抢焦点，否则确认框会被压到后面、看起来像“卡住了”。
            if (!Enabled) return;

            // 窗口本来就开着：只把它提到前台，什么都不重读、不重建。
            // 以前这里每次都 Reload()，会把预设列表清空重填 —— 表现为每次点托盘
            // 列表都闪一下、用户选中的行被跳回当前分辨率那一行。
            if (Visible && WindowState == FormWindowState.Normal)
            {
                Native.SetForegroundWindow(Handle);
                Activate();
                return;
            }

            // 从托盘/最小化恢复时才重新读一次 ini 里的 defaultN，让手改的默认预设立刻生效
            List<Mode> diskDefs = ReadDefaultsFromIni();
            if (diskDefs.Count > 0 && !SameList(diskDefs, defaultPresets)) defaultPresets = diskDefs;
            Reload();
            BuildTrayMenu();
            for (int i = 0; i < 60 && animating; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(10); }
            WindowState = FormWindowState.Normal;
            Show();
            Native.SetForegroundWindow(Handle);
            Activate();
            StartAnim(true);
        }

        void HideToTray()
        {
            if (!Visible) return;
            StartAnim(false);
            try { tray.ShowBalloonTip(1400, "ResSwitch 在后台运行", "右键托盘图标可切换分辨率。", ToolTipIcon.None); } catch { }
        }

        void QuitApp()
        {
            reallyExit = true;
            if (tray != null) { tray.Visible = false; tray.Dispose(); tray = null; }
            Application.Exit();
        }

        // ────────── 自启动 ──────────
        bool IsAutostartOn()
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKey))
                {
                    if (k == null) return false;
                    string v = (string)k.GetValue(RunValue);
                    return v != null && v.IndexOf(Application.ExecutablePath, StringComparison.OrdinalIgnoreCase) >= 0;
                }
            }
            catch { return false; }
        }

        void SetAutostart(bool on)
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKey, true))
                {
                    if (k == null) return;
                    if (on) k.SetValue(RunValue, "\"" + Application.ExecutablePath + "\" --boot");
                    else if (k.GetValue(RunValue) != null) k.DeleteValue(RunValue, false);
                }
                SetStatus(on ? "已开启开机自启动" : "已关闭开机自启动", true);
            }
            catch (Exception ex) { SetStatus("写入启动项失败：" + ex.Message, false); }
        }

    }

    // ══════════════════════  入口 ══════════════════════
    static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            Mutex mutex = new Mutex(true, "ResSwitch.SingleInstance");

            string direct = null;
            bool dump = false;
            bool showWindow = false;
            bool nearestMode = false;
            bool createMode = false;
            string create = null;
            bool delPresetMode = false;
            string delPreset = null;
            string nearest = null;
            bool bootStart = false;
            foreach (string a in args)
            {
                string t = a.Trim().ToLowerInvariant();
                if (t == "--dumpmodes") { dump = true; continue; }
                if (t == "--tray") continue;
                if (t == "--window") { showWindow = true; continue; }
                if (t == "--boot") { bootStart = true; continue; }
                if (t == "--nearest") { nearestMode = true; continue; }
                if (t == "--create") { createMode = true; continue; }
                if (t == "--delpreset") { delPresetMode = true; continue; }
                if (delPresetMode)
                {
                    string[] dd = t.Split('x');
                    if (dd.Length == 2 && IsNum(dd[0]) && IsNum(dd[1])) { delPreset = t; delPresetMode = false; continue; }
                }
                if (createMode)
                {
                    string[] cc = t.Split('x');
                    if (cc.Length == 2 && IsNum(cc[0]) && IsNum(cc[1])) { create = t; createMode = false; continue; }
                }
                string[] q = t.Split('x');
                if (nearestMode && q.Length == 2 && IsNum(q[0]) && IsNum(q[1])) { nearest = t; nearestMode = false; continue; }
                string[] p = t.Split('x');
                if (p.Length == 2 && IsNum(p[0]) && IsNum(p[1])) direct = t;
            }

            if (dump) { DumpModes(); return; }
            if (delPreset != null) { Environment.Exit(DeletePreset(delPreset)); return; }
            if (create != null)
            {
                string[] cp = create.Split('x');
                int cw = int.Parse(cp[0]), chh = int.Parse(cp[1]);
                int rc = NvDisp.Create(cw, chh, 240);
                if (rc != 0) { Environment.Exit(2); return; }
                Environment.Exit(0); return;
            }
            if (nearest != null) { Environment.Exit(NearestSwitch(nearest)); return; }
            if (direct != null) { Environment.Exit(DirectSwitch(direct)); return; }

            IntPtr h = Native.FindWindow(null, "ResSwitch");
            if (h != IntPtr.Zero)
            {
                // 开机自启动拉起时，如果已经有一个实例在跑，就别去抢窗口
                if (bootStart && !showWindow) return;
                Native.ShowWindow(h, Native.SW_RESTORE);
                Native.SetForegroundWindow(h);
                return;
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.ThreadException += delegate { };
            try
            {
                Application.Run(new MainForm(showWindow, bootStart));
            }
            catch (Exception ex)
            {
                File.WriteAllText(Path.Combine(Path.GetDirectoryName(Application.ExecutablePath), "ResSwitch-error.txt"), ex.ToString(), Encoding.UTF8);
                System.Diagnostics.Process.Start("notepad.exe", Path.Combine(Path.GetDirectoryName(Application.ExecutablePath), "ResSwitch-error.txt"));
            }
        }

        // --nearest WxH：切到驱动里最接近的可用分辨率（找不到目标时用）
        static int NearestSwitch(string spec)
        {
            string[] p = spec.Split('x');
            int w = int.Parse(p[0]), h = int.Parse(p[1]);
            int bestW = 0, bestH = 0;
            long bestScore = long.MaxValue;
            DEVMODE dm = new DEVMODE();
            dm.dmSize = (ushort)Marshal.SizeOf(typeof(DEVMODE));
            int i = 0;
            while (Native.EnumDisplaySettings(null, i, ref dm))
            {
                int mw = (int)dm.dmPelsWidth, mh = (int)dm.dmPelsHeight;
                long dw = Math.Abs((long)mw - w), dh = Math.Abs((long)mh - h);
                long score = dh == 0 ? dw : dw * 4 + dh * 20;
                if (score < bestScore) { bestScore = score; bestW = mw; bestH = mh; }
                i++;
                if (i > 4000) break;
            }
            if (bestW == 0) return 1;
            return DirectSwitch(bestW + "x" + bestH);
        }

        // --delpreset WxH：把某个尺寸从驱动自定义分辨率里删掉，并把它从 ResSwitch.ini 的预设中去掉
        static int DeletePreset(string spec)
        {
            string[] p = spec.Split('x');
            int w = int.Parse(p[0]), h = int.Parse(p[1]);

            // 当前就停在这条上时驱动会拒绝删除，先切到最大面积的其他模式
            DEVMODE cur = new DEVMODE();
            cur.dmSize = (ushort)Marshal.SizeOf(typeof(DEVMODE));
            if (Native.EnumDisplaySettings(null, Native.ENUM_CURRENT_SETTINGS, ref cur)
                && (int)cur.dmPelsWidth == w && (int)cur.dmPelsHeight == h)
            {
                int bw = 0, bh = 0;
                DEVMODE dm = new DEVMODE();
                dm.dmSize = (ushort)Marshal.SizeOf(typeof(DEVMODE));
                int i = 0;
                while (Native.EnumDisplaySettings(null, i, ref dm))
                {
                    int mw = (int)dm.dmPelsWidth, mh = (int)dm.dmPelsHeight;
                    if ((mw != w || mh != h) && (long)mw * mh > (long)bw * bh) { bw = mw; bh = mh; }
                    i++;
                    if (i > 4000) break;
                }
                if (bw > 0) { DirectSwitch(bw + "x" + bh); System.Threading.Thread.Sleep(1500); }
            }

            int r = NvDisp.DeleteCustom(w, h);
            if (r != 0)
            {
                NvDisp.RevertTrial();
                System.Threading.Thread.Sleep(400);
                r = NvDisp.DeleteCustom(w, h);
            }

            // 从 ini 的预设列表里去掉这一条并重新编号
            string ini = Path.Combine(Path.GetDirectoryName(Application.ExecutablePath), "ResSwitch.ini");
            if (File.Exists(ini))
            {
                List<string> keep = new List<string>();
                foreach (string raw in File.ReadAllLines(ini, Encoding.UTF8))
                {
                    string line = raw.Trim();
                    if (line.StartsWith("preset"))
                    {
                        int eq = line.IndexOf('=');
                        if (eq > 0 && line.Substring(eq + 1).Trim() == w + "x" + h) continue;
                    }
                    keep.Add(raw);
                }
                File.WriteAllLines(ini, keep.ToArray(), Encoding.UTF8);
            }
            return r == 0 ? 0 : 2;
        }

        static bool IsNum(string s)        {
            if (s.Length == 0) return false;
            foreach (char c in s) if (!char.IsDigit(c)) return false;
            return true;
        }

        static int DirectSwitch(string spec)
        {
            string[] p = spec.Split('x');
            int w = int.Parse(p[0]), h = int.Parse(p[1]);
            int freq = 0;
            DEVMODE tmp = new DEVMODE();
            tmp.dmSize = (ushort)Marshal.SizeOf(typeof(DEVMODE));
            int i = 0;
            while (Native.EnumDisplaySettings(null, i, ref tmp))
            {
                if ((int)tmp.dmPelsWidth == w && (int)tmp.dmPelsHeight == h && (int)tmp.dmDisplayFrequency > freq)
                    freq = (int)tmp.dmDisplayFrequency;
                i++;
                if (i > 4000) break;
            }
            DEVMODE dm = new DEVMODE();
            dm.dmSize = (ushort)Marshal.SizeOf(typeof(DEVMODE));
            dm.dmPelsWidth = (uint)w;
            dm.dmPelsHeight = (uint)h;
            dm.dmBitsPerPel = 32;
            dm.dmFields = Native.DM_PELSWIDTH | Native.DM_PELSHEIGHT | Native.DM_BITSPERPEL;
            if (freq > 0) { dm.dmDisplayFrequency = (uint)freq; dm.dmFields |= Native.DM_DISPLAYFREQUENCY; }
            int res = Native.ChangeDisplaySettingsEx(null, ref dm, IntPtr.Zero, Native.CDS_UPDATEREGISTRY, IntPtr.Zero);
            return res == Native.DISP_CHANGE_SUCCESSFUL ? 0 : 1;
        }

        static void DumpModes()
        {
            StringBuilder sb = new StringBuilder();
            DEVMODE d = new DEVMODE();
            d.dmSize = (ushort)Marshal.SizeOf(typeof(DEVMODE));
            if (Native.EnumDisplaySettings(null, Native.ENUM_CURRENT_SETTINGS, ref d))
                sb.AppendLine("current=" + d.dmPelsWidth + "x" + d.dmPelsHeight + "@" + d.dmDisplayFrequency);
            DEVMODE dm = new DEVMODE();
            dm.dmSize = (ushort)Marshal.SizeOf(typeof(DEVMODE));
            int i = 0;
            while (Native.EnumDisplaySettings(null, i, ref dm))
            {
                sb.AppendLine(dm.dmPelsWidth + "x" + dm.dmPelsHeight + "@" + dm.dmDisplayFrequency);
                i++;
                if (i > 4000) break;
            }
            File.WriteAllText(Path.Combine(Path.GetDirectoryName(Application.ExecutablePath), "ResSwitch-modes.txt"),
                sb.ToString(), Encoding.UTF8);
        }
    }
}
