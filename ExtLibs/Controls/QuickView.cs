using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Configuration;
using System.Drawing;
using System.Data;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using SkiaSharp;
using SkiaSharp.Views.Desktop;

namespace MissionPlanner.Controls
{
    public partial class QuickView : SkiaSharp.Views.Desktop.SKControl
    {
        [System.ComponentModel.Browsable(true)]
        public string desc
        {
            get { return _desc; } set { if (_desc == value) return; _desc = value; Invalidate(); }
        }

        double _number = -9999;

        [System.ComponentModel.Browsable(true)]
        public double number
        {
            get { return _number; }
            set
            {
                lock (this)
                {
                    if (_number.Equals(value))
                        return;
                    _number = value;
                    Invalidate();
                }
            }
        }

        string _numberformat = "0.00";
        private string _desc = "";
        private Color _numbercolor;

        [System.ComponentModel.Browsable(true)]
        public string numberformat
        {
            get
            {
                return _numberformat;
            }
            set
            {
                if (_numberformat.Equals(value))
                    return;
                _numberformat = value;
                this.Invalidate();
            }
        }

        [System.ComponentModel.Browsable(true)]
        public Color numberColor { get { return _numbercolor; } set { if (_numbercolor == value) return; _numbercolor = value; Invalidate(); } }

        //We use this property as a backup store for the numberColor, so it is possible to change numberColor temporary.
        public Color numberColorBackup { get; set; }

        public QuickView()
        {
            InitializeComponent();

            PaintSurface+= OnPaintSurface;
        }

