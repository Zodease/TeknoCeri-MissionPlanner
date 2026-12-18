// TeknoÇeri - Modern Canlı Kamera Paneli, CCIP Balistik Düşüş Nişangahı,
// Canlı Uçuş Öncesi Sağlık Rozetleri ve Telemetri Damgalı Fotoğraf Kaydı Eklentisi
// - Özel çizimli (GDI+ anti-aliased) bileşenler kullanır; ThemeManager yeşil boyamasından etkilenmez.
// - Orijinal Mission Planner uçuş, MAVLink, kalibrasyon ve harita kodlarına dokunmaz.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using GMap.NET;
using GMap.NET.WindowsForms;
using MissionPlanner;
using MissionPlanner.Plugin;

namespace TeknoCeriPlugin
{
    /// <summary>
    /// ThemeManager'dan etkilenmeyen, yuvarlatılmış köşeli modern buton.
    /// </summary>
    internal class ModernButton : Control
    {
        public Color FillColor { get; set; } = Color.FromArgb(220, 38, 38);
        public Color HoverColor { get; set; } = Color.FromArgb(239, 68, 68);
        public Color BorderColor { get; set; } = Color.Transparent;
        public int CornerRadius { get; set; } = 7;

        private bool _hover;
        private bool _pressed;

        public ModernButton()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint
                | ControlStyles.OptimizedDoubleBuffer
                | ControlStyles.ResizeRedraw
                | ControlStyles.UserPaint,
                true
            );
            Cursor = Cursors.Hand;
            ForeColor = Color.White;
            Font = new Font("Segoe UI", 8.3f, FontStyle.Bold);
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; _pressed = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { _pressed = true; Invalidate(); } base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { _pressed = false; Invalidate(); base.OnMouseUp(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent != null ? Parent.BackColor : Color.FromArgb(13, 18, 28));

            var rect = new Rectangle(0, 0, Width - 1, Height - 1);
            Color bg = _pressed
                ? ControlPaint.Dark(FillColor, 0.12f)
                : (_hover ? HoverColor : FillColor);

            using (var path = CreateRoundedRect(rect, CornerRadius))
            using (var brush = new SolidBrush(bg))
            {
                g.FillPath(brush, path);
                if (BorderColor != Color.Transparent)
                {
                    using (var pen = new Pen(BorderColor, 1f))
                        g.DrawPath(pen, path);
                }
            }

            TextRenderer.DrawText(
                g, Text, Font, rect, ForeColor,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis
            );
        }

        internal static GraphicsPath CreateRoundedRect(Rectangle r, int radius)
        {
            var path = new GraphicsPath();
            int d = Math.Max(2, radius * 2);
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }

    /// <summary>
    /// Canlı uçuş öncesi sağlık rozeti (GPS / BAT / EKF / LİNK / KAM).
    /// </summary>
    internal class HealthPill : Control
    {
        private Color _dotColor = Color.FromArgb(100, 116, 139);
        private string _label = "OK";

        public HealthPill(string label)
        {
            _label = label;
            SetStyle(
                ControlStyles.AllPaintingInWmPaint
                | ControlStyles.OptimizedDoubleBuffer
                | ControlStyles.ResizeRedraw
                | ControlStyles.UserPaint,
                true
            );
            Font = new Font("Segoe UI", 7.4f, FontStyle.Bold);
            Margin = new Padding(2, 0, 2, 0);
        }

        public void SetState(string text, Color dotColor)
        {
            if (_label == text && _dotColor == dotColor) return;
            _label = text;
            _dotColor = dotColor;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent != null ? Parent.BackColor : Color.FromArgb(13, 18, 28));

            var rect = new Rectangle(0, 1, Width - 1, Height - 3);
            using (var path = ModernButton.CreateRoundedRect(rect, 6))
            using (var bg = new SolidBrush(Color.FromArgb(22, 30, 46)))
            using (var border = new Pen(Color.FromArgb(42, 55, 78), 1f))
            {
                g.FillPath(bg, path);
                g.DrawPath(border, path);
            }

            // Durum noktası
            int dotSize = 7;
            int dotY = (Height - dotSize) / 2;
            using (var dotBrush = new SolidBrush(_dotColor))
                g.FillEllipse(dotBrush, 7, dotY, dotSize, dotSize);

