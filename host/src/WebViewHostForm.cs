using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using WebView2Control = Microsoft.Web.WebView2.WinForms.WebView2;

namespace PowerGuard.Host
{
    public sealed class WebViewHostForm : Form
    {
        private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
        private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
        private const int DWMWA_BORDER_COLOR = 34;
        private const int DWMWA_SYSTEMBACKDROP_TYPE = 38;
        private const int WM_NCLBUTTONDOWN = 0x00A1;
        private const int HTCAPTION = 2;

        [StructLayout(LayoutKind.Sequential)]
        private struct MARGINS { public int Left, Right, Top, Bottom; }

        [DllImport("dwmapi.dll", PreserveSig = true)]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        [DllImport("dwmapi.dll", PreserveSig = true)]
        private static extern int DwmExtendFrameIntoClientArea(IntPtr hwnd, ref MARGINS pMarInset);

        [DllImport("user32.dll")]
        private static extern bool ReleaseCapture();

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int Msg, int wParam, int lParam);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool DestroyIcon(IntPtr hIcon);

        private readonly string _daemonUrl;
        private readonly string _daemonToken;
        private readonly string _webDir;
        private string _backdropStyle;
        private WebView2Control _webView;

        public WebViewHostForm(string daemonUrl, string daemonToken, string webDir, string initialBackdrop)
        {
            _daemonUrl = daemonUrl;
            _daemonToken = daemonToken;
            _webDir = webDir;
            _backdropStyle = string.IsNullOrEmpty(initialBackdrop) ? "Acrylic" : initialBackdrop;

            Text = "PowerGuard";
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.None;
            float dpiScale = 1.0f;
            using (Graphics dg = Graphics.FromHwnd(IntPtr.Zero))
            {
                dpiScale = Math.Max(1.0f, dg.DpiX / 96.0f);
            }
            ClientSize = new Size((int)Math.Round(1020 * dpiScale), (int)Math.Round(660 * dpiScale));
            MinimumSize = new Size((int)Math.Round(940 * dpiScale), (int)Math.Round(600 * dpiScale));
            BackColor = Color.Black; // Required for DWM full-frame Acrylic/Mica glass
            DoubleBuffered = true;
            try
            {
                Icon embedded = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                Icon = embedded ?? CreateAppIcon();
            }
            catch { }

            _webView = new WebView2Control();
            _webView.Dock = DockStyle.Fill;
            _webView.DefaultBackgroundColor = Color.Transparent;
            _webView.Visible = false;
            Controls.Add(_webView);

            Load += WebViewHostForm_Load;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            ApplyBackdrop(_backdropStyle);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            // Paint pure black (alpha 0 under DwmExtendFrameIntoClientArea) so DWM Acrylic glass shines through
            e.Graphics.Clear(Color.Black);
        }

        private void ApplyBackdrop(string style)
        {
            _backdropStyle = style;
            try
            {
                int dark = 1;
                DwmSetWindowAttribute(Handle, DWMWA_USE_IMMERSIVE_DARK_MODE, ref dark, sizeof(int));

                int round = 2; // DWMWCP_ROUND
                DwmSetWindowAttribute(Handle, DWMWA_WINDOW_CORNER_PREFERENCE, ref round, sizeof(int));

                // Subtle hairline border #2E323C -> 0x003C322E
                int border = 0x003C322E;
                DwmSetWindowAttribute(Handle, DWMWA_BORDER_COLOR, ref border, sizeof(int));

                MARGINS m = new MARGINS { Left = -1, Right = -1, Top = -1, Bottom = -1 };
                DwmExtendFrameIntoClientArea(Handle, ref m);

                int backdrop = 3; // Acrylic
                if (style == "Mica") backdrop = 2;
                else if (style == "Solid") backdrop = 1;
                DwmSetWindowAttribute(Handle, DWMWA_SYSTEMBACKDROP_TYPE, ref backdrop, sizeof(int));
            }
            catch { }
        }