        private static readonly Dictionary<string, string> TurkishDescMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "Altitude (m)", "\u0130rtifa (m)" },
            { "Altitude (ft)", "\u0130rtifa (ft)" },
            { "alt", "\u0130rtifa (m)" },
            { "GroundSpeed (m/s)", "Yer H\u0131z\u0131 (m/s)" },
            { "GroundSpeed (km/h)", "Yer H\u0131z\u0131 (km/sa)" },
            { "groundspeed", "Yer H\u0131z\u0131 (m/s)" },
            { "AirSpeed (m/s)", "Hava H\u0131z\u0131 (m/s)" },
            { "airspeed", "Hava H\u0131z\u0131 (m/s)" },
            { "Dist to WP (m)", "Hedefe Mesafe (m)" },
            { "Dist to WP (ft)", "Hedefe Mesafe (ft)" },
            { "wp_dist", "Hedefe Mesafe (m)" },
            { "Yaw (deg)", "Y\u00f6nelim (\u00b0)" },
            { "yaw", "Y\u00f6nelim (\u00b0)" },
            { "Vertical Speed (m/s)", "Dikey H\u0131z (m/s)" },
            { "verticalspeed", "Dikey H\u0131z (m/s)" },
            { "DistToMAV", "\u0130HA Mesafesi (m)" },
            { "DistToHome (m)", "Eve Mesafe (m)" },
            { "DistToHome", "Eve Mesafe (m)" },
            { "Roll (deg)", "Yat\u0131\u015f / Roll (\u00b0)" },
            { "Pitch (deg)", "Yunuslama (\u00b0)" },
            { "Battery Voltage (V)", "Batarya (V)" },
            { "Battery Remaining (%)", "Batarya (%)" },
            { "Sat Count", "Uydu Say\u0131s\u0131" },
            { "Time in Air (sec)", "U\u00e7u\u015f S\u00fcresi (sn)" },
            { "Ch3 Percent", "Gaz (%)" },
            { "GPS HDOP", "GPS HDOP" }
        };

        private static string GetDisplayDesc(string raw)
        {
            if (string.IsNullOrEmpty(raw))
                return "";
            if (TurkishDescMap.TryGetValue(raw.Trim(), out string tr))
                return tr;
            return raw;
        }

        private void OnPaintSurface(object sender, SKPaintSurfaceEventArgs e2)
        {
            var canvas = e2.Surface.Canvas;
            var e = new SkiaGraphics(e2.Surface);

            // Modern koyu arka plan ve yuvarlatılmış kart
            canvas.Clear(new SKColor(13, 18, 28));

            float pad = 4f;
            var cardRect = new SKRect(pad, pad, Math.Max(pad + 10, this.Width - pad), Math.Max(pad + 10, this.Height - pad));
            using (var rr = new SKRoundRect(cardRect, 9f, 9f))
            {
                using (var bgPaint = new SKPaint { Color = new SKColor(22, 30, 46), IsAntialias = true, Style = SKPaintStyle.Fill })
                    canvas.DrawRoundRect(rr, bgPaint);

                using (var borderPaint = new SKPaint { Color = new SKColor(42, 55, 78), IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 1f })
                    canvas.DrawRoundRect(rr, borderPaint);

                // Kart üstünde ilgili verinin renginde ince vurgu çizgisi
                var nc = this.numberColor.IsEmpty ? Color.FromArgb(220, 38, 38) : this.numberColor;
                using (var accentPaint = new SKPaint { Color = new SKColor(nc.R, nc.G, nc.B, 200), IsAntialias = true, Style = SKPaintStyle.Fill })
                {
                    canvas.Save();
                    canvas.ClipRoundRect(rr, antialias: true);
                    canvas.DrawRect(new SKRect(cardRect.Left, cardRect.Top, cardRect.Right, cardRect.Top + 3f), accentPaint);
                    canvas.Restore();
                }
            }

            string displayDesc = GetDisplayDesc(desc);
            int y = 0;
            {
                using (var captionFont = new Font("Segoe UI", Math.Max(8.2f, Math.Min(this.Font.Size, 9.5f)), FontStyle.Bold))
                using (var captionBrush = new SolidBrush(Color.FromArgb(165, 180, 200)))
                {
                    Size extent = e.MeasureString(displayDesc, captionFont).ToSize();
                    var mid = extent.Width / 2;
                    e.DrawString(displayDesc, captionFont, captionBrush, Math.Max(8, this.Width / 2 - mid), 11);
                    y = extent.Height + 14;
                }
            }
            //
            {
                var numb = number.ToString(numberformat);
                float availW = Math.Max(20f, this.Width - 22f);
                float availH = Math.Max(20f, this.Height - y - 10f);

                using (var probeFont = new Font(this.Font.FontFamily, (float)newSize, FontStyle.Bold))
                {
                    Size extent = e.MeasureString("0".PadLeft(numb.Length + 1, '0'), probeFont).ToSize();
                    float hRatio = availH / (float)Math.Max(1, extent.Height);
                    float wRatio = availW / (float)Math.Max(1, extent.Width);
                    float ratio = (hRatio < wRatio) ? hRatio : wRatio;

                    newSize = (newSize * ratio);
                    newSize -= newSize % 3;

                    if (newSize < 10 || newSize > 44)
                        newSize = Math.Max(10, Math.Min(newSize, 44));
                }

                using (var numFont = new Font(this.Font.FontFamily, (float)newSize, FontStyle.Bold))
                using (var numBrush = new SolidBrush(this.numberColor))
                {
                    Size extent = e.MeasureString(numb, numFont).ToSize();
                    e.DrawString(numb, numFont, numBrush, this.Width / 2 - extent.Width / 2, y + (availH / 2 - extent.Height / 2));
                }
            }
        }

        public override void Refresh()
        {
            if (this.Visible)
                base.Refresh();
        }

        protected override void WndProc(ref Message m) // seems to crash here on linux... so try ignore it
        {
            try
            {
                base.WndProc(ref m);
            }
            catch { }
        }

        protected override void OnInvalidated(InvalidateEventArgs e)
        {
            if (this.Visible && this.ThisReallyVisible())
                base.OnInvalidated(e);
        }

        float newSize = 8;

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            this.Invalidate();
        }
    }
}
