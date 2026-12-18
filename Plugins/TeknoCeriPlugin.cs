// TeknoÇeri - Modern Açılıp Kapanabilir Canlı Kamera Paneli & Görev 2 Eklentisi
// - Flight Data haritasının (MainH.Panel2) hemen sağında modern koyu tema ile sabit, sürüklenebilir ve açılıp kapanabilir Kamera Paneli oluşturur.
// - Panel kapatıldığında dünya haritası otomatik olarak tam genişliğe döner.
// - Orijinal Mission Planner uçuş, MAVLink, kalibrasyon ve harita kodlarına dokunmaz.

using System;
using System.Drawing;
using System.IO;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using MissionPlanner;
using MissionPlanner.Plugin;

namespace TeknoCeriPlugin
{
    public class TeknoCeriIHAPlugin : Plugin
    {
        private const int RedPayloadChannel = 9;    // Mavi hedef (4x4 m) -> Kırmızı yük
        private const int BluePayloadChannel = 10;  // Kırmızı hedef (2x2 m) -> Mavi yük
        private const int PwmLocked = 1100;
        private const int PwmRelease = 1900;

        // TeknoÇeri Dark renk paleti
        private static readonly Color BgRoot = Color.FromArgb(15, 20, 30);
        private static readonly Color BgCard = Color.FromArgb(24, 32, 48);
        private static readonly Color BgInput = Color.FromArgb(17, 24, 39);
        private static readonly Color BorderSubtle = Color.FromArgb(45, 58, 82);
        private static readonly Color AccentRed = Color.FromArgb(220, 38, 38);
        private static readonly Color AccentBlue = Color.FromArgb(37, 99, 235);
        private static readonly Color AccentGreen = Color.FromArgb(34, 197, 94);
        private static readonly Color AccentAmber = Color.FromArgb(245, 158, 11);
        private static readonly Color TextMain = Color.FromArgb(241, 245, 249);
        private static readonly Color TextMuted = Color.FromArgb(148, 163, 184);

        private string _videoUrl = "http://localhost:8080/video";
        private CancellationTokenSource _streamCts;

        // Sağ açılıp kapanabilir panel bileşenleri
        private Panel _cameraPanel;
        private Splitter _splitter;
        private Panel _toggleStrip;
        private Button _toggleBtn;
        private PictureBox _sideVideoBox;
        private Label _sideStatusBadge;
        private Label _sideStatusDetail;
        private TextBox _sideUrlBox;
        private Label _kpiMode;
        private Label _kpiAlt;
        private Label _kpiSpeed;
        private Label _kpiAtt;
        private Label _lblRedState;
        private Label _lblBlueState;

        // Ayrı (pop-out) pencere bileşenleri
        private Form _popoutForm;
        private PictureBox _popoutVideoBox;
        private Label _popoutTelemLabel;
        private Label _popoutStatusLabel;
        private TextBox _popoutUrlBox;

        public override string Name => "Tekno\u00c7eri Sabit Kanat \u0130HA & Canl\u0131 Kamera Paneli";
        public override string Version => "1.3.0";
        public override string Author => "Tekno\u00c7eri \u0130HA Tak\u0131m\u0131";

        public override bool Init()
        {
            loopratehz = 4.0f;
            return true;
        }

        public override bool Loaded()
        {
            var menuToggle = new ToolStripMenuItem("Tekno\u00c7eri Kamera Panelini A\u00e7 / Kapat");
            menuToggle.Click += (s, e) => ToggleSidePanel();
            Host.FDMenuMap.Items.Add(menuToggle);

            var menuPopout = new ToolStripMenuItem("Tekno\u00c7eri Kamera (Ayr\u0131 Pencere)");
            menuPopout.Click += (s, e) => OpenPopoutWindow();
            Host.FDMenuMap.Items.Add(menuPopout);

            MainV2.instance.BeginInvoke((Action)(() => AttachSideCameraPanel()));
            return true;
        }