            var textRect = new Rectangle(16, 0, Width - 18, Height);
            TextRenderer.DrawText(
                g, _label, Font, textRect, Color.FromArgb(226, 232, 240),
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis
            );
        }
    }

    /// <summary>
    /// En sağdaki ince dikey aç/kapa şeridi (ThemeManager'dan etkilenmez).
    /// </summary>
    internal class ModernToggleStrip : Control
    {
        public bool IsPanelOpen { get; set; } = true;
        private bool _hover;

        public ModernToggleStrip()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint
                | ControlStyles.OptimizedDoubleBuffer
                | ControlStyles.ResizeRedraw
                | ControlStyles.UserPaint,
                true
            );
            Cursor = Cursors.Hand;
            Width = 30;
            Font = new Font("Segoe UI", 8.2f, FontStyle.Bold);
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Color bg = _hover ? Color.FromArgb(30, 41, 59) : Color.FromArgb(19, 26, 39);
            g.Clear(bg);

            using (var accent = new SolidBrush(Color.FromArgb(220, 38, 38)))
                g.FillRectangle(accent, 0, 0, 3, Height);

            string arrow = IsPanelOpen ? "\u25b6" : "\u25c0";
            string label = arrow + "\n\nK\nA\nM\nE\nR\nA";
            TextRenderer.DrawText(
                g, label, Font, new Rectangle(3, 0, Width - 3, Height),
                Color.FromArgb(226, 232, 240),
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter
            );
        }
    }

    /// <summary>
    /// Haritada canlı CCIP balistik düşüş noktası nişangah işareti.
    /// </summary>
    internal class CcipCrosshairMarker : GMapMarker
    {
        public string Caption { get; set; } = "CCIP";

        public CcipCrosshairMarker(PointLatLng p) : base(p)
        {
            Size = new Size(34, 34);
            Offset = new Point(-17, -17);
        }

        public override void OnRender(IGraphics g)
        {
            if (Math.Abs(LocalPosition.X) > 100000 || Math.Abs(LocalPosition.Y) > 100000)
                return;

            int cx = LocalPosition.X + 17;
            int cy = LocalPosition.Y + 17;

            using (var penOuter = new Pen(Color.FromArgb(230, 239, 68, 68), 2.2f))
            using (var penInner = new Pen(Color.FromArgb(245, 250, 204, 21), 1.4f))
            {
                g.DrawEllipse(penOuter, cx - 12, cy - 12, 24, 24);
                g.DrawLine(penInner, cx - 16, cy, cx - 5, cy);
                g.DrawLine(penInner, cx + 5, cy, cx + 16, cy);
                g.DrawLine(penInner, cx, cy - 16, cx, cy - 5);
                g.DrawLine(penInner, cx, cy + 5, cx, cy + 16);
                using (var dot = new SolidBrush(Color.FromArgb(239, 68, 68)))
                    g.FillEllipse(dot, cx - 3, cy - 3, 6, 6);
            }

            if (!string.IsNullOrEmpty(Caption))
            {
                using (var f = new Font("Consolas", 8f, FontStyle.Bold))
                using (var bg = new SolidBrush(Color.FromArgb(195, 13, 18, 28)))
                using (var fg = new SolidBrush(Color.FromArgb(250, 204, 21)))
                {
                    var sz = g.MeasureString(Caption, f);
                    g.FillRectangle(bg, cx + 14, cy - 10, sz.Width + 6, sz.Height + 2);
                    g.DrawString(Caption, f, fg, cx + 17, cy - 9);
                }
            }
        }
    }

    public class TeknoCeriIHAPlugin : Plugin
    {
        private const int RedPayloadChannel = 9;    // Mavi hedef (4x4 m) -> Kırmızı yük
        private const int BluePayloadChannel = 10;  // Kırmızı hedef (2x2 m) -> Mavi yük
        private const int PwmLocked = 1100;
        private const int PwmRelease = 1900;
        private const double Gravity = 9.80665;
        private const double EarthRadiusM = 6378137.0;

        // TeknoÇeri Dark renk paleti
        private static readonly Color BgRoot = Color.FromArgb(13, 18, 28);
        private static readonly Color BgCard = Color.FromArgb(22, 30, 46);
        private static readonly Color BgInput = Color.FromArgb(15, 23, 36);
        private static readonly Color BorderSubtle = Color.FromArgb(42, 55, 78);
        private static readonly Color AccentRed = Color.FromArgb(220, 38, 38);
        private static readonly Color AccentRedHover = Color.FromArgb(239, 68, 68);
        private static readonly Color AccentBlue = Color.FromArgb(37, 99, 235);
        private static readonly Color AccentBlueHover = Color.FromArgb(59, 130, 246);
        private static readonly Color SlateBtn = Color.FromArgb(45, 58, 80);
        private static readonly Color SlateBtnHover = Color.FromArgb(62, 78, 106);
        private static readonly Color AccentGreen = Color.FromArgb(34, 197, 94);
        private static readonly Color AccentAmber = Color.FromArgb(245, 158, 11);
        private static readonly Color TextMain = Color.FromArgb(241, 245, 249);
        private static readonly Color TextMuted = Color.FromArgb(148, 163, 184);

        private string _videoUrl = "http://localhost:8080/video";
        private CancellationTokenSource _streamCts;
        private readonly object _frameLock = new object();
        private Bitmap _latestFrame;
        private bool _cameraLive;
        private bool _cameraConnecting;

        // CCIP Harita Katmanı
        private GMapOverlay _ccipOverlay;
        private bool _ccipEnabled = true;
        private double _lastCcipDistM;
        private double _lastDropTimeS;

        // Sağ açılıp kapanabilir panel bileşenleri
        private Panel _cameraPanel;
        private Splitter _splitter;
        private ModernToggleStrip _toggleStrip;
        private PictureBox _sideVideoBox;
        private Label _videoPlaceholder;
        private Label _sideStatusBadge;
        private Label _sideStatusDetail;
        private TextBox _sideUrlBox;
        private Label _kpiMode;
        private Label _kpiAltSpeed;
        private Label _kpiCcip;
        private Label _kpiAtt;
        private Label _lblRedState;
        private Label _lblBlueState;

        // Canlı Uçuş Öncesi Sağlık Rozetleri
        private HealthPill _pillGps;
        private HealthPill _pillBat;
        private HealthPill _pillEkf;
        private HealthPill _pillLink;
        private HealthPill _pillCam;

        // Ayrı (pop-out) pencere bileşenleri
        private Form _popoutForm;
        private PictureBox _popoutVideoBox;
        private Label _popoutTelemLabel;
        private Label _popoutStatusLabel;
        private TextBox _popoutUrlBox;

        public override string Name => "Tekno\u00c7eri Sabit Kanat \u0130HA & Canl\u0131 Kamera Paneli";
        public override string Version => "1.5.0";
        public override string Author => "Tekno\u00c7eri \u0130HA Tak\u0131m\u0131";

        public override bool Init()
        {
            loopratehz = 4.0f;
            return true;
        }

        public override bool Loaded()
        {
            var menuToggle = new ToolStripMenuItem("Tekno\u00c7eri: Kamera Panelini A\u00e7 / Kapat");
            menuToggle.Click += (s, e) => ToggleSidePanel();
            Host.FDMenuMap.Items.Add(menuToggle);

            var menuCcip = new ToolStripMenuItem("Tekno\u00c7eri: Haritada CCIP Balistik Ni\u015fangah\u0131 A\u00e7 / Kapat");
            menuCcip.Click += (s, e) =>
            {
                _ccipEnabled = !_ccipEnabled;
                if (!_ccipEnabled && _ccipOverlay != null)
                    _ccipOverlay.Clear();
            };
            Host.FDMenuMap.Items.Add(menuCcip);

            var menuPopout = new ToolStripMenuItem("Tekno\u00c7eri: Kamera (Ayr\u0131 Pencere)");
            menuPopout.Click += (s, e) => OpenPopoutWindow();
            Host.FDMenuMap.Items.Add(menuPopout);

            MainV2.instance.BeginInvoke((Action)(() =>
            {
                AttachSideCameraPanel();
                StyleFlightDataTabs();
                InitCcipOverlay();
            }));
            return true;
        }

        private void InitCcipOverlay()
        {
            try
            {
                var map = MissionPlanner.GCSViews.FlightData.mymap;
                if (map == null) return;
                _ccipOverlay = new GMapOverlay("TeknoCeriCCIP");
                map.Overlays.Add(_ccipOverlay);
            }
            catch { }
        }

        /// <summary>
        /// Sol alttaki eski beyaz WinForms sekme çubuğunu modern TeknoÇeri koyu sekme çubuğuna dönüştürür.
        /// </summary>
        private void StyleFlightDataTabs()
        {
            try
            {
                if (MainV2.instance == null || MainV2.instance.FlightData == null)
                    return;

                var foundTabs = MainV2.instance.FlightData.Controls.Find("tabControlactions", true);
                if (foundTabs.Length == 0 || !(foundTabs[0] is TabControl tc))
                    return;

                tc.DrawMode = TabDrawMode.OwnerDrawFixed;
                tc.Padding = new Point(10, 5);
                tc.ItemSize = new Size(0, 30);
                tc.Appearance = TabAppearance.Normal;
                tc.Font = new Font("Segoe UI", 8.6f, FontStyle.Regular);

                foreach (TabPage page in tc.TabPages)
                    page.BackColor = BgRoot;

                var foundQuickTable = MainV2.instance.FlightData.Controls.Find("tableLayoutPanelQuick", true);
                if (foundQuickTable.Length > 0)
                    foundQuickTable[0].BackColor = BgRoot;

                tc.DrawItem += (sender, e) =>
                {
                    if (e.Index < 0 || e.Index >= tc.TabPages.Count)
                        return;

                    var g = e.Graphics;
                    var tab = tc.TabPages[e.Index];
                    bool selected = (e.Index == tc.SelectedIndex);
                    Rectangle rect = e.Bounds;

                    Color fill = selected ? Color.FromArgb(26, 36, 56) : BgRoot;
                    using (var b = new SolidBrush(fill))
                        g.FillRectangle(b, rect);

                    using (var pen = new Pen(BorderSubtle, 1f))
                        g.DrawLine(pen, rect.Right - 1, rect.Top + 5, rect.Right - 1, rect.Bottom - 5);

                    if (selected)
                    {
                        using (var acc = new SolidBrush(AccentRed))
                            g.FillRectangle(acc, rect.Left + 2, rect.Bottom - 3, rect.Width - 4, 3);
                    }

                    using (var font = new Font("Segoe UI", 8.4f, selected ? FontStyle.Bold : FontStyle.Regular))
                    {
                        TextRenderer.DrawText(
                            g, tab.Text, font, rect,
                            selected ? TextMain : TextMuted,
                            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis
                        );
                    }
                };
                tc.Invalidate();
            }
            catch { }
        }

        private Panel CreateKpiCard(string title, out Label valueLabel, Color? valueColor = null)
        {
            var outer = new Panel
            {
                BackColor = BorderSubtle,
                Dock = DockStyle.Fill,
                Margin = new Padding(3),
                Padding = new Padding(1)
            };
            var card = new Panel
            {
                BackColor = BgCard,
                Dock = DockStyle.Fill,
                Padding = new Padding(9, 5, 8, 5)
            };
            var lblCaption = new Label
            {
                Text = title,
                Dock = DockStyle.Top,
                Height = 14,
                ForeColor = TextMuted,
                Font = new Font("Segoe UI", 7.1f, FontStyle.Bold)
            };
            valueLabel = new Label
            {
                Text = "---",
                Dock = DockStyle.Fill,
                ForeColor = valueColor ?? TextMain,
                Font = new Font("Consolas", 9.4f, FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleLeft
            };
            card.Controls.Add(valueLabel);
            card.Controls.Add(lblCaption);
            outer.Controls.Add(card);
            return outer;
        }

        private void AttachSideCameraPanel()
        {
            try
            {
                if (MainV2.instance == null || MainV2.instance.FlightData == null)
                    return;

                var foundMainH = MainV2.instance.FlightData.Controls.Find("MainH", true);
                if (foundMainH.Length == 0 || !(foundMainH[0] is SplitContainer mainH))
                    return;

                var mapHost = mainH.Panel2;
                Control existingMap = mapHost.Controls.Count > 0 ? mapHost.Controls[0] : null;

                // 1. En sağdaki dikey aç/kapa şeridi
                _toggleStrip = new ModernToggleStrip { Dock = DockStyle.Right, IsPanelOpen = true };
                _toggleStrip.Click += (s, e) => ToggleSidePanel();

                // 2. Modern TeknoÇeri Kamera & Görev 2 Paneli
                _cameraPanel = new Panel
                {
                    Dock = DockStyle.Right,
                    Width = 440,
                    MinimumSize = new Size(360, 280),
                    BackColor = BgRoot,
                    ForeColor = TextMain,
                    Padding = new Padding(10, 8, 10, 10)
                };

                var accentLine = new Panel { Dock = DockStyle.Top, Height = 3, BackColor = AccentRed };

                // Başlık çubuğu
                var headerBar = new Panel
                {
                    Dock = DockStyle.Top,
                    Height = 40,
                    BackColor = BgCard,
                    Padding = new Padding(10, 6, 6, 6)
                };

                var lblTitle = new Label
                {
                    Text = "TEKNO\u00c7ER\u0130 KAMERA",
                    Location = new Point(10, 11),
                    AutoSize = true,
                    ForeColor = TextMain,
                    Font = new Font("Segoe UI", 9.3f, FontStyle.Bold)
                };

                _sideStatusBadge = new Label
                {
                    Text = "\u25cf BEKLEMEDE",
                    Location = new Point(158, 12),
                    AutoSize = true,
                    ForeColor = TextMuted,
                    Font = new Font("Segoe UI", 7.6f, FontStyle.Bold)
                };

                var btnClose = new ModernButton
                {
                    Text = "\u2715",
                    Dock = DockStyle.Right,
                    Width = 28,
                    FillColor = Color.FromArgb(30, 41, 59),
                    HoverColor = AccentRed,
                    CornerRadius = 5
                };
                btnClose.Click += (s, e) => SetSidePanelVisible(false);

                var spacerHdr = new Panel { Dock = DockStyle.Right, Width = 5, BackColor = BgCard };

                var btnPopout = new ModernButton
                {
                    Text = "Ayr\u0131 Pencere",
                    Dock = DockStyle.Right,
                    Width = 86,
                    FillColor = SlateBtn,
                    HoverColor = AccentBlue,
                    CornerRadius = 5,
                    Font = new Font("Segoe UI", 7.6f, FontStyle.Bold)
                };
                btnPopout.Click += (s, e) => OpenPopoutWindow();

                headerBar.Controls.Add(lblTitle);
                headerBar.Controls.Add(_sideStatusBadge);
                headerBar.Controls.Add(btnPopout);
                headerBar.Controls.Add(spacerHdr);
                headerBar.Controls.Add(btnClose);

                // URL + Bağlan + Durdur + Fotoğraf çubuğu
                var urlTable = new TableLayoutPanel
                {
                    Dock = DockStyle.Top,
                    Height = 40,
                    ColumnCount = 4,
                    RowCount = 1,
                    BackColor = BgRoot,
                    Padding = new Padding(0, 6, 0, 6)
                };
                urlTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
                urlTable.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 68f));
                urlTable.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 60f));
                urlTable.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 74f));

                var urlWrap = new Panel
                {
                    Dock = DockStyle.Fill,
                    BackColor = BorderSubtle,
                    Padding = new Padding(1),
                    Margin = new Padding(0, 0, 5, 0)
                };
                _sideUrlBox = new TextBox
                {
                    Text = _videoUrl,
                    Dock = DockStyle.Fill,
                    BackColor = BgInput,
                    ForeColor = TextMain,
                    Font = new Font("Consolas", 8.8f),
                    BorderStyle = BorderStyle.None
                };
                var urlInner = new Panel { Dock = DockStyle.Fill, BackColor = BgInput, Padding = new Padding(5, 5, 5, 2) };
                urlInner.Controls.Add(_sideUrlBox);
                urlWrap.Controls.Add(urlInner);

                var btnConnect = new ModernButton
                {
                    Text = "Ba\u011flan",
                    Dock = DockStyle.Fill,
                    Margin = new Padding(0, 0, 5, 0),
                    FillColor = AccentRed,
                    HoverColor = AccentRedHover,
                    CornerRadius = 6
                };
                btnConnect.Click += (s, e) =>
                {
                    _videoUrl = _sideUrlBox.Text.Trim();
                    StartMjpegStream(_videoUrl);
                };

                var btnStop = new ModernButton
                {
                    Text = "Durdur",
                    Dock = DockStyle.Fill,
                    Margin = new Padding(0, 0, 5, 0),
                    FillColor = SlateBtn,
                    HoverColor = SlateBtnHover,
                    CornerRadius = 6
                };
                btnStop.Click += (s, e) => StopMjpegStream();

                var btnSnap = new ModernButton
                {
                    Text = "Foto\u011fraf",
                    Dock = DockStyle.Fill,
                    Margin = new Padding(0),
                    FillColor = Color.FromArgb(15, 118, 110),
                    HoverColor = Color.FromArgb(20, 184, 166),
                    CornerRadius = 6
                };
                btnSnap.Click += (s, e) => SaveTelemetrySnapshot();

                urlTable.Controls.Add(urlWrap, 0, 0);
                urlTable.Controls.Add(btnConnect, 1, 0);
                urlTable.Controls.Add(btnStop, 2, 0);
                urlTable.Controls.Add(btnSnap, 3, 0);

                // Canlı Uçuş Öncesi Sağlık Şeridi (5 rozet)
                var healthStrip = new TableLayoutPanel
                {
                    Dock = DockStyle.Top,
                    Height = 30,
                    ColumnCount = 5,
                    RowCount = 1,
                    BackColor = BgRoot,
                    Padding = new Padding(0, 0, 0, 5)
                };
                for (int i = 0; i < 5; i++)
                    healthStrip.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20f));

                _pillGps = new HealthPill("GPS 0") { Dock = DockStyle.Fill };
                _pillBat = new HealthPill("BAT --") { Dock = DockStyle.Fill };
                _pillEkf = new HealthPill("EKF --") { Dock = DockStyle.Fill };
                _pillLink = new HealthPill("L\u0130NK 0") { Dock = DockStyle.Fill };
                _pillCam = new HealthPill("KAM OFF") { Dock = DockStyle.Fill };

                healthStrip.Controls.Add(_pillGps, 0, 0);
                healthStrip.Controls.Add(_pillBat, 1, 0);
                healthStrip.Controls.Add(_pillEkf, 2, 0);
                healthStrip.Controls.Add(_pillLink, 3, 0);
                healthStrip.Controls.Add(_pillCam, 4, 0);

                // Alt Telemetri + CCIP + Görev 2 Yük Kontrol Kartı
                var bottomContainer = new Panel
                {
                    Dock = DockStyle.Bottom,
                    Height = 232,
                    BackColor = BgRoot,
                    Padding = new Padding(0, 8, 0, 0)
                };

                _sideStatusDetail = new Label
                {
                    Text = "Ak\u0131\u015f bekleniyor (Ba\u011flan butonuna bas\u0131n)",
                    Dock = DockStyle.Top,
                    Height = 18,
                    ForeColor = TextMuted,
                    Font = new Font("Segoe UI", 7.8f)
                };

                // 2x2 Telemetri + CCIP Kart Izgarası
                var kpiGrid = new TableLayoutPanel
                {
                    Dock = DockStyle.Top,
                    Height = 92,
                    ColumnCount = 2,
                    RowCount = 2,
                    BackColor = BgRoot,
                    Margin = new Padding(0, 2, 0, 4)
                };
                kpiGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
                kpiGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
                kpiGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 50f));
                kpiGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 50f));

                kpiGrid.Controls.Add(CreateKpiCard("U\u00c7U\u015e MODU", out _kpiMode), 0, 0);
                kpiGrid.Controls.Add(CreateKpiCard("\u0130RT\u0130FA / YER HIZI", out _kpiAltSpeed), 1, 0);
                kpiGrid.Controls.Add(CreateKpiCard("CCIP D\u00dc\u015e\u00dc\u015e (MESAFE | S\u00dcRE)", out _kpiCcip, Color.FromArgb(250, 204, 21)), 0, 1);
                kpiGrid.Controls.Add(CreateKpiCard("ROLL / PITCH", out _kpiAtt), 1, 1);

                // Görev 2 Yük Kontrol Kartı
                var payloadOuter = new Panel
                {
                    Dock = DockStyle.Fill,
                    BackColor = BorderSubtle,
                    Padding = new Padding(1),
                    Margin = new Padding(3, 4, 3, 0)
                };
                var payloadCard = new Panel
                {
                    Dock = DockStyle.Fill,
                    BackColor = BgCard,
                    Padding = new Padding(8, 6, 8, 8)
                };

                var payloadHeader = new Panel { Dock = DockStyle.Top, Height = 20, BackColor = BgCard };
                var lblPayloadHeader = new Label
                {
                    Text = "G\u00d6REV 2 - Y\u00dcK KONTROL\u00dc",
                    Dock = DockStyle.Left,
                    AutoSize = true,
                    ForeColor = TextMuted,
                    Font = new Font("Segoe UI", 7.5f, FontStyle.Bold)
                };
                _lblBlueState = new Label
                {
                    Text = "Y\u00fck 2: HAZIR",
                    Dock = DockStyle.Right,
                    AutoSize = true,
                    ForeColor = AccentGreen,
                    Font = new Font("Consolas", 7.8f, FontStyle.Bold)
                };
                var stateGap = new Panel { Dock = DockStyle.Right, Width = 10, BackColor = BgCard };
                _lblRedState = new Label
                {
                    Text = "Y\u00fck 1: HAZIR",
                    Dock = DockStyle.Right,
                    AutoSize = true,
                    ForeColor = AccentGreen,
                    Font = new Font("Consolas", 7.8f, FontStyle.Bold)
                };
                payloadHeader.Controls.Add(lblPayloadHeader);
                payloadHeader.Controls.Add(_lblRedState);
                payloadHeader.Controls.Add(stateGap);
                payloadHeader.Controls.Add(_lblBlueState);

                var btnGrid = new TableLayoutPanel
                {
                    Dock = DockStyle.Fill,
                    ColumnCount = 2,
                    RowCount = 2,
                    BackColor = BgCard,
                    Padding = new Padding(0, 4, 0, 0)
                };
                btnGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
                btnGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
                btnGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 54f));
                btnGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 46f));

                var btnRed = new ModernButton
                {
                    Text = "Y\u00fck 1 B\u0131rak (Ch 9)",
                    Dock = DockStyle.Fill,
                    Margin = new Padding(0, 0, 4, 5),
                    FillColor = AccentRed,
                    HoverColor = AccentRedHover,
                    CornerRadius = 6
                };
                btnRed.Click += (s, e) =>
                {
                    if (SendServo(RedPayloadChannel, PwmRelease))
                    {
                        _lblRedState.Text = "Y\u00fck 1: ATILDI";
                        _lblRedState.ForeColor = AccentAmber;
                    }
                };

                var btnBlue = new ModernButton
                {
                    Text = "Y\u00fck 2 B\u0131rak (Ch 10)",
                    Dock = DockStyle.Fill,
                    Margin = new Padding(4, 0, 0, 5),
                    FillColor = AccentBlue,
                    HoverColor = AccentBlueHover,
                    CornerRadius = 6
                };
                btnBlue.Click += (s, e) =>
                {
                    if (SendServo(BluePayloadChannel, PwmRelease))
                    {
                        _lblBlueState.Text = "Y\u00fck 2: ATILDI";
                        _lblBlueState.ForeColor = AccentAmber;
                    }
                };

                var btnLock = new ModernButton
                {
                    Text = "T\u00fcm Servolar\u0131 Kilitle (S\u0131f\u0131rla)",
                    Dock = DockStyle.Fill,
                    Margin = new Padding(0),
                    FillColor = SlateBtn,
                    HoverColor = SlateBtnHover,
                    BorderColor = BorderSubtle,
                    CornerRadius = 6
                };
                btnLock.Click += (s, e) =>
                {
                    SendServo(RedPayloadChannel, PwmLocked);
                    SendServo(BluePayloadChannel, PwmLocked);
                    _lblRedState.Text = "Y\u00fck 1: HAZIR";
                    _lblRedState.ForeColor = AccentGreen;
                    _lblBlueState.Text = "Y\u00fck 2: HAZIR";
                    _lblBlueState.ForeColor = AccentGreen;
                };

                btnGrid.Controls.Add(btnRed, 0, 0);
                btnGrid.Controls.Add(btnBlue, 1, 0);
                btnGrid.Controls.Add(btnLock, 0, 1);
                btnGrid.SetColumnSpan(btnLock, 2);

                payloadCard.Controls.Add(btnGrid);
                payloadCard.Controls.Add(payloadHeader);
                payloadOuter.Controls.Add(payloadCard);

                bottomContainer.Controls.Add(payloadOuter);
                bottomContainer.Controls.Add(kpiGrid);
                bottomContainer.Controls.Add(_sideStatusDetail);

                // Canlı video alanı
                var videoFrame = new Panel
                {
                    Dock = DockStyle.Fill,
                    BackColor = BorderSubtle,
                    Padding = new Padding(1)
                };
                _sideVideoBox = new PictureBox
                {
                    Dock = DockStyle.Fill,
                    BackColor = Color.FromArgb(9, 13, 20),
                    SizeMode = PictureBoxSizeMode.Zoom
                };
                _videoPlaceholder = new Label
                {
                    Text = "CANLI KAMERA BEKLEN\u0130YOR\n\nRaspberry Pi ak\u0131\u015f\u0131n\u0131 ba\u015flat\u0131p\nyukar\u0131dan 'Ba\u011flan' butonuna bas\u0131n",
                    Dock = DockStyle.Fill,
                    ForeColor = Color.FromArgb(100, 116, 139),
                    BackColor = Color.Transparent,
                    Font = new Font("Segoe UI", 9.0f),
                    TextAlign = ContentAlignment.MiddleCenter
                };
                _sideVideoBox.Controls.Add(_videoPlaceholder);
                videoFrame.Controls.Add(_sideVideoBox);

                // Z-order: Fill en önde, Top/Bottom kenarlarda (eklenme ters sırasıyla üstten alta)
                _cameraPanel.Controls.Add(videoFrame);
                _cameraPanel.Controls.Add(healthStrip);
                _cameraPanel.Controls.Add(urlTable);
                _cameraPanel.Controls.Add(headerBar);
                _cameraPanel.Controls.Add(accentLine);
                _cameraPanel.Controls.Add(bottomContainer);

                _splitter = new Splitter
                {
                    Dock = DockStyle.Right,
                    Width = 5,
                    BackColor = BorderSubtle
                };

                mapHost.SuspendLayout();
                mapHost.Controls.Add(_toggleStrip);
                mapHost.Controls.Add(_cameraPanel);
                mapHost.Controls.Add(_splitter);
                _toggleStrip.SendToBack();
                if (existingMap != null)
                {
                    existingMap.Dock = DockStyle.Fill;
                    existingMap.BringToFront();
                }
                mapHost.ResumeLayout(true);

                SetSidePanelVisible(true);
            }
            catch { }
        }

        private void ToggleSidePanel()
        {
            if (_cameraPanel == null || _cameraPanel.IsDisposed) return;
            SetSidePanelVisible(!_cameraPanel.Visible);
        }

        private void SetSidePanelVisible(bool visible)
        {
            if (_cameraPanel == null || _cameraPanel.IsDisposed) return;
            _cameraPanel.Visible = visible;
            if (_splitter != null && !_splitter.IsDisposed)
                _splitter.Visible = visible;
            if (_toggleStrip != null && !_toggleStrip.IsDisposed)
            {
                _toggleStrip.IsPanelOpen = visible;
                _toggleStrip.Invalidate();
            }
        }

        /// <summary>
        /// Verilen başlangıç GPS noktasından belirli yön (derece) ve mesafedeki (m) koordinatı hesaplar.
        /// </summary>
        private static PointLatLng ProjectPoint(double latDeg, double lonDeg, double bearingDeg, double distM)
        {
            double lat1 = latDeg * Math.PI / 180.0;
            double lon1 = lonDeg * Math.PI / 180.0;
            double brng = bearingDeg * Math.PI / 180.0;
            double dr = distM / EarthRadiusM;

            double lat2 = Math.Asin(Math.Sin(lat1) * Math.Cos(dr) + Math.Cos(lat1) * Math.Sin(dr) * Math.Cos(brng));
            double lon2 = lon1 + Math.Atan2(
                Math.Sin(brng) * Math.Sin(dr) * Math.Cos(lat1),
                Math.Cos(dr) - Math.Sin(lat1) * Math.Sin(lat2)
            );
            return new PointLatLng(lat2 * 180.0 / Math.PI, lon2 * 180.0 / Math.PI);
        }

        private void UpdateCcipOverlay(double lat, double lng, double altM, double gsMs, double bearingDeg)
        {
            if (_ccipOverlay == null) return;
            if (!_ccipEnabled || (Math.Abs(lat) < 0.0001 && Math.Abs(lng) < 0.0001))
            {
                if (_ccipOverlay.Markers.Count > 0 || _ccipOverlay.Routes.Count > 0 || _ccipOverlay.Polygons.Count > 0)
                    _ccipOverlay.Clear();
                return;
            }

            double h = Math.Max(altM, 0.0);
            double dropTime = Math.Sqrt((2.0 * h) / Gravity);
            double dropDist = Math.Max(gsMs, 0.0) * dropTime;
            _lastDropTimeS = dropTime;
            _lastCcipDistM = dropDist;

            var uavPos = new PointLatLng(lat, lng);
            var impactPos = ProjectPoint(lat, lng, bearingDeg, dropDist);

            // 10 metre TEKNOFEST puanlama yarıçap halkası
            var circlePts = new List<PointLatLng>();
            for (int deg = 0; deg < 360; deg += 15)
                circlePts.Add(ProjectPoint(impactPos.Lat, impactPos.Lng, deg, 10.0));

            var poly = new GMapPolygon(circlePts, "CCIP_10m")
            {
                Fill = new SolidBrush(Color.FromArgb(40, 239, 68, 68)),
                Stroke = new Pen(Color.FromArgb(200, 250, 204, 21), 1.6f)
            };

            var route = new GMapRoute(new List<PointLatLng> { uavPos, impactPos }, "CCIP_Track")
            {
                Stroke = new Pen(Color.FromArgb(210, 239, 68, 68), 2f) { DashStyle = DashStyle.Dash }
            };

            var inv = CultureInfo.InvariantCulture;
            var marker = new CcipCrosshairMarker(impactPos)
            {
                Caption = string.Format(inv, "CCIP {0:0.0}m", dropDist)
            };

            _ccipOverlay.Clear();
            _ccipOverlay.Polygons.Add(poly);
            _ccipOverlay.Routes.Add(route);
            _ccipOverlay.Markers.Add(marker);
        }

        private void SaveTelemetrySnapshot()
        {
            Bitmap snapCopy = null;
            lock (_frameLock)
            {
                if (_latestFrame != null)
                    snapCopy = new Bitmap(_latestFrame);
            }

            if (snapCopy == null)
            {
                SetCamStatus("\u25cf BEKLEMEDE", AccentAmber, "Foto\u011fraf i\u00e7in \u00f6nce kamera ak\u0131\u015f\u0131n\u0131 ba\u015flat\u0131n");
                return;
            }

            try
            {
                var inv = CultureInfo.InvariantCulture;
                string ts = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
                string modeStr = string.IsNullOrEmpty(Host.cs.mode) ? "N/A" : Host.cs.mode;
                string stamp = string.Format(
                    inv,
                    "Tekno\u00c7eri YK\u0130 | {0} | MOD:{1} | ALT:{2:0.1}m | GS:{3:0.1}m/s | CCIP:{4:0.1}m | GPS:{5:0.00000},{6:0.00000}",
                    ts, modeStr, Host.cs.alt, Host.cs.groundspeed, _lastCcipDistM, Host.cs.lat, Host.cs.lng
                );

                using (var g = Graphics.FromImage(snapCopy))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    int barH = Math.Max(26, snapCopy.Height / 16);
                    using (var bg = new SolidBrush(Color.FromArgb(200, 13, 18, 28)))
                        g.FillRectangle(bg, 0, snapCopy.Height - barH, snapCopy.Width, barH);
                    using (var acc = new SolidBrush(AccentRed))
                        g.FillRectangle(acc, 0, snapCopy.Height - barH, snapCopy.Width, 2);
                    using (var font = new Font("Consolas", Math.Max(8.5f, barH * 0.36f), FontStyle.Bold))
                    using (var fg = new SolidBrush(Color.White))
                        g.DrawString(stamp, font, fg, 8, snapCopy.Height - barH + 5);
                }

                string dir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "TeknoCeri_Snapshots");
                Directory.CreateDirectory(dir);
                string fileName = "tekno_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".png";
                string fullPath = Path.Combine(dir, fileName);
                snapCopy.Save(fullPath, ImageFormat.Png);

                SetCamStatus("\u25cf CANLI", AccentGreen, "Foto\u011fraf kaydedildi: TeknoCeri_Snapshots\\" + fileName);
            }
            catch (Exception ex)
            {
                SetCamStatus("\u25cf HATA", AccentRed, "Foto\u011fraf kaydedilemedi: " + ex.Message);
            }
            finally
            {
                snapCopy.Dispose();
            }
        }

        public override bool Loop()
        {
            var inv = CultureInfo.InvariantCulture;
            string modeStr = string.IsNullOrEmpty(Host.cs.mode) ? "Bilinmiyor" : Host.cs.mode;
            double alt = Math.Max(Host.cs.alt, 0.0);
            double gs = Math.Max(Host.cs.groundspeed, 0.0);
            double dropTime = Math.Sqrt((2.0 * alt) / Gravity);
            double dropDist = gs * dropTime;
            _lastDropTimeS = dropTime;
            _lastCcipDistM = dropDist;

            double bearing = gs > 1.5 ? Host.cs.groundcourse : Host.cs.yaw;

            string altSpeedStr = string.Format(inv, "{0:0.1} m  |  {1:0.1} m/s", alt, gs);
            string ccipStr = string.Format(inv, "{0:0.1} m  |  {1:0.2} sn", dropDist, dropTime);
            string attStr = string.Format(inv, "R:{0:+0;-0;0}\u00b0  P:{1:+0;-0;0}\u00b0", Host.cs.roll, Host.cs.pitch);
            string summary = string.Format(
                "MOD: {0} | \u0130RT\u0130FA/HIZ: {1} | CCIP: {2} | {3}",
                modeStr, altSpeedStr, ccipStr, attStr
            );

            // Sağlık rozet durumları
            int sats = (int)Host.cs.satcount;
            float hdop = Host.cs.gpshdop;
            Color gpsCol = (sats >= 8 && hdop > 0 && hdop < 2.0f) ? AccentGreen : (sats >= 4 ? AccentAmber : AccentRed);

            double batV = Host.cs.battery_voltage;
            int batPct = Host.cs.battery_remaining;
            string batTxt = batV > 1.0 ? string.Format(inv, "{0:0.1}V", batV) : "BAT --";
            Color batCol = (batPct >= 35 || batV >= 14.4) ? AccentGreen : ((batPct >= 20 || batV >= 13.8) ? AccentAmber : (batV > 1.0 ? AccentRed : TextMuted));

            float ekf = Host.cs.ekfstatus;
            Color ekfCol = Host.cs.linkqualitygcs == 0 ? TextMuted : (ekf < 0.5f ? AccentGreen : (ekf < 0.8f ? AccentAmber : AccentRed));
            string ekfTxt = Host.cs.linkqualitygcs == 0 ? "EKF --" : (ekf < 0.8f ? "EKF OK" : "EKF !");

            ushort link = Host.cs.linkqualitygcs;
            Color linkCol = link >= 70 ? AccentGreen : (link > 0 ? AccentAmber : AccentRed);
            string linkTxt = string.Format("L\u0130NK {0}%", link);

            Color camCol = _cameraLive ? AccentGreen : (_cameraConnecting ? AccentAmber : TextMuted);
            string camTxt = _cameraLive ? "KAM ON" : (_cameraConnecting ? "KAM ..." : "KAM OFF");

            if (_cameraPanel != null && !_cameraPanel.IsDisposed)
            {
                try
                {
                    _cameraPanel.BeginInvoke((Action)(() =>
                    {
                        if (_kpiMode != null) _kpiMode.Text = modeStr;
                        if (_kpiAltSpeed != null) _kpiAltSpeed.Text = altSpeedStr;
                        if (_kpiCcip != null) _kpiCcip.Text = ccipStr;
                        if (_kpiAtt != null) _kpiAtt.Text = attStr;

                        if (_pillGps != null) _pillGps.SetState("GPS " + sats, gpsCol);
                        if (_pillBat != null) _pillBat.SetState(batTxt, batCol);
                        if (_pillEkf != null) _pillEkf.SetState(ekfTxt, ekfCol);
                        if (_pillLink != null) _pillLink.SetState(linkTxt, linkCol);
                        if (_pillCam != null) _pillCam.SetState(camTxt, camCol);

                        UpdateCcipOverlay(Host.cs.lat, Host.cs.lng, alt, gs, bearing);
                    }));
                }
                catch { }
            }
            if (_popoutForm != null && !_popoutForm.IsDisposed && _popoutTelemLabel != null)
            {
                try { _popoutForm.BeginInvoke((Action)(() => _popoutTelemLabel.Text = summary)); } catch { }
            }
            return true;
        }

        public override bool Exit()
        {
            StopMjpegStream();
            lock (_frameLock)
            {
                if (_latestFrame != null) { _latestFrame.Dispose(); _latestFrame = null; }
            }
            if (_popoutForm != null && !_popoutForm.IsDisposed)
                _popoutForm.Close();
            return true;
        }

        private void OpenPopoutWindow()
        {
            if (_popoutForm != null && !_popoutForm.IsDisposed)
            {
                _popoutForm.BringToFront();
                return;
            }

            _popoutForm = new Form
            {
                Text = "Tekno\u00c7eri YK\u0130 - Canl\u0131 Kamera & G\u00f6rev 2 Kontrol",
                Size = new Size(880, 640),
                MinimumSize = new Size(720, 540),
                BackColor = BgRoot,
                ForeColor = TextMain,
                StartPosition = FormStartPosition.CenterScreen
            };

            var topBar = new Panel
            {
                Dock = DockStyle.Top,
                Height = 48,
                BackColor = BgCard,
                Padding = new Padding(10)
            };

            var lblUrl = new Label
            {
                Text = "Kamera MJPEG URL:",
                AutoSize = true,
                Location = new Point(12, 16),
                ForeColor = TextMuted
            };

            _popoutUrlBox = new TextBox
            {
                Text = _videoUrl,
                Location = new Point(142, 12),
                Width = 340,
                BackColor = BgInput,
                ForeColor = TextMain,
                Font = new Font("Consolas", 9.5f),
                BorderStyle = BorderStyle.FixedSingle
            };

            var btnConnect = new ModernButton
            {
                Text = "Ba\u011flan",
                Location = new Point(492, 10),
                Size = new Size(84, 28),
                FillColor = AccentRed,
                HoverColor = AccentRedHover
            };
            btnConnect.Click += (s, e) =>
            {
                _videoUrl = _popoutUrlBox.Text.Trim();
                if (_sideUrlBox != null && !_sideUrlBox.IsDisposed)
                    _sideUrlBox.Text = _videoUrl;
                StartMjpegStream(_videoUrl);
            };

            var btnStop = new ModernButton
            {
                Text = "Durdur",
                Location = new Point(584, 10),
                Size = new Size(76, 28),
                FillColor = SlateBtn,
                HoverColor = SlateBtnHover
            };
            btnStop.Click += (s, e) => StopMjpegStream();

            var btnSnap = new ModernButton
            {
                Text = "Foto\u011fraf Kaydet",
                Location = new Point(668, 10),
                Size = new Size(116, 28),
                FillColor = Color.FromArgb(15, 118, 110),
                HoverColor = Color.FromArgb(20, 184, 166)
            };
            btnSnap.Click += (s, e) => SaveTelemetrySnapshot();

            topBar.Controls.AddRange(new Control[] { lblUrl, _popoutUrlBox, btnConnect, btnStop, btnSnap });

            var bottomPanel = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 108,
                BackColor = BgCard,
                Padding = new Padding(12)
            };

            _popoutTelemLabel = new Label
            {
                Text = "Telemetri bekleniyor...",
                Location = new Point(12, 8),
                Size = new Size(820, 20),
                ForeColor = AccentGreen,
                Font = new Font("Consolas", 9.5f, FontStyle.Bold)
            };

            _popoutStatusLabel = new Label
            {
                Text = "Kamera durumu: Beklemede",
                Location = new Point(12, 30),
                Size = new Size(820, 18),
                ForeColor = TextMuted,
                Font = new Font("Segoe UI", 8.5f)
            };

            var btnDropRed = new ModernButton
            {
                Text = "Y\u00fck 1 B\u0131rak (K\u0131rm\u0131z\u0131 \u2192 Mavi 4\u00d74 | Ch 9)",
                Location = new Point(12, 56),
                Size = new Size(280, 36),
                FillColor = AccentRed,
                HoverColor = AccentRedHover
            };
            btnDropRed.Click += (s, e) => SendServo(RedPayloadChannel, PwmRelease);

            var btnDropBlue = new ModernButton
            {
                Text = "Y\u00fck 2 B\u0131rak (Mavi \u2192 K\u0131rm\u0131z\u0131 2\u00d72 | Ch 10)",
                Location = new Point(302, 56),
                Size = new Size(280, 36),
                FillColor = AccentBlue,
                HoverColor = AccentBlueHover
            };
            btnDropBlue.Click += (s, e) => SendServo(BluePayloadChannel, PwmRelease);

            var btnLock = new ModernButton
            {
                Text = "Servolar\u0131 Kilitle (S\u0131f\u0131rla)",
                Location = new Point(592, 56),
                Size = new Size(200, 36),
                FillColor = SlateBtn,
                HoverColor = SlateBtnHover
            };
            btnLock.Click += (s, e) =>
            {
                SendServo(RedPayloadChannel, PwmLocked);
                SendServo(BluePayloadChannel, PwmLocked);
            };

            bottomPanel.Controls.AddRange(new Control[]
            {
                _popoutTelemLabel, _popoutStatusLabel, btnDropRed, btnDropBlue, btnLock
            });

            _popoutVideoBox = new PictureBox
            {
                Dock = DockStyle.Fill,
                BackColor = Color.FromArgb(9, 13, 20),
                SizeMode = PictureBoxSizeMode.Zoom
            };

            _popoutForm.Controls.Add(_popoutVideoBox);
            _popoutForm.Controls.Add(topBar);
            _popoutForm.Controls.Add(bottomPanel);
            _popoutForm.Show();

            if (_streamCts == null)
                StartMjpegStream(_videoUrl);
        }

        private void StartMjpegStream(string url)
        {
            StopMjpegStream();
            _streamCts = new CancellationTokenSource();
            var token = _streamCts.Token;
            _cameraConnecting = true;
            _cameraLive = false;

            SetCamStatus("\u25cf BA\u011eLANIYOR", AccentAmber, "Ba\u011flan\u0131l\u0131yor: " + url);
            Task.Run(() => MjpegLoop(url, token), token);
        }

        private void StopMjpegStream()
        {
            if (_streamCts != null)
            {
                try { _streamCts.Cancel(); } catch { }
                _streamCts.Dispose();
                _streamCts = null;
            }
            _cameraLive = false;
            _cameraConnecting = false;
            SetCamStatus("\u25cf DURDURULDU", TextMuted, "Ak\u0131\u015f durduruldu");
        }

        private void MjpegLoop(string url, CancellationToken token)
        {
            byte[] readBuf = new byte[8192];
            while (!token.IsCancellationRequested)
            {
                try
                {
                    var req = (HttpWebRequest)WebRequest.Create(url);
                    req.Timeout = 5000;
                    req.ReadWriteTimeout = 5000;

                    using (var resp = req.GetResponse())
                    using (var stream = resp.GetResponseStream())
                    using (var mem = new MemoryStream())
                    {
                        _cameraLive = true;
                        _cameraConnecting = false;
                        SetCamStatus("\u25cf CANLI", AccentGreen, "Canl\u0131 ak\u0131\u015f aktif: " + url);
                        while (!token.IsCancellationRequested)
                        {
                            int n = stream.Read(readBuf, 0, readBuf.Length);
                            if (n <= 0) break;
                            mem.Write(readBuf, 0, n);

                            byte[] data = mem.ToArray();
                            int soi = FindMarker(data, 0xFF, 0xD8, 0);
                            if (soi < 0)
                            {
                                if (data.Length > 262144) mem.SetLength(0);
                                continue;
                            }
                            int eoi = FindMarker(data, 0xFF, 0xD9, soi + 2);
                            if (eoi < 0) continue;

                            int jpgLen = (eoi + 2) - soi;
                            byte[] jpg = new byte[jpgLen];
                            Buffer.BlockCopy(data, soi, jpg, 0, jpgLen);

                            int remaining = data.Length - (eoi + 2);
                            mem.SetLength(0);
                            if (remaining > 0)
                                mem.Write(data, eoi + 2, remaining);

                            try
                            {
                                using (var imgMs = new MemoryStream(jpg))
                                {
                                    var bmp = new Bitmap(imgMs);
                                    UpdateVideoBoxes(bmp);
                                }
                            }
                            catch { }
                        }
                    }
                }
                catch (Exception ex)
                {
                    _cameraLive = false;
                    if (!token.IsCancellationRequested)
                    {
                        _cameraConnecting = true;
                        SetCamStatus("\u25cf YEN\u0130DEN BA\u011eLANIYOR", AccentAmber, "Hata: " + ex.Message);
                        Thread.Sleep(1500);
                    }
                }
            }
        }

        private static int FindMarker(byte[] buf, byte b0, byte b1, int start)
        {
            for (int i = start; i < buf.Length - 1; i++)
            {
                if (buf[i] == b0 && buf[i + 1] == b1) return i;
            }
            return -1;
        }

        private void UpdateVideoBoxes(Bitmap bmp)
        {
            // Snapshot için en son kareyi sakla
            lock (_frameLock)
            {
                if (_latestFrame != null) _latestFrame.Dispose();
                _latestFrame = new Bitmap(bmp);
            }

            bool usedSide = false;
            if (_cameraPanel != null && !_cameraPanel.IsDisposed && _cameraPanel.Visible && _sideVideoBox != null)
            {
                var copyForSide = new Bitmap(bmp);
                usedSide = true;
                try
                {
                    _cameraPanel.BeginInvoke((Action)(() =>
                    {
                        if (_videoPlaceholder != null && _videoPlaceholder.Visible)
                            _videoPlaceholder.Visible = false;
                        var old = _sideVideoBox.Image;
                        _sideVideoBox.Image = copyForSide;
                        if (old != null) old.Dispose();
                    }));
                }
                catch
                {
                    copyForSide.Dispose();
                }
            }

            if (_popoutForm != null && !_popoutForm.IsDisposed && _popoutVideoBox != null)
            {
                try
                {
                    _popoutForm.BeginInvoke((Action)(() =>
                    {
                        var old = _popoutVideoBox.Image;
                        _popoutVideoBox.Image = bmp;
                        if (old != null) old.Dispose();
                    }));
                    return;
                }
                catch { }
            }

            if (usedSide || bmp != null)
                bmp.Dispose();
        }

        private void SetCamStatus(string badgeText, Color badgeColor, string detail)
        {
            if (_cameraPanel != null && !_cameraPanel.IsDisposed)
            {
                try
                {
                    _cameraPanel.BeginInvoke((Action)(() =>
                    {
                        if (_sideStatusBadge != null)
                        {
                            _sideStatusBadge.Text = badgeText;
                            _sideStatusBadge.ForeColor = badgeColor;
                        }
                        if (_sideStatusDetail != null)
                            _sideStatusDetail.Text = detail;
                    }));
                }
                catch { }
            }
            if (_popoutForm != null && !_popoutForm.IsDisposed && _popoutStatusLabel != null)
            {
                try { _popoutForm.BeginInvoke((Action)(() => _popoutStatusLabel.Text = detail)); } catch { }
            }
        }

        private bool SendServo(int channel, int pwm)
        {
            try
            {
                MainV2.comPort.doCommand(
                    (byte)MainV2.comPort.sysidcurrent,
                    (byte)MainV2.comPort.compidcurrent,
                    MAVLink.MAV_CMD.DO_SET_SERVO,
                    channel, pwm, 0, 0, 0, 0, 0
                );
                return true;
            }
            catch (Exception ex)
            {
                MessageBox.Show("Servo komutu g\u00f6nderilemedi: " + ex.Message);
                return false;
            }
        }
    }
}
