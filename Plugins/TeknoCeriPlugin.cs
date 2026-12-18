// TeknoÇeri - Mission Planner Yerleşik Canlı Kamera Paneli & Görev 2 Eklentisi
// 1) Flight Data ekranına doğrudan "TeknoÇeri Kamera" sekmesi olarak gömülür.
// 2) İstenirse "Ayrı Pencere" butonu veya harita sağ tık menüsüyle büyük pencerede açılabilir.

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

        // Flight Data içine gömülü sekme bileşenleri
        private TabPage _dockedTab;
        private PictureBox _dockedVideoBox;
        private Label _dockedTelemLabel;
        private Label _dockedStatusLabel;
        private TextBox _dockedUrlBox;

        // Ayrı (pop-out) pencere bileşenleri
        private Form _popoutForm;
        private PictureBox _popoutVideoBox;
        private Label _popoutTelemLabel;
        private Label _popoutStatusLabel;
        private TextBox _popoutUrlBox;

        public override string Name => "Tekno\u00c7eri Sabit Kanat \u0130HA & Canl\u0131 Kamera";
        public override string Version => "1.1.0";
        public override string Author => "Tekno\u00c7eri \u0130HA Tak\u0131m\u0131";

        public override bool Init()
        {
            loopratehz = 4.0f;
            return true;
        }

        public override bool Loaded()
        {
            // 1. Flight Data harita sağ tık menüsü (ayrı büyük pencere)
            var menuItem = new ToolStripMenuItem("Tekno\u00c7eri Canl\u0131 Kamera & G\u00f6rev 2 Paneli");
            menuItem.Click += (s, e) => OpenPopoutWindow();
            Host.FDMenuMap.Items.Add(menuItem);

            // 2. Flight Data alt sekme çubuğuna doğrudan gömülü "TeknoÇeri Kamera" sekmesi ekle
            MainV2.instance.BeginInvoke((Action)(() => AttachDockedCameraTab()));
            return true;
        }

        private void AttachDockedCameraTab()
        {
            try
            {
                if (MainV2.instance == null || MainV2.instance.FlightData == null)
                    return;

                var found = MainV2.instance.FlightData.Controls.Find("tabControlactions", true);
                if (found.Length == 0 || !(found[0] is TabControl tabControl))
                    return;

                _dockedTab = new TabPage("Tekno\u00c7eri Kamera")
                {
                    BackColor = Color.FromArgb(16, 20, 28),
                    ForeColor = Color.WhiteSmoke,
                    Padding = new Padding(4)
                };

                var topBar = new Panel
                {
                    Dock = DockStyle.Top,
                    Height = 34,
                    BackColor = Color.FromArgb(24, 30, 42)
                };

                _dockedUrlBox = new TextBox
                {
                    Text = _videoUrl,
                    Location = new Point(6, 6),
                    Width = 210,
                    BackColor = Color.FromArgb(16, 20, 28),
                    ForeColor = Color.White,
                    BorderStyle = BorderStyle.FixedSingle
                };

                var btnConnect = new Button
                {
                    Text = "Ba\u011flan",
                    Location = new Point(222, 5),
                    Size = new Size(64, 24),
                    BackColor = Color.FromArgb(220, 38, 38),
                    ForeColor = Color.White,
                    FlatStyle = FlatStyle.Flat
                };
                btnConnect.Click += (s, e) =>
                {
                    _videoUrl = _dockedUrlBox.Text.Trim();
                    StartMjpegStream(_videoUrl);
                };

                var btnStop = new Button
                {
                    Text = "Durdur",
                    Location = new Point(290, 5),
                    Size = new Size(58, 24),
                    BackColor = Color.FromArgb(55, 65, 81),
                    ForeColor = Color.White,
                    FlatStyle = FlatStyle.Flat
                };
                btnStop.Click += (s, e) => StopMjpegStream();

                var btnPopout = new Button
                {
                    Text = "Ayr\u0131 Pencere",
                    Location = new Point(352, 5),
                    Size = new Size(88, 24),
                    BackColor = Color.FromArgb(37, 99, 235),
                    ForeColor = Color.White,
                    FlatStyle = FlatStyle.Flat
                };
                btnPopout.Click += (s, e) => OpenPopoutWindow();

                topBar.Controls.AddRange(new Control[] { _dockedUrlBox, btnConnect, btnStop, btnPopout });

                var bottomBar = new Panel
                {
                    Dock = DockStyle.Bottom,
                    Height = 68,
                    BackColor = Color.FromArgb(24, 30, 42)
                };

                _dockedTelemLabel = new Label
                {
                    Text = "Telemetri bekleniyor...",
                    Location = new Point(6, 4),
                    Size = new Size(440, 16),
                    ForeColor = Color.LightGreen,
                    Font = new Font("Consolas", 8.2f, FontStyle.Bold)
                };

                _dockedStatusLabel = new Label
                {
                    Text = "Kamera: Beklemede (Ba\u011flan'a bas\u0131n)",
                    Location = new Point(6, 20),
                    Size = new Size(440, 15),
                    ForeColor = Color.LightGray,
                    Font = new Font("Segoe UI", 8f)
                };

                var btnRed = new Button
                {
                    Text = "Y\u00fck 1 (Ch 9)",
                    Location = new Point(6, 38),
                    Size = new Size(125, 25),
                    BackColor = Color.FromArgb(220, 38, 38),
                    ForeColor = Color.White,
                    FlatStyle = FlatStyle.Flat
                };
                btnRed.Click += (s, e) => SendServo(RedPayloadChannel, PwmRelease);

                var btnBlue = new Button
                {
                    Text = "Y\u00fck 2 (Ch 10)",
                    Location = new Point(136, 38),
                    Size = new Size(125, 25),
                    BackColor = Color.FromArgb(37, 99, 235),
                    ForeColor = Color.White,
                    FlatStyle = FlatStyle.Flat
                };
                btnBlue.Click += (s, e) => SendServo(BluePayloadChannel, PwmRelease);

                var btnLock = new Button
                {
                    Text = "Kilitle",
                    Location = new Point(266, 38),
                    Size = new Size(76, 25),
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
                    _dockedTelemLabel, _dockedStatusLabel, btnRed, btnBlue, btnLock
                });

                _dockedVideoBox = new PictureBox
                {
                    Dock = DockStyle.Fill,
                    BackColor = Color.Black,
                    SizeMode = PictureBoxSizeMode.Zoom
                };

                _dockedTab.Controls.Add(_dockedVideoBox);
                _dockedTab.Controls.Add(topBar);
                _dockedTab.Controls.Add(bottomBar);

                tabControl.TabPages.Add(_dockedTab);
            }
            catch { }
        }

        public override bool Loop()
        {
            string summary = string.Format(
                "MOD: {0} | \u0130RT\u0130FA: {1:0.1} m | HIZ: {2:0.1} m/s | R: {3:+0.0;-0.0}\u00b0 P: {4:+0.0;-0.0}\u00b0",
                Host.cs.mode, Host.cs.alt, Host.cs.groundspeed, Host.cs.roll, Host.cs.pitch
            );

            if (_dockedTab != null && !_dockedTab.IsDisposed && _dockedTelemLabel != null)
            {
                try { _dockedTab.BeginInvoke((Action)(() => _dockedTelemLabel.Text = summary)); } catch { }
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
                if (_dockedUrlBox != null && !_dockedUrlBox.IsDisposed)
                    _dockedUrlBox.Text = _videoUrl;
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
            bool usedDocked = false;
            if (_dockedTab != null && !_dockedTab.IsDisposed && _dockedVideoBox != null)
            {
                var copyForDocked = new Bitmap(bmp);
                usedDocked = true;
                try
                {
                    _dockedTab.BeginInvoke((Action)(() =>
                    {
                        var old = _dockedVideoBox.Image;
                        _dockedVideoBox.Image = copyForDocked;
                        if (old != null) old.Dispose();
                    }));
                }
                catch
                {
                    copyForDocked.Dispose();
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

            if (usedDocked || bmp != null)
                bmp.Dispose();
        }

        private void SetCamStatus(string text)
        {
            string msg = "Kamera: " + text;
            if (_dockedTab != null && !_dockedTab.IsDisposed && _dockedStatusLabel != null)
            {
                try { _dockedTab.BeginInvoke((Action)(() => _dockedStatusLabel.Text = msg)); } catch { }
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