        private Panel CreateKpiCard(string title, out Label valueLabel)
        {
            var card = new Panel
            {
                BackColor = BgCard,
                Dock = DockStyle.Fill,
                Margin = new Padding(3),
                Padding = new Padding(8, 5, 8, 5)
            };
            var lblCaption = new Label
            {
                Text = title,
                Dock = DockStyle.Top,
                Height = 14,
                ForeColor = TextMuted,
                Font = new Font("Segoe UI", 7.2f, FontStyle.Bold)
            };
            valueLabel = new Label
            {
                Text = "---",
                Dock = DockStyle.Fill,
                ForeColor = TextMain,
                Font = new Font("Consolas", 9.5f, FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleLeft
            };
            card.Controls.Add(valueLabel);
            card.Controls.Add(lblCaption);
            return card;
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

                // 1. En sağdaki şık dikey aç/kapa şeridi
                _toggleStrip = new Panel
                {
                    Dock = DockStyle.Right,
                    Width = 30,
                    BackColor = BgRoot
                };

                _toggleBtn = new Button
                {
                    Dock = DockStyle.Fill,
                    Text = "\u25b6\n\nK\nA\nM\nE\nR\nA",
                    BackColor = BgCard,
                    ForeColor = TextMain,
                    FlatStyle = FlatStyle.Flat,
                    Font = new Font("Segoe UI", 8.2f, FontStyle.Bold),
                    Cursor = Cursors.Hand
                };
                _toggleBtn.FlatAppearance.BorderColor = AccentRed;
                _toggleBtn.FlatAppearance.BorderSize = 1;
                _toggleBtn.FlatAppearance.MouseOverBackColor = Color.FromArgb(35, 45, 68);
                _toggleBtn.Click += (s, e) => ToggleSidePanel();
                _toggleStrip.Controls.Add(_toggleBtn);

                // 2. Modern TeknoÇeri Kamera Paneli
                _cameraPanel = new Panel
                {
                    Dock = DockStyle.Right,
                    Width = 420,
                    MinimumSize = new Size(320, 240),
                    BackColor = BgRoot,
                    ForeColor = TextMain,
                    Padding = new Padding(8)
                };

                // Üst kırmızı vurgu çizgisi
                var accentLine = new Panel
                {
                    Dock = DockStyle.Top,
                    Height = 3,
                    BackColor = AccentRed
                };

                // Başlık çubuğu
                var headerBar = new Panel
                {
                    Dock = DockStyle.Top,
                    Height = 38,
                    BackColor = BgCard,
                    Padding = new Padding(8, 0, 4, 0)
                };

                var lblTitle = new Label
                {
                    Text = "TEKNO\u00c7ER\u0130 CANLI KAMERA",
                    Location = new Point(8, 10),
                    AutoSize = true,
                    ForeColor = TextMain,
                    Font = new Font("Segoe UI", 9.2f, FontStyle.Bold)
                };

                _sideStatusBadge = new Label
                {
                    Text = "\u25cf BEKLEMEDE",
                    Location = new Point(195, 11),
                    AutoSize = true,
                    ForeColor = TextMuted,
                    Font = new Font("Segoe UI", 7.8f, FontStyle.Bold)
                };

                var btnClose = new Button
                {
                    Text = "\u2715",
                    Dock = DockStyle.Right,
                    Width = 30,
                    BackColor = BgCard,
                    ForeColor = TextMuted,
                    FlatStyle = FlatStyle.Flat,
                    Cursor = Cursors.Hand
                };
                btnClose.FlatAppearance.BorderSize = 0;
                btnClose.FlatAppearance.MouseOverBackColor = AccentRed;
                btnClose.Click += (s, e) => SetSidePanelVisible(false);

                var btnPopout = new Button
                {
                    Text = "Ayr\u0131 Pencere",
                    Dock = DockStyle.Right,
                    Width = 86,
                    BackColor = Color.FromArgb(30, 41, 59),
                    ForeColor = TextMain,
                    FlatStyle = FlatStyle.Flat,
                    Font = new Font("Segoe UI", 7.8f, FontStyle.Bold),
                    Cursor = Cursors.Hand
                };
                btnPopout.FlatAppearance.BorderSize = 0;
                btnPopout.FlatAppearance.MouseOverBackColor = AccentBlue;
                btnPopout.Click += (s, e) => OpenPopoutWindow();

                headerBar.Controls.Add(lblTitle);
                headerBar.Controls.Add(_sideStatusBadge);
                headerBar.Controls.Add(btnPopout);
                headerBar.Controls.Add(btnClose);

                // URL bağlantı çubuğu
                var urlBar = new Panel
                {
                    Dock = DockStyle.Top,
                    Height = 38,
                    BackColor = BgRoot,
                    Padding = new Padding(0, 6, 0, 6)
                };

                _sideUrlBox = new TextBox
                {
                    Text = _videoUrl,
                    Dock = DockStyle.Fill,
                    BackColor = BgInput,
                    ForeColor = TextMain,
                    Font = new Font("Consolas", 9f),
                    BorderStyle = BorderStyle.FixedSingle
                };

                var btnStop = new Button
                {
                    Text = "Durdur",
                    Dock = DockStyle.Right,
                    Width = 60,
                    BackColor = Color.FromArgb(51, 65, 85),
                    ForeColor = TextMain,
                    FlatStyle = FlatStyle.Flat,
                    Font = new Font("Segoe UI", 8.2f, FontStyle.Bold),
                    Cursor = Cursors.Hand
                };
                btnStop.FlatAppearance.BorderSize = 0;
                btnStop.Click += (s, e) => StopMjpegStream();

                var btnConnect = new Button
                {
                    Text = "Ba\u011flan",
                    Dock = DockStyle.Right,
                    Width = 68,
                    BackColor = AccentRed,
                    ForeColor = Color.White,
                    FlatStyle = FlatStyle.Flat,
                    Font = new Font("Segoe UI", 8.2f, FontStyle.Bold),
                    Cursor = Cursors.Hand
                };
                btnConnect.FlatAppearance.BorderSize = 0;
                btnConnect.Click += (s, e) =>
                {
                    _videoUrl = _sideUrlBox.Text.Trim();
                    StartMjpegStream(_videoUrl);
                };

                urlBar.Controls.Add(_sideUrlBox);
                urlBar.Controls.Add(btnConnect);
                urlBar.Controls.Add(btnStop);

                // Alt Telemetri KPI Kartları + Görev 2 Yük Kontrol Kartı
                var bottomContainer = new Panel
                {
                    Dock = DockStyle.Bottom,
                    Height = 206,
                    BackColor = BgRoot,
                    Padding = new Padding(0, 6, 0, 0)
                };

                _sideStatusDetail = new Label
                {
                    Text = "Ak\u0131\u015f bekleniyor (Ba\u011flan butonuna bas\u0131n)",
                    Dock = DockStyle.Top,
                    Height = 18,
                    ForeColor = TextMuted,
                    Font = new Font("Segoe UI", 7.8f)
                };

                // 2x2 Telemetri Kart Izgarası
                var kpiGrid = new TableLayoutPanel
                {
                    Dock = DockStyle.Top,
                    Height = 86,
                    ColumnCount = 2,
                    RowCount = 2,
                    BackColor = BgRoot
                };
                kpiGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
                kpiGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
                kpiGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 50f));
                kpiGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 50f));

                kpiGrid.Controls.Add(CreateKpiCard("U\u00c7U\u015e MODU", out _kpiMode), 0, 0);
                kpiGrid.Controls.Add(CreateKpiCard("\u0130RT\u0130FA (REL)", out _kpiAlt), 1, 0);
                kpiGrid.Controls.Add(CreateKpiCard("YER HIZI", out _kpiSpeed), 0, 1);
                kpiGrid.Controls.Add(CreateKpiCard("ROLL / PITCH", out _kpiAtt), 1, 1);

                // Görev 2 Yük Kartı
                var payloadCard = new Panel
                {
                    Dock = DockStyle.Fill,
                    BackColor = BgCard,
                    Padding = new Padding(8, 6, 8, 6),
                    Margin = new Padding(3)
                };

                var lblPayloadHeader = new Label
                {
                    Text = "G\u00d6REV 2 - FAYDALI Y\u00dcK KONTROL\u00dc",
                    Location = new Point(8, 5),
                    AutoSize = true,
                    ForeColor = TextMuted,
                    Font = new Font("Segoe UI", 7.5f, FontStyle.Bold)
                };

                _lblRedState = new Label
                {
                    Text = "Y\u00fck 1: HAZIR",
                    Location = new Point(215, 5),
                    AutoSize = true,
                    ForeColor = AccentGreen,
                    Font = new Font("Consolas", 7.8f, FontStyle.Bold)
                };

                _lblBlueState = new Label
                {
                    Text = "Y\u00fck 2: HAZIR",
                    Location = new Point(305, 5),
                    AutoSize = true,
                    ForeColor = AccentGreen,
                    Font = new Font("Consolas", 7.8f, FontStyle.Bold)
                };

                var btnRed = new Button
                {
                    Text = "Y\u00fck 1 B\u0131rak (Ch 9)",
                    Location = new Point(8, 25),
                    Size = new Size(185, 28),
                    BackColor = AccentRed,
                    ForeColor = Color.White,
                    FlatStyle = FlatStyle.Flat,
                    Font = new Font("Segoe UI", 8.3f, FontStyle.Bold),
                    Cursor = Cursors.Hand
                };
                btnRed.FlatAppearance.BorderSize = 0;
                btnRed.Click += (s, e) =>
                {
                    if (SendServo(RedPayloadChannel, PwmRelease))
                    {
                        _lblRedState.Text = "Y\u00fck 1: ATILDI";
                        _lblRedState.ForeColor = AccentAmber;
                    }
                };

                var btnBlue = new Button
                {
                    Text = "Y\u00fck 2 B\u0131rak (Ch 10)",
                    Location = new Point(201, 25),
                    Size = new Size(185, 28),
                    BackColor = AccentBlue,
                    ForeColor = Color.White,
                    FlatStyle = FlatStyle.Flat,
                    Font = new Font("Segoe UI", 8.3f, FontStyle.Bold),
                    Cursor = Cursors.Hand
                };
                btnBlue.FlatAppearance.BorderSize = 0;
                btnBlue.Click += (s, e) =>
                {
                    if (SendServo(BluePayloadChannel, PwmRelease))
                    {
                        _lblBlueState.Text = "Y\u00fck 2: ATILDI";
                        _lblBlueState.ForeColor = AccentAmber;
                    }
                };

                var btnLock = new Button
                {
                    Text = "T\u00fcm Servolar\u0131 Kilitle (S\u0131f\u0131rla)",
                    Location = new Point(8, 58),
                    Size = new Size(378, 26),
                    BackColor = Color.FromArgb(51, 65, 85),
                    ForeColor = TextMain,
                    FlatStyle = FlatStyle.Flat,
                    Font = new Font("Segoe UI", 8.2f, FontStyle.Bold),
                    Cursor = Cursors.Hand
                };
                btnLock.FlatAppearance.BorderSize = 0;
                btnLock.Click += (s, e) =>
                {
                    SendServo(RedPayloadChannel, PwmLocked);
                    SendServo(BluePayloadChannel, PwmLocked);
                    _lblRedState.Text = "Y\u00fck 1: HAZIR";
                    _lblRedState.ForeColor = AccentGreen;
                    _lblBlueState.Text = "Y\u00fck 2: HAZIR";
                    _lblBlueState.ForeColor = AccentGreen;
                };

                payloadCard.Controls.AddRange(new Control[]
                {
                    lblPayloadHeader, _lblRedState, _lblBlueState, btnRed, btnBlue, btnLock
                });

                bottomContainer.Controls.Add(payloadCard);
                bottomContainer.Controls.Add(kpiGrid);
                bottomContainer.Controls.Add(_sideStatusDetail);

                // Canlı video alanı (ince çerçeveli)
                var videoFrame = new Panel
                {
                    Dock = DockStyle.Fill,
                    BackColor = BorderSubtle,
                    Padding = new Padding(1)
                };
                _sideVideoBox = new PictureBox
                {
                    Dock = DockStyle.Fill,
                    BackColor = Color.FromArgb(9, 12, 18),
                    SizeMode = PictureBoxSizeMode.Zoom
                };
                videoFrame.Controls.Add(_sideVideoBox);

                // Z-order: Fill önde, Top/Bottom kenarlarda
                _cameraPanel.Controls.Add(videoFrame);
                _cameraPanel.Controls.Add(urlBar);
                _cameraPanel.Controls.Add(headerBar);
                _cameraPanel.Controls.Add(accentLine);
                _cameraPanel.Controls.Add(bottomContainer);

                // 3. Sürüklenebilir genişlik ayırıcısı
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
            if (_toggleBtn != null && !_toggleBtn.IsDisposed)
            {
                _toggleBtn.Text = visible
                    ? "\u25b6\n\nK\nA\nM\nE\nR\nA"
                    : "\u25c0\n\nK\nA\nM\nE\nR\nA";
            }
        }

        public override bool Loop()
        {
            string modeStr = string.IsNullOrEmpty(Host.cs.mode) ? "---" : Host.cs.mode;
            string altStr = string.Format("{0:0.1} m", Host.cs.alt);
            string speedStr = string.Format("{0:0.1} m/s", Host.cs.groundspeed);
            string attStr = string.Format("R:{0:+0;-0}\u00b0 P:{1:+0;-0}\u00b0", Host.cs.roll, Host.cs.pitch);
            string summary = string.Format(
                "MOD: {0} | \u0130RT\u0130FA: {1} | HIZ: {2} | {3}",
                modeStr, altStr, speedStr, attStr
            );

            if (_cameraPanel != null && !_cameraPanel.IsDisposed && _kpiMode != null)
            {
                try
                {
                    _cameraPanel.BeginInvoke((Action)(() =>
                    {
                        _kpiMode.Text = modeStr;
                        _kpiAlt.Text = altStr;
                        _kpiSpeed.Text = speedStr;
                        _kpiAtt.Text = attStr;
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
                Size = new Size(860, 620),
                MinimumSize = new Size(700, 520),
                BackColor = BgRoot,
                ForeColor = TextMain,
                StartPosition = FormStartPosition.CenterScreen
            };

            var topBar = new Panel
            {
                Dock = DockStyle.Top,
                Height = 46,
                BackColor = BgCard,
                Padding = new Padding(8)
            };

            var lblUrl = new Label
            {
                Text = "Kamera MJPEG URL:",
                AutoSize = true,
                Location = new Point(10, 14),
                ForeColor = TextMuted
            };

            _popoutUrlBox = new TextBox
            {
                Text = _videoUrl,
                Location = new Point(140, 11),
                Width = 370,
                BackColor = BgInput,
                ForeColor = TextMain,
                Font = new Font("Consolas", 9.5f),
                BorderStyle = BorderStyle.FixedSingle
            };

            var btnConnect = new Button
            {
                Text = "Ba\u011flan",
                Location = new Point(520, 10),
                Size = new Size(90, 26),
                BackColor = AccentRed,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold)
            };
            btnConnect.FlatAppearance.BorderSize = 0;
            btnConnect.Click += (s, e) =>
            {
                _videoUrl = _popoutUrlBox.Text.Trim();
                if (_sideUrlBox != null && !_sideUrlBox.IsDisposed)
                    _sideUrlBox.Text = _videoUrl;
                StartMjpegStream(_videoUrl);
            };

            var btnStop = new Button
            {
                Text = "Durdur",
                Location = new Point(618, 10),
                Size = new Size(80, 26),
                BackColor = Color.FromArgb(51, 65, 85),
                ForeColor = TextMain,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold)
            };
            btnStop.FlatAppearance.BorderSize = 0;
            btnStop.Click += (s, e) => StopMjpegStream();

            topBar.Controls.AddRange(new Control[] { lblUrl, _popoutUrlBox, btnConnect, btnStop });

            var bottomPanel = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 104,
                BackColor = BgCard,
                Padding = new Padding(10)
            };

            _popoutTelemLabel = new Label
            {
                Text = "Telemetri bekleniyor...",
                Location = new Point(12, 8),
                Size = new Size(800, 20),
                ForeColor = AccentGreen,
                Font = new Font("Consolas", 9.5f, FontStyle.Bold)
            };

            _popoutStatusLabel = new Label
            {
                Text = "Kamera durumu: Beklemede",
                Location = new Point(12, 30),
                Size = new Size(800, 18),
                ForeColor = TextMuted,
                Font = new Font("Segoe UI", 8.5f)
            };

            var btnDropRed = new Button
            {
                Text = "Y\u00fck 1 B\u0131rak (K\u0131rm\u0131z\u0131 \u2192 Mavi 4\u00d74 | Ch 9)",
                Location = new Point(12, 56),
                Size = new Size(280, 34),
                BackColor = AccentRed,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold)
            };
            btnDropRed.FlatAppearance.BorderSize = 0;
            btnDropRed.Click += (s, e) => SendServo(RedPayloadChannel, PwmRelease);

            var btnDropBlue = new Button
            {
                Text = "Y\u00fck 2 B\u0131rak (Mavi \u2192 K\u0131rm\u0131z\u0131 2\u00d72 | Ch 10)",
                Location = new Point(302, 56),
                Size = new Size(280, 34),
                BackColor = AccentBlue,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold)
            };
            btnDropBlue.FlatAppearance.BorderSize = 0;
            btnDropBlue.Click += (s, e) => SendServo(BluePayloadChannel, PwmRelease);

            var btnLock = new Button
            {
                Text = "Servolar\u0131 Kilitle (S\u0131f\u0131rla)",
                Location = new Point(592, 56),
                Size = new Size(195, 34),
                BackColor = Color.FromArgb(51, 65, 85),
                ForeColor = TextMain,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold)
            };
            btnLock.FlatAppearance.BorderSize = 0;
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
                BackColor = Color.FromArgb(9, 12, 18),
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
                    if (!token.IsCancellationRequested)
                    {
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
            bool usedSide = false;
            if (_cameraPanel != null && !_cameraPanel.IsDisposed && _cameraPanel.Visible && _sideVideoBox != null)
            {
                var copyForSide = new Bitmap(bmp);
                usedSide = true;
                try
                {
                    _cameraPanel.BeginInvoke((Action)(() =>
                    {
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
