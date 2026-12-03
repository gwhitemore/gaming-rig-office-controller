using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Xml;

namespace GamingRigController
{
    public class PcRgbInfo
    {
        public string SourceName { get; set; }
        public string ColorHex { get; set; }
        public int R { get; set; }
        public int G { get; set; }
        public int B { get; set; }
        public int Hue { get; set; }
        public int Sat { get; set; }
        public int Bri { get; set; }

        public PcRgbInfo()
        {
            SourceName = "Custom";
            ColorHex = "#00F0FF";
            R = 0;
            G = 240;
            B = 255;
            Hue = 184;
            Sat = 100;
            Bri = 100;
        }
    }

    public static class PcRgbManager
    {
        private const string GigabyteProfilePath = @"C:\Program Files\GIGABYTE\Control Center\RGBMotherboard\Profile-0.xml";
        private const string GigabyteMemProfilePath = @"C:\Program Files\GIGABYTE\Control Center\RGBMemory\Profile-0.xml";
        private const string AsusAuraProfilePath = @"C:\Program Files (x86)\LightingService\LastProfile.xml";
        private const string SteamLibraryCacheDir = @"C:\Program Files (x86)\Steam\appcache\librarycache";

        public static List<PcRgbInfo> ReadPcRgbProfiles()
        {
            List<PcRgbInfo> list = new List<PcRgbInfo>();

            PcRgbInfo gcc = TryReadGigabyteGcc();
            if (gcc != null)
            {
                list.Add(gcc);
            }

            PcRgbInfo aura = TryReadAsusAura();
            if (aura != null)
            {
                list.Add(aura);
            }

            return list;
        }

        private static PcRgbInfo TryReadGigabyteGcc()
        {
            try
            {
                string path = File.Exists(GigabyteProfilePath) ? GigabyteProfilePath : GigabyteMemProfilePath;
                if (!File.Exists(path))
                {
                    return null;
                }

                XmlDocument doc = new XmlDocument();
                doc.Load(path);

                XmlNode colorNode = doc.SelectSingleNode("//ledColor0") ?? doc.SelectSingleNode("//LedColor0");
                if (colorNode == null || string.IsNullOrEmpty(colorNode.InnerText))
                {
                    return null;
                }

                uint raw;
                if (!uint.TryParse(colorNode.InnerText.Trim(), out raw))
                {
                    return null;
                }

                int r = (int)((raw >> 16) & 0xFFu);
                int g = (int)((raw >> 8) & 0xFFu);
                int b = (int)(raw & 0xFFu);

                int bri = 100;
                XmlNode briNode = doc.SelectSingleNode("//briLv") ?? doc.SelectSingleNode("//BrightnessLv");
                int briLv;
                if (briNode != null && int.TryParse(briNode.InnerText.Trim(), out briLv) && briLv > 0)
                {
                    bri = Math.Min(100, Math.Max(10, briLv * 11));
                }

                return FromRgb("Gigabyte GCC", r, g, b, bri);
            }
            catch
            {
                return null;
            }
        }

        private static PcRgbInfo TryReadAsusAura()
        {
            try
            {
                if (!File.Exists(AsusAuraProfilePath))
                {
                    return null;
                }

                XmlDocument doc = new XmlDocument();
                doc.Load(AsusAuraProfilePath);

                XmlNode colorNode = doc.SelectSingleNode("//device[@key='Group']//led/color")
                    ?? doc.SelectSingleNode("//led/color");
                if (colorNode == null || string.IsNullOrEmpty(colorNode.InnerText))
                {
                    return null;
                }

                uint raw;
                if (!uint.TryParse(colorNode.InnerText.Trim(), out raw))
                {
                    return null;
                }

                // ASUS Aura stores color as BGR (0x00BBGGRR)
                int r = (int)(raw & 0xFFu);
                int g = (int)((raw >> 8) & 0xFFu);
                int b = (int)((raw >> 16) & 0xFFu);

                return FromRgb("ASUS Aura", r, g, b, 100);
            }
            catch
            {
                return null;
            }
        }