        private async void WebViewHostForm_Load(object sender, EventArgs e)
        {
            try
            {
                string userDataDir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "PowerGuard", "WebView2");
                Directory.CreateDirectory(userDataDir);

                CoreWebView2Environment env = await CoreWebView2Environment.CreateAsync(null, userDataDir);
                await _webView.EnsureCoreWebView2Async(env);

                _webView.DefaultBackgroundColor = Color.Transparent;
                _webView.CoreWebView2.Settings.IsStatusBarEnabled = false;
                _webView.CoreWebView2.Settings.AreDefaultContextMenusEnabled = false;
                _webView.CoreWebView2.Settings.IsZoomControlEnabled = false;
                _webView.CoreWebView2.Settings.AreBrowserAcceleratorKeysEnabled = false;

                // Map built Vite dist/ folder to clean HTTPS virtual host (zero CORS issues)
                _webView.CoreWebView2.SetVirtualHostNameToFolderMapping(
                    "powerguard.app",
                    _webDir,
                    CoreWebView2HostResourceAccessKind.Allow);

                // Inject daemon connection details before page JS loads
                string initScript = string.Format(
                    "window.__PG_BRIDGE__ = {{ url: '{0}', token: '{1}', backdrop: '{2}' }};",
                    EscapeJs(_daemonUrl), EscapeJs(_daemonToken), EscapeJs(_backdropStyle));
                await _webView.CoreWebView2.AddScriptToExecuteOnDocumentCreatedAsync(initScript);

                _webView.CoreWebView2.WebMessageReceived += CoreWebView2_WebMessageReceived;
                _webView.CoreWebView2.NavigationCompleted += delegate
                {
                    _webView.Visible = true;
                    _webView.Focus();
                };

                _webView.CoreWebView2.Navigate("https://powerguard.app/index.html");
            }
            catch (Exception ex)
            {
                MessageBox.Show("PowerGuard UI failed to initialize WebView2:\n" + ex.Message, "PowerGuard", MessageBoxButtons.OK, MessageBoxIcon.Error);
                Close();
            }
        }

        private void CoreWebView2_WebMessageReceived(object sender, CoreWebView2WebMessageReceivedEventArgs e)
        {
            try
            {
                string raw = e.WebMessageAsJson ?? string.Empty;
                string type = ExtractJsonString(raw, "type");
                if (type == "drag")
                {
                    ReleaseCapture();
                    SendMessage(Handle, WM_NCLBUTTONDOWN, HTCAPTION, 0);
                }
                else if (type == "minimize")
                {
                    WindowState = FormWindowState.Minimized;
                }
                else if (type == "close")
                {
                    // Exits UI process 100% (0 MB WebView2 RAM); Daemon stays running in system tray!
                    Close();
                }
                else if (type == "backdrop")
                {
                    string style = ExtractJsonString(raw, "style");
                    if (style == "Acrylic" || style == "Mica" || style == "Solid")
                    {
                        ApplyBackdrop(style);
                    }
                }
            }
            catch { }
        }

        private static string ExtractJsonString(string json, string key)
        {
            Match m = Regex.Match(json, "\"" + Regex.Escape(key) + "\"\\s*:\\s*\"([^\"]*)\"");
            return m.Success ? m.Groups[1].Value : string.Empty;
        }

        private static string EscapeJs(string s)
        {
            return (s ?? string.Empty).Replace("\\", "\\\\").Replace("'", "\\'");
        }

        private static Icon CreateAppIcon()
        {
            using (Bitmap bmp = new Bitmap(32, 32))
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);
                PointF[] hex = new PointF[]
                {
                    new PointF(16f, 2f), new PointF(28f, 8.5f), new PointF(28f, 19.5f),
                    new PointF(16f, 30f), new PointF(4f, 19.5f), new PointF(4f, 8.5f)
                };
                using (SolidBrush bg = new SolidBrush(Color.FromArgb(14, 15, 20)))
                using (Pen border = new Pen(Color.FromArgb(228, 228, 231), 2f))
                using (SolidBrush boltB = new SolidBrush(Color.FromArgb(250, 250, 250)))
                {
                    g.FillPolygon(bg, hex);
                    g.DrawPolygon(border, hex);
                    PointF[] bolt = new PointF[]
                    {
                        new PointF(18f, 7f), new PointF(10.5f, 17f), new PointF(15.8f, 17f),
                        new PointF(14f, 25f), new PointF(21.5f, 15f), new PointF(16.2f, 15f)
                    };
                    g.FillPolygon(boltB, bolt);
                }
                IntPtr hIco = bmp.GetHicon();
                try { return (Icon)Icon.FromHandle(hIco).Clone(); }
                finally { DestroyIcon(hIco); }
            }
        }
    }
}
