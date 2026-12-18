// TeknoÇeri - Mission Planner Açılıp Kapanabilir Canlı Kamera Paneli & Görev 2 Eklentisi
// - Flight Data haritasının (MainH.Panel2) hemen sağında sabit, sürüklenebilir ve açılıp kapanabilir Kamera Paneli oluşturur.
// - Panel kapatıldığında dünya haritası otomatik olarak tam genişliğe döner.
// - İstenirse "Ayrı Pencere" butonu veya harita sağ tık menüsüyle ikinci monitörde büyük pencerede açılabilir.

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

        private string _videoUrl = "http://localhost:8080/video";
        private CancellationTokenSource _streamCts;

        // Haritanın sağındaki açılıp kapanabilir panel bileşenleri
        private Panel _cameraPanel;
        private Splitter _splitter;
        private Panel _toggleStrip;
        private Button _toggleBtn;
        private PictureBox _sideVideoBox;
        private Label _sideTelemLabel;
        private Label _sideStatusLabel;
        private TextBox _sideUrlBox;

        // Ayrı (pop-out) pencere bileşenleri
        private Form _popoutForm;
        private PictureBox _popoutVideoBox;
        private Label _popoutTelemLabel;
        private Label _popoutStatusLabel;
        private TextBox _popoutUrlBox;

        public override string Name => "Tekno\u00c7eri Sabit Kanat \u0130HA & Canl\u0131 Kamera Paneli";
        public override string Version => "1.2.0";
        public override string Author => "Tekno\u00c7eri \u0130HA Tak\u0131m\u0131";

        public override bool Init()
        {
            loopratehz = 4.0f;
            return true;
        }

        public override bool Loaded()
        {
            // Harita sağ tık menüsüne hızlı aç/kapa ve ayrı pencere seçenekleri ekle
            var menuToggle = new ToolStripMenuItem("Tekno\u00c7eri Kamera Panelini A\u00e7 / Kapat");
            menuToggle.Click += (s, e) => ToggleSidePanel();
            Host.FDMenuMap.Items.Add(menuToggle);

            var menuPopout = new ToolStripMenuItem("Tekno\u00c7eri Kamera (Ayr\u0131 Pencere)");
            menuPopout.Click += (s, e) => OpenPopoutWindow();
            Host.FDMenuMap.Items.Add(menuPopout);

            // Flight Data haritasının sağına açılıp kapanabilir paneli yerleştir
            MainV2.instance.BeginInvoke((Action)(() => AttachSideCameraPanel()));
            return true;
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

                // 1. En sağdaki ince aç/kapa şeridi (harita kontrollerini asla kapatmaz)
                _toggleStrip = new Panel
                {
                    Dock = DockStyle.Right,
                    Width = 30,
                    BackColor = Color.FromArgb(20, 24, 34)
                };

                _toggleBtn = new Button
                {
                    Dock = DockStyle.Fill,
                    Text = "\u25b6\n\nK\nA\nM\nE\nR\nA",
                    BackColor = Color.FromArgb(24, 30, 42),
                    ForeColor = Color.WhiteSmoke,
                    FlatStyle = FlatStyle.Flat,
                    Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                    Cursor = Cursors.Hand
                };
                _toggleBtn.FlatAppearance.BorderColor = Color.FromArgb(220, 38, 38);
                _toggleBtn.FlatAppearance.BorderSize = 1;
                _toggleBtn.Click += (s, e) => ToggleSidePanel();
                _toggleStrip.Controls.Add(_toggleBtn);

                // 2. Açılıp kapanabilir Kamera Paneli
                _cameraPanel = new Panel
                {
                    Dock = DockStyle.Right,
                    Width = 410,
                    MinimumSize = new Size(280, 200),
                    BackColor = Color.FromArgb(16, 20, 28),
                    ForeColor = Color.WhiteSmoke,
                    Padding = new Padding(6)
                };

                // Üst başlık şeridi
                var headerBar = new Panel
                {
                    Dock = DockStyle.Top,
                    Height = 34,
                    BackColor = Color.FromArgb(24, 30, 42)
                };

                var lblTitle = new Label
                {
                    Text = "Tekno\u00c7eri Canl\u0131 Kamera",
                    Location = new Point(8, 8),
                    AutoSize = true,
                    ForeColor = Color.White,
                    Font = new Font("Segoe UI", 9.5f, FontStyle.Bold)
                };

                var btnClose = new Button
                {
                    Text = "\u2715",
                    Dock = DockStyle.Right,
                    Width = 32,
                    BackColor = Color.FromArgb(40, 48, 64),
                    ForeColor = Color.White,
                    FlatStyle = FlatStyle.Flat,
                    Cursor = Cursors.Hand
                };
                btnClose.FlatAppearance.BorderSize = 0;
                btnClose.Click += (s, e) => SetSidePanelVisible(false);

                var btnPopout = new Button
                {
                    Text = "Ayr\u0131 Pencere",
                    Dock = DockStyle.Right,
                    Width = 92,
                    BackColor = Color.FromArgb(37, 99, 235),
                    ForeColor = Color.White,
                    FlatStyle = FlatStyle.Flat,
                    Font = new Font("Segoe UI", 8f, FontStyle.Bold),
                    Cursor = Cursors.Hand
                };
                btnPopout.FlatAppearance.BorderSize = 0;
                btnPopout.Click += (s, e) => OpenPopoutWindow();

                headerBar.Controls.Add(lblTitle);
                headerBar.Controls.Add(btnPopout);
                headerBar.Controls.Add(btnClose);

                // URL ve Bağlan çubuğu
                var urlBar = new Panel
                {
                    Dock = DockStyle.Top,
                    Height = 36,
                    BackColor = Color.FromArgb(18, 23, 33),
                    Padding = new Padding(4, 6, 4, 4)
                };

                _sideUrlBox = new TextBox
                {
                    Text = _videoUrl,
                    Dock = DockStyle.Fill,
                    BackColor = Color.FromArgb(12, 16, 22),
                    ForeColor = Color.White,
                    BorderStyle = BorderStyle.FixedSingle
                };

                var btnStop = new Button
                {
                    Text = "Durdur",
                    Dock = DockStyle.Right,
                    Width = 60,
                    BackColor = Color.FromArgb(55, 65, 81),
                    ForeColor = Color.White,
                    FlatStyle = FlatStyle.Flat
                };
                btnStop.Click += (s, e) => StopMjpegStream();

                var btnConnect = new Button
                {
                    Text = "Ba\u011flan",
                    Dock = DockStyle.Right,
                    Width = 68,
                    BackColor = Color.FromArgb(220, 38, 38),
                    ForeColor = Color.White,
                    FlatStyle = FlatStyle.Flat
                };
                btnConnect.Click += (s, e) =>
                {
                    _videoUrl = _sideUrlBox.Text.Trim();
                    StartMjpegStream(_videoUrl);
                };

                urlBar.Controls.Add(_sideUrlBox);
                urlBar.Controls.Add(btnConnect);
                urlBar.Controls.Add(btnStop);

                // Alt telemetri & Görev 2 yük kontrol çubuğu
                var bottomBar = new Panel
                {
                    Dock = DockStyle.Bottom,
                    Height = 108,
                    BackColor = Color.FromArgb(24, 30, 42),
                    Padding = new Padding(6)
                };

                _sideTelemLabel = new Label
                {
                    Text = "Telemetri bekleniyor...",
                    Location = new Point(6, 6),
                    Size = new Size(384, 18),
                    ForeColor = Color.LightGreen,
                    Font = new Font("Consolas", 8.5f, FontStyle.Bold)
                };

                _sideStatusLabel = new Label
                {
                    Text = "Kamera: Beklemede (Ba\u011flan'a bas\u0131n)",
                    Location = new Point(6, 26),
                    Size = new Size(384, 16),
                    ForeColor = Color.LightGray,
                    Font = new Font("Segoe UI", 8f)
                };

                var btnRed = new Button
                {
                    Text = "Y\u00fck 1 (K\u0131rm\u0131z\u0131 | Ch 9)",
                    Location = new Point(6, 48),
                    Size = new Size(188, 26),
                    BackColor = Color.FromArgb(220, 38, 38),
                    ForeColor = Color.White,
                    FlatStyle = FlatStyle.Flat
                };
                btnRed.Click += (s, e) => SendServo(RedPayloadChannel, PwmRelease);

                var btnBlue = new Button
                {
                    Text = "Y\u00fck 2 (Mavi | Ch 10)",
                    Location = new Point(200, 48),
                    Size = new Size(188, 26),
                    BackColor = Color.FromArgb(37, 99, 235),
                    ForeColor = Color.White,
                    FlatStyle = FlatStyle.Flat
                };
                btnBlue.Click += (s, e) => SendServo(BluePayloadChannel, PwmRelease);

                var btnLock = new Button
                {
                    Text = "T\u00fcm Servolar\u0131 Kilitle (S\u0131f\u0131rla)",
                    Location = new Point(6, 78),
                    Size = new Size(382, 24),
                    BackColor = Color.FromArgb(55, 65, 81),
                    ForeColor = Color.White,
                    FlatStyle = FlatStyle.Flat
                };
                btnLock.Click += (s, e) =>
                {
                    SendServo(RedPayloadChannel, PwmLocked);
                    SendServo(BluePayloadChannel, PwmLocked);
                };

                bottomBar.Controls.AddRange(new Control[]
                {
                    _sideTelemLabel, _sideStatusLabel, btnRed, btnBlue, btnLock
                });

                // Canlı video alanı
                _sideVideoBox = new PictureBox
                {
                    Dock = DockStyle.Fill,
                    BackColor = Color.Black,
                    SizeMode = PictureBoxSizeMode.Zoom
                };

                // Z-order: Fill en önde, Top/Bottom kenarlarda
                _cameraPanel.Controls.Add(_sideVideoBox);
                _cameraPanel.Controls.Add(urlBar);
                _cameraPanel.Controls.Add(headerBar);
                _cameraPanel.Controls.Add(bottomBar);

                // 3. Kullanıcı harita ile kamera paneli arasındaki genişliği sürükleyebilsin
                _splitter = new Splitter
                {
                    Dock = DockStyle.Right,
                    Width = 5,
                    BackColor = Color.FromArgb(45, 55, 72)
                };

                // Map host'a sırayla ekle: dıştan içe -> toggleStrip, cameraPanel, splitter, harita (Fill)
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
            string summary = string.Format(
                "MOD: {0} | \u0130RT\u0130FA: {1:0.1} m | HIZ: {2:0.1} m/s | R:{3:+0;-0}\u00b0 P:{4:+0;-0}\u00b0",
                Host.cs.mode, Host.cs.alt, Host.cs.groundspeed, Host.cs.roll, Host.cs.pitch
            );

            if (_cameraPanel != null && !_cameraPanel.IsDisposed && _sideTelemLabel != null)
            {
                try { _cameraPanel.BeginInvoke((Action)(() => _sideTelemLabel.Text = summary)); } catch { }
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
                Size = new Size(840, 620),
                MinimumSize = new Size(700, 520),
                BackColor = Color.FromArgb(16, 20, 28),
                ForeColor = Color.WhiteSmoke,
                StartPosition = FormStartPosition.CenterScreen
            };

            var topBar = new Panel
            {
                Dock = DockStyle.Top,
                Height = 46,
                BackColor = Color.FromArgb(24, 30, 42),
                Padding = new Padding(8)
            };

            var lblUrl = new Label
            {
                Text = "Kamera MJPEG URL:",
                AutoSize = true,
                Location = new Point(10, 14),
                ForeColor = Color.Silver
            };

            _popoutUrlBox = new TextBox
            {
                Text = _videoUrl,
                Location = new Point(140, 11),
                Width = 360,
                BackColor = Color.FromArgb(16, 20, 28),
                ForeColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle
            };

            var btnConnect = new Button
            {
                Text = "Ba\u011flan",
                Location = new Point(510, 10),
                Size = new Size(90, 26),
                BackColor = Color.FromArgb(220, 38, 38),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat
            };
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
                Location = new Point(608, 10),
                Size = new Size(80, 26),
                BackColor = Color.FromArgb(55, 65, 81),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat
            };
            btnStop.Click += (s, e) => StopMjpegStream();

            topBar.Controls.AddRange(new Control[] { lblUrl, _popoutUrlBox, btnConnect, btnStop });

            var bottomPanel = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 104,
                BackColor = Color.FromArgb(24, 30, 42),
                Padding = new Padding(10)
            };

            _popoutTelemLabel = new Label
            {
                Text = "Telemetri bekleniyor...",
                Location = new Point(12, 8),
                Size = new Size(780, 20),
                ForeColor = Color.LightGreen,
                Font = new Font("Consolas", 9.5f, FontStyle.Bold)
            };

            _popoutStatusLabel = new Label
            {
                Text = "Kamera durumu: Beklemede",
                Location = new Point(12, 30),
                Size = new Size(780, 18),
                ForeColor = Color.LightGray,
                Font = new Font("Segoe UI", 8.5f)
            };

            var btnDropRed = new Button
            {
                Text = "Y\u00fck 1 B\u0131rak (K\u0131rm\u0131z\u0131 \u2192 Mavi 4\u00d74 | Ch 9)",
                Location = new Point(12, 56),
                Size = new Size(275, 34),
                BackColor = Color.FromArgb(220, 38, 38),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat
            };
            btnDropRed.Click += (s, e) => SendServo(RedPayloadChannel, PwmRelease);

            var btnDropBlue = new Button
            {
                Text = "Y\u00fck 2 B\u0131rak (Mavi \u2192 K\u0131rm\u0131z\u0131 2\u00d72 | Ch 10)",
                Location = new Point(296, 56),
                Size = new Size(275, 34),
                BackColor = Color.FromArgb(37, 99, 235),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat
            };
            btnDropBlue.Click += (s, e) => SendServo(BluePayloadChannel, PwmRelease);

            var btnLock = new Button
            {
                Text = "Servolar\u0131 Kilitle (S\u0131f\u0131rla)",
                Location = new Point(580, 56),
                Size = new Size(190, 34),
                BackColor = Color.FromArgb(55, 65, 81),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat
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
                BackColor = Color.Black,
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

            SetCamStatus("Ba\u011flan\u0131l\u0131yor: " + url);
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
            SetCamStatus("Durduruldu");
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
                        SetCamStatus("Canl\u0131 ak\u0131\u015f aktif: " + url);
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
                        SetCamStatus("Yeniden ba\u011flan\u0131l\u0131yor... (" + ex.Message + ")");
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

        private void SetCamStatus(string text)
        {
            string msg = "Kamera: " + text;
            if (_cameraPanel != null && !_cameraPanel.IsDisposed && _sideStatusLabel != null)
            {
                try { _cameraPanel.BeginInvoke((Action)(() => _sideStatusLabel.Text = msg)); } catch { }
            }
            if (_popoutForm != null && !_popoutForm.IsDisposed && _popoutStatusLabel != null)
            {
                try { _popoutForm.BeginInvoke((Action)(() => _popoutStatusLabel.Text = msg)); } catch { }
            }
        }

        private void SendServo(int channel, int pwm)
        {
            try
            {
                MainV2.comPort.doCommand(
                    (byte)MainV2.comPort.sysidcurrent,
                    (byte)MainV2.comPort.compidcurrent,
                    MAVLink.MAV_CMD.DO_SET_SERVO,
                    channel, pwm, 0, 0, 0, 0, 0
                );
            }
            catch (Exception ex)
            {
                MessageBox.Show("Servo komutu g\u00f6nderilemedi: " + ex.Message);
            }
        }
    }
}
