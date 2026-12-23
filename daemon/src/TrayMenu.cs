using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace PowerGuard.Daemon
{
    /// <summary>
    /// Shared GDI+ brand icon helper matching ui/src/components/BrandLogo.tsx and assets/PowerGuard.ico
    /// so tray, menu header, taskbar, and app UI stay 100% visually consistent.
    /// </summary>
    public static class BrandIconRenderer
    {
        public static void DrawShieldLogo(Graphics g, float x, float y, float size)
        {
            g.SmoothingMode = SmoothingMode.HighQuality;
            float s = size / 36f;

            using (GraphicsPath shield = new GraphicsPath())
            {
                shield.AddLine(x + 18f * s, y + 2.5f * s, x + 31f * s, y + 8.6f * s);
                shield.AddLine(x + 31f * s, y + 8.6f * s, x + 31f * s, y + 18.8f * s);
                shield.AddBezier(
                    x + 31f * s, y + 18.8f * s,
                    x + 31f * s, y + 26.2f * s,
                    x + 25.4f * s, y + 31.4f * s,
                    x + 18f * s, y + 33.8f * s);
                shield.AddBezier(
                    x + 18f * s, y + 33.8f * s,
                    x + 10.6f * s, y + 31.4f * s,
                    x + 5f * s, y + 26.2f * s,
                    x + 5f * s, y + 18.8f * s);
                shield.AddLine(x + 5f * s, y + 18.8f * s, x + 5f * s, y + 8.6f * s);
                shield.CloseFigure();

                RectangleF rect = new RectangleF(x, y, Math.Max(1f, size), Math.Max(1f, size));
                using (LinearGradientBrush bg = new LinearGradientBrush(
                    rect,
                    Color.FromArgb(255, 34, 38, 48),
                    Color.FromArgb(255, 11, 13, 19),
                    LinearGradientMode.Vertical))
                {
                    g.FillPath(bg, shield);
                }

                using (LinearGradientBrush rimBrush = new LinearGradientBrush(
                    new PointF(x + 4f * s, y + 2f * s),
                    new PointF(x + 32f * s, y + 34f * s),
                    Color.FromArgb(255, 255, 255, 255),
                    Color.FromArgb(210, 200, 204, 214)))
                using (Pen rim = new Pen(rimBrush, Math.Max(1.35f, 1.75f * s)))
                {
                    rim.LineJoin = LineJoin.Round;
                    g.DrawPath(rim, shield);
                }
            }

            PointF[] bolt = new PointF[]
            {
                new PointF(x + 19.8f * s, y + 8.8f * s),
                new PointF(x + 12.2f * s, y + 19.0f * s),
                new PointF(x + 17.6f * s, y + 19.0f * s),
                new PointF(x + 16.2f * s, y + 27.2f * s),
                new PointF(x + 23.8f * s, y + 17.0f * s),
                new PointF(x + 18.4f * s, y + 17.0f * s)
            };
            using (LinearGradientBrush boltBrush = new LinearGradientBrush(
                new PointF(x + 14f * s, y + 8f * s),
                new PointF(x + 22f * s, y + 28f * s),
                Color.FromArgb(255, 255, 255, 255),
                Color.FromArgb(255, 212, 212, 216)))
            {
                g.FillPolygon(boltBrush, bolt);
            }
        }

        public static Icon CreateBrandTrayIcon()
        {
            int sz = Math.Max(16, SystemInformation.SmallIconSize.Width);
            using (Bitmap bmp = new Bitmap(sz, sz, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.HighQuality;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.Clear(Color.Transparent);
                DrawShieldLogo(g, 0f, 0f, sz);
                IntPtr hIco = bmp.GetHicon();
                try { return (Icon)Icon.FromHandle(hIco).Clone(); }
                finally { PowerEngine.DestroyIcon(hIco); }
            }
        }
    }

    /// <summary>
    /// Native Dark Liquid Glass Windows 11 ContextMenuStrip with symmetrical edge-to-edge layout,
    /// DWM rounded corners, live full-width status header card, rounded pill hover states, and crisp monochrome icons.
    /// Zero WebView2 overhead (~0 MB extra RAM, opens instantaneously).
    /// </summary>
    public sealed class GlassTrayMenu : ContextMenuStrip
    {
        private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
        private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
        private const int DWMWA_BORDER_COLOR = 34;

        [DllImport("dwmapi.dll", PreserveSig = true)]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        private readonly TrayStatusHeader _header;
        private readonly int _pad;
        private readonly int _menuWidth;

        public GlassTrayMenu()
        {
            _pad = ScalePx(8);
            _menuWidth = ScalePx(256);

            ShowImageMargin = false;
            ShowCheckMargin = false;
            DropShadowEnabled = true;
            AutoSize = false;
            LayoutStyle = ToolStripLayoutStyle.VerticalStackWithOverflow;
            BackColor = Color.FromArgb(14, 16, 22);
            ForeColor = Color.FromArgb(236, 236, 240);
            Padding = new Padding(0, 0, 0, _pad);
            Font = new Font("Segoe UI", 9.25f, FontStyle.Regular);
            Renderer = new GlassMenuRenderer(_pad, ScalePx(60));

            _header = new TrayStatusHeader(_menuWidth, _pad);
            Items.Add(_header);
            RecalculateMenuSize();
        }

        public void UpdateStatus(int batteryPct, string statusText, Color toneColor)
        {
            _header.UpdateState(batteryPct, statusText, toneColor);
            Invalidate();
        }

        public void AddGlassSeparator()
        {
            ToolStripSeparator sep = new ToolStripSeparator();
            sep.AutoSize = false;
            sep.Margin = Padding.Empty;
            sep.Size = new Size(_menuWidth, ScalePx(11));
            Items.Add(sep);
            RecalculateMenuSize();
        }

        public ToolStripMenuItem AddGlassItem(string text, string iconKind, EventHandler onClick, bool bold = false, bool danger = false)
        {
            ToolStripMenuItem item = new ToolStripMenuItem(text);
            item.Tag = new GlassItemMeta { IconKind = iconKind, IsDanger = danger, IsBold = bold };
            item.ForeColor = danger ? Color.FromArgb(244, 160, 174) : (bold ? Color.White : Color.FromArgb(228, 228, 234));
            if (bold) item.Font = new Font("Segoe UI Semibold", 9.25f, FontStyle.Bold);
            item.AutoSize = false;
            item.Margin = new Padding(0, 1, 0, 1);
            item.Padding = Padding.Empty;
            item.Size = new Size(_menuWidth, ScalePx(32));
            if (onClick != null) item.Click += onClick;
            Items.Add(item);
            RecalculateMenuSize();
            return item;
        }

        public ToolStripMenuItem AddGlassSubmenu(string text, string iconKind)
        {
            ToolStripMenuItem parent = AddGlassItem(text, iconKind, null, false, false);
            ToolStripDropDownMenu sub = parent.DropDown as ToolStripDropDownMenu;
            if (sub != null)
            {
                int subPad = ScalePx(7);
                int subWidth = ScalePx(168);
                sub.ShowImageMargin = false;
                sub.ShowCheckMargin = false;
                sub.AutoSize = false;
                sub.LayoutStyle = ToolStripLayoutStyle.VerticalStackWithOverflow;
                sub.BackColor = Color.FromArgb(14, 16, 22);
                sub.ForeColor = Color.FromArgb(236, 236, 240);
                sub.Padding = new Padding(0, subPad, 0, subPad);
                sub.Renderer = new GlassMenuRenderer(subPad, 0);
                sub.HandleCreated += delegate { ApplyWin11WindowChrome(sub.Handle); };
                sub.Opening += delegate
                {
                    int totalH = subPad * 2;
                    for (int i = 0; i < sub.Items.Count; i++)
                    {
                        ToolStripItem it = sub.Items[i];
                        if (it is ToolStripSeparator)
                        {
                            it.AutoSize = false;
                            it.Margin = Padding.Empty;
                            it.Size = new Size(subWidth, ScalePx(9));
                        }
                        else
                        {
                            it.AutoSize = false;
                            it.Margin = new Padding(0, 1, 0, 1);
                            it.Size = new Size(subWidth, ScalePx(30));
                        }
                        totalH += it.Height + it.Margin.Vertical;
                    }
                    sub.Size = new Size(subWidth, totalH);
                };
            }
            return parent;
        }

        public static ToolStripMenuItem CreateSubItem(string text, string iconKind, EventHandler onClick)
        {
            ToolStripMenuItem item = new ToolStripMenuItem(text);
            item.Tag = new GlassItemMeta { IconKind = iconKind, IsDanger = false, IsBold = false };
            item.ForeColor = Color.FromArgb(228, 228, 234);
            item.AutoSize = false;
            item.Margin = new Padding(0, 1, 0, 1);
            item.Padding = Padding.Empty;
            item.Size = new Size(ScalePx(168), ScalePx(30));
            if (onClick != null) item.Click += onClick;
            return item;
        }

        private void RecalculateMenuSize()
        {
            int totalH = _pad;
            for (int i = 0; i < Items.Count; i++)
            {
                ToolStripItem it = Items[i];
                if (it is ToolStripSeparator)
                {
                    it.AutoSize = false;
                    it.Margin = Padding.Empty;
                    it.Size = new Size(_menuWidth, ScalePx(11));
                }
                totalH += it.Height + it.Margin.Vertical;
            }
            Size = new Size(_menuWidth, totalH);
        }

        protected override void OnOpening(System.ComponentModel.CancelEventArgs e)
        {
            RecalculateMenuSize();
            base.OnOpening(e);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            ApplyWin11WindowChrome(Handle);
        }

        private static void ApplyWin11WindowChrome(IntPtr hwnd)
        {
            try
            {
                int dark = 1;
                DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref dark, sizeof(int));
                int round = 2; // DWMWCP_ROUND
                DwmSetWindowAttribute(hwnd, DWMWA_WINDOW_CORNER_PREFERENCE, ref round, sizeof(int));
                int border = 0x003C322E; // Subtle #2E323C specular border
                DwmSetWindowAttribute(hwnd, DWMWA_BORDER_COLOR, ref border, sizeof(int));
            }
            catch { }
        }

        internal static int ScalePx(int px)
        {
            using (Graphics g = Graphics.FromHwnd(IntPtr.Zero))
            {
                float scale = Math.Max(1.0f, g.DpiX / 96.0f);
                return (int)Math.Round(px * scale);
            }
        }
    }

    internal sealed class GlassItemMeta
    {
        public string IconKind { get; set; }
        public bool IsDanger { get; set; }
        public bool IsBold { get; set; }
    }

    /// <summary>
    /// Full-width live status header card rendered cleanly across the top of the tray menu.
    /// </summary>
    /// <summary>
    /// Full-bleed edge-to-edge elevated glass header band across the top of the tray menu (no double box border).
    /// </summary>
    internal sealed class TrayStatusHeader : ToolStripControlHost
    {
        private readonly HeaderPanel _panel;

        public TrayStatusHeader(int menuWidth, int pad) : base(new HeaderPanel(menuWidth, pad))
        {
            _panel = (HeaderPanel)Control;
            Margin = new Padding(0, 0, 0, GlassTrayMenu.ScalePx(6));
            Padding = Padding.Empty;
            AutoSize = false;
            Size = new Size(menuWidth, GlassTrayMenu.ScalePx(60));
        }

        public void UpdateState(int pct, string status, Color tone)
        {
            _panel.BatteryPct = pct;
            _panel.StatusText = status ?? "Monitoring";
            _panel.ToneColor = tone;
            _panel.Invalidate();
        }

        private sealed class HeaderPanel : Control
        {
            private readonly int _pad;
            public int BatteryPct = 100;
            public string StatusText = "Monitoring";
            public Color ToneColor = Color.FromArgb(52, 211, 153);

            public HeaderPanel(int width, int pad)
            {
                _pad = pad;
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
                BackColor = Color.FromArgb(20, 23, 31);
                Size = new Size(width, GlassTrayMenu.ScalePx(60));
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

                // Full-width edge-to-edge elevated glass surface
                Rectangle full = new Rectangle(0, 0, Width, Height);
                using (LinearGradientBrush fill = new LinearGradientBrush(
                    full,
                    Color.FromArgb(255, 27, 31, 42),
                    Color.FromArgb(255, 19, 22, 30),
                    LinearGradientMode.Vertical))
                {
                    g.FillRectangle(fill, full);
                }

                // Crisp full-width bottom hairline divider
                using (Pen div = new Pen(Color.FromArgb(28, 255, 255, 255), 1f))
                {
                    g.DrawLine(div, 0, Height - 1, Width, Height - 1);
                }

                // Crisp PowerGuard brand shield icon aligned cleanly above menu icons
                int logoSz = GlassTrayMenu.ScalePx(24);
                int lx = _pad + GlassTrayMenu.ScalePx(5);
                int ly = (Height - 1 - logoSz) / 2;
                BrandIconRenderer.DrawShieldLogo(g, lx, ly, logoSz);

                // Battery % pill aligned cleanly on right axis
                string pctStr = BatteryPct + "%";
                Rectangle pillRect;
                using (Font fPct = new Font("Segoe UI Semibold", 8.5f, FontStyle.Bold))
                {
                    SizeF sz = g.MeasureString(pctStr, fPct);
                    int pillW = (int)Math.Ceiling(sz.Width) + GlassTrayMenu.ScalePx(14);
                    int pillH = GlassTrayMenu.ScalePx(22);
                    pillRect = new Rectangle(Width - _pad - GlassTrayMenu.ScalePx(14) - pillW, (Height - 1 - pillH) / 2, pillW, pillH);

                    using (GraphicsPath pill = GlassMenuRenderer.RoundedRect(pillRect, pillH / 2))
                    using (SolidBrush pFill = new SolidBrush(Color.FromArgb(30, ToneColor)))
                    using (Pen pBorder = new Pen(Color.FromArgb(85, ToneColor), 1f))
                    using (SolidBrush pText = new SolidBrush(Color.FromArgb(244, 244, 248)))
                    using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                    {
                        g.FillPath(pFill, pill);
                        g.DrawPath(pBorder, pill);
                        g.DrawString(pctStr, fPct, pText, pillRect, sf);
                    }
                }

                // Title & live status
                int tx = lx + logoSz + GlassTrayMenu.ScalePx(10);
                int maxTextW = Math.Max(40, pillRect.Left - tx - GlassTrayMenu.ScalePx(8));
                using (Font fTitle = new Font("Segoe UI Semibold", 9.5f, FontStyle.Bold))
                using (Font fSub = new Font("Segoe UI", 8.0f, FontStyle.Regular))
                using (SolidBrush bWhite = new SolidBrush(Color.White))
                using (SolidBrush bMuted = new SolidBrush(Color.FromArgb(164, 168, 180)))
                {
                    g.DrawString("PowerGuard", fTitle, bWhite, tx, GlassTrayMenu.ScalePx(11));

                    int dotSz = GlassTrayMenu.ScalePx(6);
                    int dotY = GlassTrayMenu.ScalePx(35);
                    using (SolidBrush bTone = new SolidBrush(ToneColor))
                    {
                        g.FillEllipse(bTone, tx, dotY, dotSz, dotSz);
                    }
                    RectangleF subRect = new RectangleF(
                        tx + dotSz + GlassTrayMenu.ScalePx(6),
                        GlassTrayMenu.ScalePx(31),
                        Math.Max(20, maxTextW - dotSz - GlassTrayMenu.ScalePx(6)),
                        GlassTrayMenu.ScalePx(16));
                    using (StringFormat sf = new StringFormat { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap })
                    {
                        g.DrawString(StatusText, fSub, bMuted, subRect, sf);
                    }
                }
            }
        }
    }

    internal sealed class GlassMenuRenderer : ToolStripProfessionalRenderer
    {
        private readonly int _pad;
        private readonly int _headerHeight;

        public GlassMenuRenderer(int pad, int headerHeight) : base(new GlassColorTable())
        {
            _pad = pad;
            _headerHeight = headerHeight;
        }

        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
        {
            Graphics g = e.Graphics;
            using (SolidBrush bg = new SolidBrush(Color.FromArgb(14, 16, 22)))
            {
                g.FillRectangle(bg, e.AffectedBounds);
            }
            if (_headerHeight > 0)
            {
                Rectangle hdr = new Rectangle(0, 0, e.ToolStrip.Width, _headerHeight);
                using (LinearGradientBrush fill = new LinearGradientBrush(
                    hdr,
                    Color.FromArgb(255, 27, 31, 42),
                    Color.FromArgb(255, 19, 22, 30),
                    LinearGradientMode.Vertical))
                {
                    g.FillRectangle(fill, hdr);
                }
                using (Pen div = new Pen(Color.FromArgb(28, 255, 255, 255), 1f))
                {
                    g.DrawLine(div, 0, _headerHeight - 1, e.ToolStrip.Width, _headerHeight - 1);
                }
            }
        }

        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            // DWM draws the crisp rounded Windows 11 window border
        }

        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            int y = e.Item.Height / 2;
            using (Pen p = new Pen(Color.FromArgb(24, 255, 255, 255), 1f))
            {
                e.Graphics.DrawLine(p, _pad, y, e.Item.Width - _pad, y);
            }
        }

        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            if (!e.Item.Selected || !e.Item.Enabled) return;
            GlassItemMeta meta = e.Item.Tag as GlassItemMeta;
            bool danger = meta != null && meta.IsDanger;

            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Rectangle r = new Rectangle(_pad, 0, e.Item.Width - _pad * 2 - 1, e.Item.Height - 1);
            using (GraphicsPath pill = RoundedRect(r, GlassTrayMenu.ScalePx(7)))
            using (SolidBrush fill = new SolidBrush(danger ? Color.FromArgb(46, 244, 63, 94) : Color.FromArgb(24, 255, 255, 255)))
            using (Pen border = new Pen(danger ? Color.FromArgb(95, 244, 63, 94) : Color.FromArgb(34, 255, 255, 255), 1f))
            {
                g.FillPath(fill, pill);
                g.DrawPath(border, pill);
            }
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            GlassItemMeta meta = e.Item.Tag as GlassItemMeta;
            bool danger = meta != null && meta.IsDanger;
            string iconKind = meta != null ? meta.IconKind : null;
            ToolStripMenuItem mi = e.Item as ToolStripMenuItem;
            bool hasSub = mi != null && mi.HasDropDownItems;

            Color fg = !e.Item.Enabled
                ? Color.FromArgb(100, 100, 112)
                : (danger
                    ? (e.Item.Selected ? Color.FromArgb(255, 190, 200) : Color.FromArgb(244, 150, 165))
                    : (e.Item.Selected ? Color.White : e.Item.ForeColor));

            int iconX = _pad + GlassTrayMenu.ScalePx(11);
            int iconSz = GlassTrayMenu.ScalePx(13);
            int iconY = (e.Item.Height - iconSz) / 2;

            if (!string.IsNullOrEmpty(iconKind))
            {
                Color iconCol = e.Item.Selected ? fg : (danger ? fg : Color.FromArgb(164, 168, 180));
                DrawGlyph(g, iconKind, iconX, iconY, iconSz, iconCol);
            }

            int textX = string.IsNullOrEmpty(iconKind) ? (_pad + GlassTrayMenu.ScalePx(11)) : (iconX + iconSz + GlassTrayMenu.ScalePx(10));
            int rightReserve = _pad + (hasSub ? GlassTrayMenu.ScalePx(24) : GlassTrayMenu.ScalePx(10));
            Rectangle textRect = new Rectangle(textX, 0, Math.Max(40, e.Item.Width - textX - rightReserve), e.Item.Height);
            using (SolidBrush tb = new SolidBrush(fg))
            using (StringFormat sf = new StringFormat { LineAlignment = StringAlignment.Center, Alignment = StringAlignment.Near, FormatFlags = StringFormatFlags.NoWrap })
            {
                g.DrawString(e.Text, e.TextFont, tb, textRect, sf);
            }

            // Crisp right-aligned submenu chevron inside the symmetrical row
            if (hasSub)
            {
                int cx = e.Item.Width - _pad - GlassTrayMenu.ScalePx(13);
                int cy = e.Item.Height / 2;
                int d = GlassTrayMenu.ScalePx(3);
                using (Pen ap = new Pen(e.Item.Selected ? Color.White : Color.FromArgb(148, 152, 166), 1.5f))
                {
                    ap.StartCap = LineCap.Round;
                    ap.EndCap = LineCap.Round;
                    ap.LineJoin = LineJoin.Round;
                    g.DrawLines(ap, new Point[] { new Point(cx - d / 2, cy - d), new Point(cx + d, cy), new Point(cx - d / 2, cy + d) });
                }
            }
        }

        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
        {
            // Drawn cleanly inside OnRenderItemText so no asymmetric right gutter is needed
        }

        private static void DrawGlyph(Graphics g, string kind, int x, int y, int sz, Color col)
        {
            using (Pen p = new Pen(col, Math.Max(1.3f, sz / 9.5f)))
            {
                p.StartCap = LineCap.Round;
                p.EndCap = LineCap.Round;
                p.LineJoin = LineJoin.Round;

                if (kind == "open")
                {
                    using (GraphicsPath rr = RoundedRect(new Rectangle(x, y + 1, sz, sz - 2), Math.Max(2, sz / 5)))
                    {
                        g.DrawPath(p, rr);
                    }
                    g.DrawLine(p, x + 1, y + sz / 3 + 1, x + sz - 1, y + sz / 3 + 1);
                }
                else if (kind == "pause")
                {
                    g.DrawLine(p, x + sz * 0.32f, y + 2, x + sz * 0.32f, y + sz - 2);
                    g.DrawLine(p, x + sz * 0.68f, y + 2, x + sz * 0.68f, y + sz - 2);
                }
                else if (kind == "play")
                {
                    PointF[] tri = new PointF[]
                    {
                        new PointF(x + sz * 0.25f, y + 1.5f),
                        new PointF(x + sz * 0.85f, y + sz * 0.5f),
                        new PointF(x + sz * 0.25f, y + sz - 1.5f)
                    };
                    g.DrawPolygon(p, tri);
                }
                else if (kind == "clock")
                {
                    g.DrawEllipse(p, x + 1, y + 1, sz - 2, sz - 2);
                    g.DrawLine(p, x + sz * 0.5f, y + sz * 0.28f, x + sz * 0.5f, y + sz * 0.52f);
                    g.DrawLine(p, x + sz * 0.5f, y + sz * 0.52f, x + sz * 0.72f, y + sz * 0.64f);
                }
                else if (kind == "moon")
                {
                    g.DrawArc(p, x + 1, y + 1, sz - 2, sz - 2, 40, 235);
                    g.DrawArc(p, x + sz * 0.28f, y, sz * 0.7f, sz * 0.7f, 75, 145);
                }
                else if (kind == "screen")
                {
                    using (GraphicsPath rr = RoundedRect(new Rectangle(x, y + 1, sz, (int)(sz * 0.68f)), 2))
                    {
                        g.DrawPath(p, rr);
                    }
                    g.DrawLine(p, x + sz * 0.3f, y + sz - 1, x + sz * 0.7f, y + sz - 1);
                }
                else if (kind == "exit")
                {
                    g.DrawArc(p, x + 1.5f, y + 2f, sz - 3f, sz - 3f, -55, 290);
                    g.DrawLine(p, x + sz * 0.5f, y + 0.5f, x + sz * 0.5f, y + sz * 0.48f);
                }
            }
        }

        internal static GraphicsPath RoundedRect(Rectangle bounds, int radius)
        {
            int d = Math.Max(2, radius * 2);
            GraphicsPath path = new GraphicsPath();
            path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
            path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
            path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
            path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }

    internal sealed class GlassColorTable : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground { get { return Color.FromArgb(14, 16, 22); } }
        public override Color MenuBorder { get { return Color.FromArgb(46, 50, 60); } }
        public override Color MenuItemBorder { get { return Color.Transparent; } }
        public override Color MenuItemSelected { get { return Color.FromArgb(28, 32, 42); } }
        public override Color ImageMarginGradientBegin { get { return Color.FromArgb(14, 16, 22); } }
        public override Color ImageMarginGradientMiddle { get { return Color.FromArgb(14, 16, 22); } }
        public override Color ImageMarginGradientEnd { get { return Color.FromArgb(14, 16, 22); } }
    }
}
