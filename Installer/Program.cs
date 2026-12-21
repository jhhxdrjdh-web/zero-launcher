using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;

namespace AetherStrapSetup
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072 | SecurityProtocolType.Tls12;
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new SetupForm());
        }
    }

    internal static class DrawUtil
    {
        public static GraphicsPath RoundRect(RectangleF r, float radius)
        {
            GraphicsPath p = new GraphicsPath();
            float d = radius * 2f;
            if (d > r.Width) d = r.Width;
            if (d > r.Height) d = r.Height;
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }
    }

    internal sealed class RoundedCard : Panel
    {
        public int Radius = 16;
        public RoundedCard()
        {
            SetStyle(ControlStyles.SupportsTransparentBackColor | ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);
            DoubleBuffered = true;
            BackColor = Color.Transparent;
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            RectangleF r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using (GraphicsPath path = DrawUtil.RoundRect(r, Radius))
            {
                using (LinearGradientBrush bg = new LinearGradientBrush(r, Color.FromArgb(222, 255, 255, 255), Color.FromArgb(200, 250, 247, 255), 90f))
                    e.Graphics.FillPath(bg, path);
                using (Pen border = new Pen(Color.FromArgb(235, 255, 255, 255), 1f))
                    e.Graphics.DrawPath(border, path);
                using (Pen hi = new Pen(Color.FromArgb(40, 100, 116, 139), 1f))
                    e.Graphics.DrawPath(hi, path);
            }
        }
    }

    internal sealed class ToggleRow : Control
    {
        public bool Checked { get { return _checked; } set { _checked = value; Invalidate(); } }
        private bool _checked = true;
        private bool _hover;

        public ToggleRow(string text, bool initial)
        {
            SetStyle(ControlStyles.SupportsTransparentBackColor | ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);
            Text = text;
            _checked = initial;
            DoubleBuffered = true;
            Cursor = Cursors.Hand;
            Height = 32;
            Font = new Font("Segoe UI", 9.3f);
            ForeColor = Color.FromArgb(15, 23, 42);
            BackColor = Color.Transparent;
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); }
        protected override void OnClick(EventArgs e) { _checked = !_checked; Invalidate(); base.OnClick(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            e.Graphics.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            if (_hover)
            {
                using (GraphicsPath hp = DrawUtil.RoundRect(new RectangleF(0, 1, Width - 1, Height - 2), 9))
                using (SolidBrush hb = new SolidBrush(Color.FromArgb(18, 99, 102, 241)))
                    e.Graphics.FillPath(hb, hp);
            }

            RectangleF textR = new RectangleF(10, 0, Width - 60, Height);
            using (StringFormat sf = new StringFormat { LineAlignment = StringAlignment.Center })
            using (SolidBrush tb = new SolidBrush(ForeColor))
                e.Graphics.DrawString(Text, Font, tb, textR, sf);

            RectangleF sw = new RectangleF(Width - 46, (Height - 20) / 2f, 36, 20);
            using (GraphicsPath sp = DrawUtil.RoundRect(sw, 10))
            {
                using (SolidBrush sb = new SolidBrush(_checked ? Color.FromArgb(99, 102, 241) : Color.FromArgb(203, 213, 225)))
                    e.Graphics.FillPath(sb, sp);
                using (Pen pen = new Pen(_checked ? Color.FromArgb(79, 70, 229) : Color.FromArgb(148, 163, 184), 1f))
                    e.Graphics.DrawPath(pen, sp);
            }

            float kx = _checked ? sw.Right - 17 : sw.Left + 3;
            using (SolidBrush kb = new SolidBrush(Color.FromArgb(255, 255, 255)))
                e.Graphics.FillEllipse(kb, kx, sw.Top + 3, 14, 14);
        }
    }

    internal sealed class MonoButton : Control
    {
        private bool _hover;
        private bool _down;
        public MonoButton(string text)
        {
            SetStyle(ControlStyles.SupportsTransparentBackColor | ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);
            Text = text;
            DoubleBuffered = true;
            Cursor = Cursors.Hand;
            Font = new Font("Segoe UI", 10f, FontStyle.Bold);
            ForeColor = Color.White;
            BackColor = Color.Transparent;
        }
        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; _down = false; Invalidate(); }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { _down = true; Invalidate(); } }
        protected override void OnMouseUp(MouseEventArgs e) { _down = false; Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            e.Graphics.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            RectangleF r = new RectangleF(0.5f, _down ? 1.5f : 0.5f, Width - 1.5f, Height - 2f);
            using (GraphicsPath path = DrawUtil.RoundRect(r, 12))
            {
                Color c1 = !Enabled ? Color.FromArgb(203, 213, 225) : _hover ? Color.FromArgb(129, 140, 248) : Color.FromArgb(99, 102, 241);
                Color c2 = !Enabled ? Color.FromArgb(186, 198, 214) : _hover ? Color.FromArgb(244, 114, 182) : Color.FromArgb(236, 72, 153);
                using (LinearGradientBrush bg = new LinearGradientBrush(r, c1, c2, 0f))
                    e.Graphics.FillPath(bg, path);
            }
            using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            using (SolidBrush tb = new SolidBrush(Enabled ? Color.White : Color.FromArgb(148, 163, 184)))
                e.Graphics.DrawString(Text, Font, tb, r, sf);
        }
    }

    internal sealed class SmoothBar : Control
    {
        public int Value { get { return _val; } set { _val = Math.Max(0, Math.Min(100, value)); Invalidate(); } }
        private int _val;
        public SmoothBar()
        {
            SetStyle(ControlStyles.SupportsTransparentBackColor | ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);
            DoubleBuffered = true;
            BackColor = Color.Transparent;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            RectangleF r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using (GraphicsPath bgp = DrawUtil.RoundRect(r, r.Height / 2f))
            {
                using (SolidBrush bg = new SolidBrush(Color.FromArgb(226, 232, 240))) e.Graphics.FillPath(bg, bgp);
                using (Pen bd = new Pen(Color.FromArgb(203, 213, 225), 1f)) e.Graphics.DrawPath(bd, bgp);
            }
            if (_val > 0)
            {
                float fw = Math.Max(r.Height, r.Width * _val / 100f);
                RectangleF fr = new RectangleF(r.X, r.Y, Math.Min(r.Width, fw), r.Height);
                using (GraphicsPath fp = DrawUtil.RoundRect(fr, fr.Height / 2f))
                using (LinearGradientBrush fg = new LinearGradientBrush(r, Color.FromArgb(96, 165, 250), Color.FromArgb(244, 114, 182), 0f))
                    e.Graphics.FillPath(fg, fp);
            }
        }
    }

    internal sealed class SetupForm : Form
    {
        private const string DotNetUrl = "https://aka.ms/dotnet/9.0/windowsdesktop-runtime-win-x64.exe";
        private const string WebViewUrl = "https://go.microsoft.com/fwlink/p/?LinkId=2124703";

        private readonly string _installDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LumiLauncher", "App");

        private readonly Label _lblDotNet;
        private readonly Label _lblDotNetTag;
        private readonly Label _lblWebView;
        private readonly Label _lblWebViewTag;
        private readonly Label _lblStatus;
        private readonly Label _lblPct;
        private readonly SmoothBar _bar;
        private readonly ToggleRow _chkShortcut;
        private readonly ToggleRow _chkProtocol;
        private readonly ToggleRow _chkLaunch;
        private readonly MonoButton _btnInstall;
        private readonly Button _btnClose;
        private readonly Timer _fadeTimer;

        private bool _hasDotNet;
        private bool _hasWebView;
        private bool _busy;

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int val, int size);

        [DllImport("user32.dll")]
        private static extern bool ReleaseCapture();

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, int wParam, int lParam);

        public SetupForm()
        {
            Text = "Lumi Launcher Setup";
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(508, 434);
            BackColor = Color.FromArgb(238, 243, 255);
            ForeColor = Color.FromArgb(15, 23, 42);
            Font = new Font("Segoe UI", 9.5f);
            Opacity = 0;
            DoubleBuffered = true;

                try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            MouseDown += OnDrag;

            // Fade-in animation for lively startup feel
            _fadeTimer = new Timer { Interval = 16 };
            _fadeTimer.Tick += delegate
            {
                if (Opacity < 1) Opacity = Math.Min(1, Opacity + 0.14);
                else _fadeTimer.Stop();
            };
            Shown += delegate { _fadeTimer.Start(); };

            // Header
            PictureBox logo = new PictureBox { Location = new Point(22, 20), Size = new Size(48, 48), SizeMode = PictureBoxSizeMode.Zoom, BackColor = Color.Transparent };
            logo.MouseDown += OnDrag;
            try
            {
                using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("zero.png"))
                    if (s != null) logo.Image = Image.FromStream(s);
            }
            catch { }

            Label title = new Label { Text = "LUMI LAUNCHER", Location = new Point(80, 20), AutoSize = true, Font = new Font("Segoe UI", 14f, FontStyle.Bold), ForeColor = Color.FromArgb(15, 23, 42), BackColor = Color.Transparent };
            Label sub = new Label { Text = "Установщик v3.7  ·  Автонастройка окружения", Location = new Point(81, 46), AutoSize = true, Font = new Font("Segoe UI", 8.8f), ForeColor = Color.FromArgb(100, 116, 139), BackColor = Color.Transparent };
            title.MouseDown += OnDrag; sub.MouseDown += OnDrag;

            _btnClose = new Button
            {
                Text = "✕", Location = new Point(464, 20), Size = new Size(30, 30), FlatStyle = FlatStyle.Flat,
                ForeColor = Color.FromArgb(100, 116, 139), BackColor = Color.Transparent, Cursor = Cursors.Hand
            };
            _btnClose.FlatAppearance.BorderSize = 0;
            _btnClose.FlatAppearance.MouseOverBackColor = Color.FromArgb(220, 228, 244);
            _btnClose.Click += delegate { if (!_busy) Close(); };

            Controls.Add(logo); Controls.Add(title); Controls.Add(sub); Controls.Add(_btnClose);

            // System components card
            RoundedCard depCard = new RoundedCard { Location = new Point(20, 86), Size = new Size(468, 106) };
            Label depTitle = new Label { Text = "КОМПОНЕНТЫ СИСТЕМЫ", Location = new Point(16, 12), AutoSize = true, Font = new Font("Segoe UI", 7.8f, FontStyle.Bold), ForeColor = Color.FromArgb(100, 116, 139), BackColor = Color.Transparent };
            _lblDotNet = new Label { Text = ".NET 9 Desktop Runtime (x64)", Location = new Point(16, 39), Size = new Size(276, 22), Font = new Font("Segoe UI", 9.4f), ForeColor = Color.FromArgb(30, 41, 59), BackColor = Color.Transparent };
            _lblDotNetTag = new Label { Text = "...", Location = new Point(296, 39), Size = new Size(156, 22), TextAlign = ContentAlignment.MiddleRight, Font = new Font("Consolas", 8.8f, FontStyle.Bold), BackColor = Color.Transparent };
            _lblWebView = new Label { Text = "Microsoft Edge WebView2", Location = new Point(16, 67), Size = new Size(276, 22), Font = new Font("Segoe UI", 9.4f), ForeColor = Color.FromArgb(30, 41, 59), BackColor = Color.Transparent };
            _lblWebViewTag = new Label { Text = "...", Location = new Point(296, 67), Size = new Size(156, 22), TextAlign = ContentAlignment.MiddleRight, Font = new Font("Consolas", 8.8f, FontStyle.Bold), BackColor = Color.Transparent };
            depCard.Controls.Add(depTitle); depCard.Controls.Add(_lblDotNet); depCard.Controls.Add(_lblDotNetTag); depCard.Controls.Add(_lblWebView); depCard.Controls.Add(_lblWebViewTag);
            Controls.Add(depCard);

            // Options card
            RoundedCard optCard = new RoundedCard { Location = new Point(20, 204), Size = new Size(468, 118) };
            _chkShortcut = new ToggleRow("Создать ярлык на Рабочем столе и в меню Пуск", true) { Location = new Point(10, 10), Width = 448 };
            _chkProtocol = new ToggleRow("Перехватывать запуск игр с roblox.com (roblox-player:)", true) { Location = new Point(10, 43), Width = 448 };
            _chkLaunch = new ToggleRow("Запустить Lumi Launcher после установки", true) { Location = new Point(10, 76), Width = 448 };
            optCard.Controls.Add(_chkShortcut); optCard.Controls.Add(_chkProtocol); optCard.Controls.Add(_chkLaunch);
            Controls.Add(optCard);

            // Progress & CTA
            _lblStatus = new Label { Text = "Установка в " + _installDir, Location = new Point(22, 335), Size = new Size(404, 20), Font = new Font("Segoe UI", 8.7f), ForeColor = Color.FromArgb(100, 116, 139), BackColor = Color.Transparent };
            _lblPct = new Label { Text = "", Location = new Point(428, 335), Size = new Size(60, 20), TextAlign = ContentAlignment.MiddleRight, Font = new Font("Consolas", 9.5f, FontStyle.Bold), ForeColor = Color.FromArgb(15, 23, 42), BackColor = Color.Transparent };
            _bar = new SmoothBar { Location = new Point(20, 358), Size = new Size(468, 7) };

            _btnInstall = new MonoButton("Установить Lumi Launcher") { Location = new Point(20, 376), Size = new Size(468, 42) };
            _btnInstall.Click += async delegate { await RunInstallAsync(); };

            Controls.Add(_lblStatus); Controls.Add(_lblPct); Controls.Add(_bar); Controls.Add(_btnInstall);
            CheckDependencies();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            int dark = 0, round = 2, border = 0x00F5E9E4;
            try { DwmSetWindowAttribute(Handle, 20, ref dark, 4); } catch { }
            try { DwmSetWindowAttribute(Handle, 33, ref round, 4); } catch { }
            try { DwmSetWindowAttribute(Handle, 34, ref border, 4); } catch { }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (LinearGradientBrush bg = new LinearGradientBrush(ClientRectangle, Color.FromArgb(237, 246, 255), Color.FromArgb(253, 235, 245), 60f))
                e.Graphics.FillRectangle(bg, ClientRectangle);
            using (GraphicsPath gp = new GraphicsPath())
            {
                gp.AddEllipse(-60, -90, 420, 240);
                using (PathGradientBrush glow = new PathGradientBrush(gp))
                {
                    glow.CenterColor = Color.FromArgb(90, 125, 211, 252);
                    glow.SurroundColors = new Color[] { Color.FromArgb(0, 255, 255, 255) };
                    e.Graphics.FillPath(glow, gp);
                }
            }
            using (Pen p = new Pen(Color.FromArgb(203, 213, 225), 1))
                e.Graphics.DrawRectangle(p, 0, 0, ClientSize.Width - 1, ClientSize.Height - 1);
        }

        private void OnDrag(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left) { ReleaseCapture(); SendMessage(Handle, 0xA1, 0x2, 0); }
        }

        private void CheckDependencies()
        {
            string dnVer = DetectDotNet9Desktop();
            _hasDotNet = !string.IsNullOrEmpty(dnVer);
            _lblDotNetTag.Text = _hasDotNet ? "✓ " + dnVer : "↓ Докачка (~58 МБ)";
            _lblDotNetTag.ForeColor = _hasDotNet ? Color.FromArgb(5, 150, 105) : Color.FromArgb(100, 116, 139);

            string wvVer = DetectWebView2();
            _hasWebView = !string.IsNullOrEmpty(wvVer);
            _lblWebViewTag.Text = _hasWebView ? "✓ Готово" : "↓ Докачка (~2 МБ)";
            _lblWebViewTag.ForeColor = _hasWebView ? Color.FromArgb(5, 150, 105) : Color.FromArgb(100, 116, 139);

            if (File.Exists(Path.Combine(_installDir, "LumiLauncher.exe")) || File.Exists(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ZeroLauncher", "App", "ZeroLauncher.exe")))
                _btnInstall.Text = "Обновить Lumi Launcher";
        }

        private static string DetectDotNet9Desktop()
        {
            string[] roots = new string[]
            {
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                Environment.GetEnvironmentVariable("DOTNET_ROOT") ?? "",
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Microsoft")
            };
            foreach (string r in roots)
            {
                if (string.IsNullOrEmpty(r)) continue;
                try
                {
                    string dir = Path.Combine(r, @"dotnet\shared\Microsoft.WindowsDesktop.App");
                    if (!Directory.Exists(dir)) dir = Path.Combine(r, @"shared\Microsoft.WindowsDesktop.App");
                    if (Directory.Exists(dir))
                        foreach (string d in Directory.GetDirectories(dir, "9.*")) return Path.GetFileName(d);
                }
                catch { }
            }
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo("dotnet", "--list-runtimes")
                {
                    RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true
                };
                using (Process p = Process.Start(psi))
                {
                    if (p != null)
                    {
                        string outp = p.StandardOutput.ReadToEnd();
                        p.WaitForExit(3000);
                        foreach (string line in outp.Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
                        {
                            if (line.StartsWith("Microsoft.WindowsDesktop.App 9.", StringComparison.OrdinalIgnoreCase))
                            {
                                string[] parts = line.Split(' ');
                                if (parts.Length >= 2) return parts[1].Trim();
                            }
                        }
                    }
                }
            }
            catch { }
            return "";
        }

        private static string DetectWebView2()
        {
            string[] paths = new string[]
            {
                @"SOFTWARE\WOW6432Node\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}",
                @"SOFTWARE\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}"
            };
            foreach (string p in paths)
            {
                try
                {
                    using (RegistryKey k = Registry.LocalMachine.OpenSubKey(p))
                    {
                        string v = k != null ? k.GetValue("pv") as string : null;
                        if (!string.IsNullOrEmpty(v) && v != "0.0.0.0") return v;
                    }
                    using (RegistryKey k2 = Registry.CurrentUser.OpenSubKey(p))
                    {
                        string v2 = k2 != null ? k2.GetValue("pv") as string : null;
                        if (!string.IsNullOrEmpty(v2) && v2 != "0.0.0.0") return v2;
                    }
                }
                catch { }
            }
            string[] dirs = new string[]
            {
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), @"Microsoft\EdgeWebView\Application"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"Microsoft\EdgeWebView\Application"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Microsoft\EdgeWebView\Application")
            };
            foreach (string d in dirs)
            {
                try
                {
                    if (Directory.Exists(d))
                        foreach (string sub in Directory.GetDirectories(d))
                            if (File.Exists(Path.Combine(sub, "msedgewebview2.exe"))) return Path.GetFileName(sub);
                }
                catch { }
            }
            return "";
        }

        private void SetProgress(string text, int pct)
        {
            if (InvokeRequired) { BeginInvoke((Action)(() => SetProgress(text, pct))); return; }
            _lblStatus.Text = text;
            pct = Math.Max(0, Math.Min(100, pct));
            _lblPct.Text = pct + "%";
            _bar.Value = pct;
        }

        private async Task RunInstallAsync()
        {
            if (_busy) return;
            _busy = true;
            _btnInstall.Enabled = false;
            _btnClose.Enabled = false;

            string tempDir = Path.Combine(Path.GetTempPath(), "LumiLauncherSetup_" + Guid.NewGuid().ToString("N").Substring(0, 6));
            Directory.CreateDirectory(tempDir);

            try
            {
                SetProgress("Остановка запущенных копий...", 6);
                foreach (string pn in new string[] { "LumiLauncher", "ZeroLauncher", "AetherStrap" })
                    foreach (Process p in Process.GetProcessesByName(pn))
                    {
                        try { p.Kill(); p.WaitForExit(2000); } catch { }
                        finally { p.Dispose(); }
                    }

                if (!_hasDotNet)
                {
                    string dnExe = Path.Combine(tempDir, "dotnet9-desktop-x64.exe");
                    await DownloadWithProgressAsync(DotNetUrl, dnExe, "Скачивание .NET 9 Runtime (~58 МБ)", 10, 40);
                    int code = await RunInstallerWithTimerAsync(dnExe, "/install /quiet /norestart", true, "Установка .NET 9 Runtime (один раз)", 44);
                    if (code != 0 && code != 3010 && code != 1638)
                        throw new Exception("Установка .NET 9 завершилась с кодом " + code);
                    _hasDotNet = true;
                }

                if (!_hasWebView)
                {
                    string wvExe = Path.Combine(tempDir, "MicrosoftEdgeWebview2Setup.exe");
                    await DownloadWithProgressAsync(WebViewUrl, wvExe, "Скачивание загрузчика WebView2", 52, 58);
                    await RunInstallerWithTimerAsync(wvExe, "/silent /install", false, "Установка WebView2 Microsoft (~150 МБ, один раз)", 66);
                    _hasWebView = true;
                }

                SetProgress("Распаковка Lumi Launcher...", 76);
                Directory.CreateDirectory(_installDir);
                await Task.Run(delegate { ExtractEmbeddedPayload(_installDir); });

                string appExe = Path.Combine(_installDir, "LumiLauncher.exe");
                if (!File.Exists(appExe))
                    throw new Exception("LumiLauncher.exe не найден после распаковки");

                SetProgress("Создание ярлыков и регистрация...", 92);
                if (_chkShortcut.Checked)
                {
                    CreateShortcut(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Lumi Launcher.lnk"), appExe);
                    string startDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Lumi Launcher");
                    Directory.CreateDirectory(startDir);
                    CreateShortcut(Path.Combine(startDir, "Lumi Launcher.lnk"), appExe);
                    try { File.Delete(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Zero Launcher.lnk")); } catch { }
                    try { Directory.Delete(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Zero Launcher"), true); } catch { }
                }
                if (_chkProtocol.Checked) RegisterProtocol(appExe);
                RegisterUninstallEntry(appExe);

                SetProgress("Готово!", 100);
                CheckDependencies();
                await Task.Delay(320);

                if (_chkLaunch.Checked)
                {
                    Process.Start(new ProcessStartInfo(appExe) { WorkingDirectory = _installDir, UseShellExecute = true });
                    Close();
                    return;
                }

                _btnInstall.Text = "Запустить Lumi Launcher";
                _btnInstall.Enabled = true;
                _btnClose.Enabled = true;
                _btnInstall.Click += delegate
                {
                    Process.Start(new ProcessStartInfo(appExe) { WorkingDirectory = _installDir, UseShellExecute = true });
                    Close();
                };
            }
            catch (Exception ex)
            {
                MessageBox.Show("Ошибка установки:\n" + ex.Message, "Lumi Launcher Setup", MessageBoxButtons.OK, MessageBoxIcon.Error);
                SetProgress("Ошибка: " + ex.Message, 0);
                _btnInstall.Enabled = true;
                _btnClose.Enabled = true;
                _busy = false;
            }
            finally
            {
                try { if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true); } catch { }
            }
        }

        private async Task DownloadWithProgressAsync(string url, string dst, string label, int pctStart, int pctEnd)
        {
            using (WebClient wc = new WebClient())
            {
                wc.Headers.Add("User-Agent", "LumiLauncherSetup/3.7");
                wc.DownloadProgressChanged += delegate (object s, DownloadProgressChangedEventArgs e)
                {
                    int mapped = pctStart + (int)((pctEnd - pctStart) * (e.ProgressPercentage / 100.0));
                    double mbDone = e.BytesReceived / 1048576.0;
                    double mbTot = e.TotalBytesToReceive > 0 ? e.TotalBytesToReceive / 1048576.0 : 0;
                    string info = mbTot > 0 ? string.Format("{0} ({1:F1} / {2:F1} МБ)...", label, mbDone, mbTot) : label + "...";
                    SetProgress(info, mapped);
                };
                await wc.DownloadFileTaskAsync(new Uri(url), dst);
            }
        }

        private async Task<int> RunInstallerWithTimerAsync(string exe, string args, bool elevate, string label, int pct)
        {
            Stopwatch sw = Stopwatch.StartNew();
            Task<int> work = Task.Run(delegate
            {
                ProcessStartInfo psi = new ProcessStartInfo(exe, args) { UseShellExecute = true };
                if (elevate) psi.Verb = "runas";
                using (Process p = Process.Start(psi))
                {
                    if (p == null) return -1;
                    p.WaitForExit();
                    return p.ExitCode;
                }
            });
            while (!work.IsCompleted)
            {
                int sec = (int)sw.Elapsed.TotalSeconds;
                SetProgress(string.Format("{0} — {1}:{2:D2}...", label, sec / 60, sec % 60), pct);
                await Task.Delay(1000);
            }
            return await work;
        }

        private static void ExtractEmbeddedPayload(string destDir)
        {
            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("payload.zip"))
            {
                if (s == null) throw new Exception("Встроенный payload.zip отсутствует");
                using (ZipArchive zip = new ZipArchive(s, ZipArchiveMode.Read))
                {
                    foreach (ZipArchiveEntry entry in zip.Entries)
                    {
                        if (string.IsNullOrEmpty(entry.Name)) continue;
                        string rel = entry.FullName.Replace('/', '\\').TrimStart('\\');
                        string target = Path.Combine(destDir, rel);
                        string parent = Path.GetDirectoryName(target);
                        if (!string.IsNullOrEmpty(parent)) Directory.CreateDirectory(parent);
                        entry.ExtractToFile(target, true);
                    }
                }
            }
        }

        private static void CreateShortcut(string lnkPath, string exePath)
        {
            try
            {
                string ps = string.Format(
                    "$s=(New-Object -COM WScript.Shell).CreateShortcut('{0}');$s.TargetPath='{1}';$s.IconLocation='{1},0';$s.WorkingDirectory='{2}';$s.Description='Lumi Launcher — Roblox';$s.Save()",
                    lnkPath.Replace("'", "''"), exePath.Replace("'", "''"), Path.GetDirectoryName(exePath).Replace("'", "''"));
                using (Process p = Process.Start(new ProcessStartInfo("powershell", "-NoProfile -Command \"" + ps + "\"") { CreateNoWindow = true, UseShellExecute = false }))
                    if (p != null) p.WaitForExit(3000);
            }
            catch { }
        }

        private static void RegisterProtocol(string exePath)
        {
            foreach (string proto in new string[] { "roblox-player", "roblox" })
            {
                try
                {
                    using (RegistryKey root = Registry.CurrentUser.CreateSubKey(@"Software\Classes\" + proto))
                    {
                        root.SetValue("", "URL:Lumi Launcher Roblox Protocol");
                        root.SetValue("URL Protocol", "");
                        using (RegistryKey ic = root.CreateSubKey("DefaultIcon")) ic.SetValue("", "\"" + exePath + "\",0");
                        using (RegistryKey cmd = root.CreateSubKey(@"shell\open\command")) cmd.SetValue("", "\"" + exePath + "\" --protocol \"%1\"");
                    }
                }
                catch { }
            }
        }

        private void RegisterUninstallEntry(string exePath)
        {
            try
            {
                try { Registry.CurrentUser.DeleteSubKeyTree(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\ZeroLauncher", false); } catch { }
                using (RegistryKey k = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\LumiLauncher"))
                {
                    k.SetValue("DisplayName", "Lumi Launcher");
                    k.SetValue("DisplayVersion", "3.0");
                    k.SetValue("Publisher", "Lumi Launcher");
                    k.SetValue("DisplayIcon", exePath + ",0");
                    k.SetValue("InstallLocation", _installDir);
                    k.SetValue("UninstallString", "\"" + exePath + "\" --uninstall");
                    k.SetValue("NoModify", 1, RegistryValueKind.DWord);
                    k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                }
            }
            catch { }
        }
    }
}