        public static PcRgbInfo FromRgb(string sourceName, int r, int g, int b, int briOverride)
        {
            PcRgbInfo info = new PcRgbInfo();
            info.SourceName = string.IsNullOrEmpty(sourceName) ? "Custom" : sourceName;
            info.R = Math.Max(0, Math.Min(255, r));
            info.G = Math.Max(0, Math.Min(255, g));
            info.B = Math.Max(0, Math.Min(255, b));
            info.ColorHex = FormatHex(info.R, info.G, info.B);

            int h, s, v;
            RgbToHsv(info.R, info.G, info.B, out h, out s, out v);
            info.Hue = h;
            info.Sat = s;
            info.Bri = briOverride > 0 ? Math.Min(100, briOverride) : v;
            return info;
        }

        public static bool TryParseHexColor(string hex, out int r, out int g, out int b)
        {
            r = 0;
            g = 240;
            b = 255;
            if (string.IsNullOrEmpty(hex))
            {
                return false;
            }
            try
            {
                Color c = ColorTranslator.FromHtml(hex.Trim());
                r = c.R;
                g = c.G;
                b = c.B;
                return true;
            }
            catch
            {
                return false;
            }
        }

        public static string FormatHex(int r, int g, int b)
        {
            return string.Format("#{0:X2}{1:X2}{2:X2}",
                Math.Max(0, Math.Min(255, r)),
                Math.Max(0, Math.Min(255, g)),
                Math.Max(0, Math.Min(255, b)));
        }

        public static void RgbToHsv(int r, int g, int b, out int hue360, out int sat100, out int val100)
        {
            double rf = r / 255.0;
            double gf = g / 255.0;
            double bf = b / 255.0;

            double max = Math.Max(rf, Math.Max(gf, bf));
            double min = Math.Min(rf, Math.Min(gf, bf));
            double delta = max - min;

            double h = 0.0;
            if (delta > 0.00001)
            {
                if (Math.Abs(max - rf) < 0.00001)
                {
                    h = 60.0 * (((gf - bf) / delta) % 6.0);
                }
                else if (Math.Abs(max - gf) < 0.00001)
                {
                    h = 60.0 * (((bf - rf) / delta) + 2.0);
                }
                else
                {
                    h = 60.0 * (((rf - gf) / delta) + 4.0);
                }
            }

            if (h < 0.0)
            {
                h += 360.0;
            }

            double s = max <= 0.00001 ? 0.0 : (delta / max);

            hue360 = (int)Math.Round(h) % 360;
            sat100 = Math.Max(0, Math.Min(100, (int)Math.Round(s * 100.0)));
            val100 = Math.Max(0, Math.Min(100, (int)Math.Round(max * 100.0)));
        }

        public static string ResolveGameArtworkPath(DeckButtonConfig btn)
        {
            if (btn == null)
            {
                return "";
            }

            if (!string.IsNullOrEmpty(btn.ImagePath) && File.Exists(btn.ImagePath))
            {
                return btn.ImagePath;
            }

            string cmd = (btn.Command ?? "").Trim();
            string appId = ExtractSteamAppId(cmd);
            if (string.IsNullOrEmpty(appId))
            {
                return "";
            }

            try
            {
                string appDir = Path.Combine(SteamLibraryCacheDir, appId);
                if (!Directory.Exists(appDir))
                {
                    return "";
                }

                string[] headers = Directory.GetFiles(appDir, "library_header.jpg", SearchOption.AllDirectories);
                if (headers != null && headers.Length > 0)
                {
                    return headers[0];
                }

                string[] capsules = Directory.GetFiles(appDir, "library_capsule.jpg", SearchOption.AllDirectories);
                if (capsules != null && capsules.Length > 0)
                {
                    return capsules[0];
                }

                string[] anyJpg = Directory.GetFiles(appDir, "*.jpg", SearchOption.AllDirectories);
                if (anyJpg != null && anyJpg.Length > 0)
                {
                    return anyJpg[0];
                }
            }
            catch
            {
            }

            return "";
        }

        private static string ExtractSteamAppId(string command)
        {
            if (string.IsNullOrEmpty(command))
            {
                return "";
            }
            string lower = command.ToLowerInvariant();
            string marker = "steam://rungameid/";
            int idx = lower.IndexOf(marker, StringComparison.Ordinal);
            if (idx < 0)
            {
                return "";
            }
            string rest = command.Substring(idx + marker.Length).Trim();
            int slash = rest.IndexOf('/');
            if (slash >= 0)
            {
                rest = rest.Substring(0, slash);
            }
            long idVal;
            if (long.TryParse(rest, out idVal) && idVal > 0)
            {
                return idVal.ToString();
            }
            return "";
        }

        public static Bitmap RenderGameButtonBackground(string imagePath, int width, int height, string label, Color borderColor)
        {
            if (string.IsNullOrEmpty(imagePath) || !File.Exists(imagePath) || width <= 4 || height <= 4)
            {
                return null;
            }

            try
            {
                byte[] imgBytes = File.ReadAllBytes(imagePath);
                using (MemoryStream ms = new MemoryStream(imgBytes))
                using (Image src = Image.FromStream(ms))
                {
                    Bitmap bmp = new Bitmap(width, height, PixelFormat.Format32bppArgb);
                    using (Graphics g = Graphics.FromImage(bmp))
                    {
                        g.SmoothingMode = SmoothingMode.AntiAlias;
                        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        g.PixelOffsetMode = PixelOffsetMode.HighQuality;

                        float scale = Math.Max((float)width / (float)src.Width, (float)height / (float)src.Height);
                        float drawW = src.Width * scale;
                        float drawH = src.Height * scale;
                        float drawX = (width - drawW) / 2.0f;
                        float drawY = (height - drawH) / 2.0f;

                        g.DrawImage(src, drawX, drawY, drawW, drawH);

                        // Dark gradient along bottom edge so game title stays readable over bright artwork
                        int gradTop = Math.Max(0, height - 30);
                        Rectangle gradRect = new Rectangle(0, gradTop, width, height - gradTop);
                        using (LinearGradientBrush brush = new LinearGradientBrush(
                            gradRect,
                            Color.FromArgb(15, 10, 14, 20),
                            Color.FromArgb(240, 10, 14, 20),
                            LinearGradientMode.Vertical))
                        {
                            g.FillRectangle(brush, gradRect);
                        }

                        if (!string.IsNullOrEmpty(label))
                        {
                            using (Font f = new Font("Segoe UI", 8.2f, FontStyle.Bold))
                            using (StringFormat sf = new StringFormat())
                            {
                                sf.Alignment = StringAlignment.Center;
                                sf.LineAlignment = StringAlignment.Far;
                                sf.Trimming = StringTrimming.EllipsisCharacter;

                                RectangleF shadowRect = new RectangleF(4, 2, width - 8, height - 4);
                                RectangleF textRect = new RectangleF(3, 1, width - 8, height - 5);

                                using (Brush shadowBrush = new SolidBrush(Color.FromArgb(220, 0, 0, 0)))
                                using (Brush textBrush = new SolidBrush(Color.White))
                                {
                                    g.DrawString(label, f, shadowBrush, shadowRect, sf);
                                    g.DrawString(label, f, textBrush, textRect, sf);
                                }
                            }
                        }

                        using (Pen borderPen = new Pen(Color.FromArgb(160, borderColor), 1.5f))
                        {
                            g.DrawRectangle(borderPen, 0.5f, 0.5f, width - 1.5f, height - 1.5f);
                        }
                    }
                    return bmp;
                }
            }
            catch
            {
                return null;
            }
        }
    }
}
