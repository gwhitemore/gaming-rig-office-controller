$ErrorActionPreference = "Stop"

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$srcDir = Join-Path $root "src"
if (-not (Test-Path $srcDir)) {
    New-Item -ItemType Directory -Path $srcDir -Force | Out-Null
}

Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @"
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Runtime.InteropServices;

public static class RigIconFactory
{
    public static void GenerateAll(string srcDir)
    {
        BuildMultiIcon(Path.Combine(srcDir, "rig_main.ico"), DrawRigMain);
        BuildMultiIcon(Path.Combine(srcDir, "deck_main.ico"), DrawDeckMain);
        BuildMultiIcon(Path.Combine(srcDir, "deck_f1.ico"), DrawDeckF1);
    }

    private delegate void RenderAction(Graphics g, int size);

    private static void BuildMultiIcon(string outputPath, RenderAction drawer)
    {
        int[] sizes = new int[] { 16, 32, 48, 256 };
        List<byte[]> payloads = new List<byte[]>();

        foreach (int sz in sizes)
        {
            using (Bitmap bmp = new Bitmap(sz, sz, PixelFormat.Format32bppArgb))
            {
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                    g.Clear(Color.Transparent);

                    float scale = sz / 256f;
                    g.ScaleTransform(scale, scale);
                    drawer(g, sz);
                }

                if (sz >= 256)
                {
                    using (MemoryStream pngStream = new MemoryStream())
                    {
                        bmp.Save(pngStream, ImageFormat.Png);
                        payloads.Add(pngStream.ToArray());
                    }
                }
                else
                {
                    payloads.Add(EncodeArgbDibFrame(bmp));
                }
            }
        }

        using (FileStream fs = new FileStream(outputPath, FileMode.Create, FileAccess.Write))
        using (BinaryWriter bw = new BinaryWriter(fs))
        {
            // ICONDIR
            bw.Write((ushort)0);
            bw.Write((ushort)1);
            bw.Write((ushort)sizes.Length);

            int offset = 6 + (16 * sizes.Length);
            for (int i = 0; i < sizes.Length; i++)
            {
                int sz = sizes[i];
                byte dim = sz >= 256 ? (byte)0 : (byte)sz;
                byte[] data = payloads[i];

                bw.Write(dim);              // bWidth
                bw.Write(dim);              // bHeight
                bw.Write((byte)0);          // bColorCount
                bw.Write((byte)0);          // bReserved
                bw.Write((ushort)1);        // wPlanes
                bw.Write((ushort)32);       // wBitCount
                bw.Write((uint)data.Length);
                bw.Write((uint)offset);

                offset += data.Length;
            }

            for (int i = 0; i < payloads.Count; i++)
            {
                bw.Write(payloads[i]);
            }
        }
    }

    private static byte[] EncodeArgbDibFrame(Bitmap bmp)
    {
        int w = bmp.Width;
        int h = bmp.Height;
        BitmapData bd = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        byte[] srcPixels = new byte[w * h * 4];
        try
        {
            for (int y = 0; y < h; y++)
            {
                IntPtr rowPtr = new IntPtr(bd.Scan0.ToInt64() + (y * bd.Stride));
                Marshal.Copy(rowPtr, srcPixels, y * w * 4, w * 4);
            }
        }
        finally
        {
            bmp.UnlockBits(bd);
        }

        int xorStride = w * 4;
        int xorBytes = xorStride * h;
        int andStride = ((w + 31) / 32) * 4;
        int andBytes = andStride * h;

        byte[] frame = new byte[40 + xorBytes + andBytes];
        using (MemoryStream ms = new MemoryStream(frame))
        using (BinaryWriter bw = new BinaryWriter(ms))
        {
            // BITMAPINFOHEADER
            bw.Write((uint)40);             // biSize
            bw.Write(w);                    // biWidth
            bw.Write(h * 2);                // biHeight (XOR + AND)
            bw.Write((ushort)1);            // biPlanes
            bw.Write((ushort)32);           // biBitCount
            bw.Write((uint)0);              // biCompression (BI_RGB)
            bw.Write((uint)(xorBytes + andBytes));
            bw.Write(0);
            bw.Write(0);
            bw.Write((uint)0);
            bw.Write((uint)0);

            // Bottom-up XOR pixel rows + bottom-up 1-bpp AND mask
            byte[] andMask = new byte[andBytes];
            for (int y = 0; y < h; y++)
            {
                int srcRow = h - 1 - y;
                int srcRowOffset = srcRow * xorStride;
                bw.Write(srcPixels, srcRowOffset, xorStride);

                int andRowOffset = y * andStride;
                for (int x = 0; x < w; x++)
                {
                    byte alpha = srcPixels[srcRowOffset + (x * 4) + 3];
                    if (alpha < 128)
                    {
                        andMask[andRowOffset + (x >> 3)] |= (byte)(0x80 >> (x & 7));
                    }
                }
            }
            bw.Write(andMask);
        }
        return frame;
    }

    private static GraphicsPath CreateRoundedRect(float x, float y, float w, float h, float r)
    {
        GraphicsPath path = new GraphicsPath();
        float d = r * 2f;
        path.AddArc(x, y, d, d, 180f, 90f);
        path.AddArc(x + w - d, y, d, d, 270f, 90f);
        path.AddArc(x + w - d, y + h - d, d, d, 0f, 90f);
        path.AddArc(x, y + h - d, d, d, 90f, 90f);
        path.CloseFigure();
        return path;
    }

    private static void DrawTileBase(Graphics g, Color topBg, Color bottomBg, Color borderColor, float rimWidth)
    {
        using (GraphicsPath outer = CreateRoundedRect(10f, 10f, 236f, 236f, 48f))
        {
            // Subtle soft neon outer halo
            using (Pen haloPen = new Pen(Color.FromArgb(46, borderColor), rimWidth * 2.1f))
            {
                haloPen.LineJoin = LineJoin.Round;
                g.DrawPath(haloPen, outer);
            }

            using (LinearGradientBrush bgBrush = new LinearGradientBrush(
                new PointF(128f, 10f), new PointF(128f, 246f), topBg, bottomBg))
            {
                g.FillPath(bgBrush, outer);
            }

            // Inner glossy top dome sheen
            GraphicsState st = g.Save();
            g.SetClip(outer);
            using (LinearGradientBrush sheen = new LinearGradientBrush(
                new PointF(128f, 10f), new PointF(128f, 128f),
                Color.FromArgb(32, 255, 255, 255), Color.FromArgb(0, 255, 255, 255)))
            {
                g.FillRectangle(sheen, 10f, 10f, 236f, 118f);
            }
            g.Restore(st);

            using (Pen borderPen = new Pen(borderColor, rimWidth))
            {
                borderPen.LineJoin = LineJoin.Round;
                g.DrawPath(borderPen, outer);
            }
        }
    }

    private static void DrawRigMain(Graphics g, int size)
    {
        Color cyan = Color.FromArgb(0, 240, 255);
        Color red = Color.FromArgb(255, 34, 0);
        Color slateBorder = Color.FromArgb(62, 78, 98);
        float scaleBoost = size <= 20 ? 1.45f : 1.0f;

        using (GraphicsPath outer = CreateRoundedRect(10f, 10f, 236f, 236f, 48f))
        {
            using (LinearGradientBrush bgBrush = new LinearGradientBrush(
                new PointF(128f, 10f), new PointF(128f, 246f),
                Color.FromArgb(23, 33, 47), Color.FromArgb(9, 13, 19)))
            {
                g.FillPath(bgBrush, outer);
            }

            // Dual-accent diagonal split border glow
            GraphicsState st = g.Save();
            g.SetClip(outer);
            using (LinearGradientBrush sheen = new LinearGradientBrush(
                new PointF(128f, 10f), new PointF(128f, 110f),
                Color.FromArgb(26, 255, 255, 255), Color.FromArgb(0, 255, 255, 255)))
            {
                g.FillRectangle(sheen, 10f, 10f, 236f, 100f);
            }
            g.Restore(st);

            using (Pen rimPen = new Pen(slateBorder, 6f * scaleBoost))
            {
                g.DrawPath(rimPen, outer);
            }
        }

        // Outer telemetry gauge ring: Cyan (Desk/Main) on left, Red (F1 Sim) on right
        RectangleF ringRect = new RectangleF(40f, 48f, 176f, 176f);
        float arcWidth = 14f * scaleBoost;

        using (Pen cyanGlow = new Pen(Color.FromArgb(65, cyan), arcWidth * 2.1f))
        using (Pen cyanPen = new Pen(cyan, arcWidth))
        {
            cyanGlow.StartCap = LineCap.Round;
            cyanGlow.EndCap = LineCap.Round;
            cyanPen.StartCap = LineCap.Round;
            cyanPen.EndCap = LineCap.Round;
            g.DrawArc(cyanGlow, ringRect, 118f, 140f);
            g.DrawArc(cyanPen, ringRect, 118f, 140f);
        }

        using (Pen redGlow = new Pen(Color.FromArgb(75, red), arcWidth * 2.1f))
        using (Pen redPen = new Pen(red, arcWidth))
        {
            redGlow.StartCap = LineCap.Round;
            redGlow.EndCap = LineCap.Round;
            redPen.StartCap = LineCap.Round;
            redPen.EndCap = LineCap.Round;
            g.DrawArc(redGlow, ringRect, 282f, 140f);
            g.DrawArc(redPen, ringRect, 282f, 140f);
        }

        // Top F1 telemetry shift LED bar (shown cleanly on 24px+ icons)
        if (size >= 24)
        {
            Color[] leds = new Color[]
            {
                Color.FromArgb(0, 240, 255),
                Color.FromArgb(0, 224, 130),
                Color.FromArgb(255, 210, 0),
                Color.FromArgb(255, 110, 0),
                Color.FromArgb(255, 34, 0)
            };
            for (int i = 0; i < leds.Length; i++)
            {
                float lx = 74f + (i * 27f);
                float ly = 32f;
                using (Brush glow = new SolidBrush(Color.FromArgb(80, leds[i])))
                {
                    g.FillEllipse(glow, lx - 9f, ly - 9f, 18f, 18f);
                }
                using (Brush core = new SolidBrush(leds[i]))
                {
                    g.FillEllipse(core, lx - 5.5f, ly - 5.5f, 11f, 11f);
                }
            }
        }

        // Formula steering wheel cross-bar & grips inside telemetry ring
        float cx = 128f;
        float cy = 136f;
        using (GraphicsPath wheel = CreateRoundedRect(62f, 115f, 132f, 42f, 20f))
        {
            using (LinearGradientBrush metal = new LinearGradientBrush(
                new PointF(cx, 115f), new PointF(cx, 157f),
                Color.FromArgb(245, 248, 252), Color.FromArgb(165, 180, 198)))
            {
                g.FillPath(metal, wheel);
            }
            using (Pen rim = new Pen(Color.FromArgb(18, 24, 34), 4f))
            {
                g.DrawPath(rim, wheel);
            }
        }

        // Left & right wheel vertical grip cutouts
        using (Brush gripBrush = new SolidBrush(Color.FromArgb(22, 30, 42)))
        {
            g.FillEllipse(gripBrush, 68f, 102f, 24f, 68f);
            g.FillEllipse(gripBrush, 164f, 102f, 24f, 68f);
        }
        using (Pen gripBorder = new Pen(Color.FromArgb(230, 238, 248), 5f * scaleBoost))
        {
            g.DrawArc(gripBorder, 68f, 102f, 24f, 68f, 95f, 170f);
            g.DrawArc(gripBorder, 164f, 102f, 24f, 68f, 275f, 170f);
        }

        // Glowing central control hub
        using (Brush hubBg = new SolidBrush(Color.FromArgb(12, 17, 25)))
        {
            g.FillEllipse(hubBg, cx - 24f, cy - 24f, 48f, 48f);
        }
        using (LinearGradientBrush hubRing = new LinearGradientBrush(
            new PointF(cx - 20f, cy), new PointF(cx + 20f, cy), cyan, red))
        using (Pen hubPen = new Pen(hubRing, 6f * scaleBoost))
        {
            g.DrawEllipse(hubPen, cx - 18f, cy - 18f, 36f, 36f);
        }
        using (Brush centerDot = new SolidBrush(Color.White))
        {
            g.FillEllipse(centerDot, cx - 7f, cy - 7f, 14f, 14f);
        }
    }

    private static void DrawDeckMain(Graphics g, int size)
    {
        Color cyan = Color.FromArgb(0, 240, 255);
        float scaleBoost = size <= 20 ? 1.55f : 1.0f;

        DrawTileBase(
            g,
            Color.FromArgb(15, 31, 48),
            Color.FromArgb(7, 13, 22),
            cyan,
            9f * scaleBoost);

        // Ultrawide desk monitor position (center slightly higher when DESK badge is present)
        float monY = size >= 32 ? 56f : 72f;
        float monH = size >= 32 ? 84f : 94f;
        using (GraphicsPath screenOuter = CreateRoundedRect(38f, monY, 180f, monH, 16f))
        {
            using (LinearGradientBrush scrGlow = new LinearGradientBrush(
                new PointF(128f, monY), new PointF(128f, monY + monH),
                Color.FromArgb(40, 175, 225), Color.FromArgb(10, 62, 92)))
            {
                g.FillPath(scrGlow, screenOuter);
            }

            // Inner cyan telemetry wave accent inside monitor
            using (Pen wavePen = new Pen(Color.FromArgb(170, cyan), 6f * scaleBoost))
            {
                wavePen.StartCap = LineCap.Round;
                wavePen.EndCap = LineCap.Round;
                g.DrawLine(wavePen, 64f, monY + (monH * 0.56f), 104f, monY + (monH * 0.56f));
                g.DrawLine(wavePen, 116f, monY + (monH * 0.36f), 192f, monY + (monH * 0.36f));
            }

            using (Pen bezel = new Pen(Color.FromArgb(228, 250, 255), 8f * scaleBoost))
            {
                g.DrawPath(bezel, screenOuter);
            }
        }

        // Monitor stand neck & base
        float neckTop = monY + monH;
        using (Brush standBrush = new SolidBrush(Color.FromArgb(0, 220, 245)))
        {
            g.FillRectangle(standBrush, 118f, neckTop, 20f, 20f);
            using (GraphicsPath baseFoot = CreateRoundedRect(88f, neckTop + 16f, 80f, 10f, 5f))
            {
                g.FillPath(standBrush, baseFoot);
            }
        }

        // DESK badge on 32px+ sizes
        if (size >= 32)
        {
            using (GraphicsPath pill = CreateRoundedRect(54f, 188f, 148f, 40f, 14f))
            {
                using (Brush pillBg = new SolidBrush(Color.FromArgb(215, 0, 195, 225)))
                {
                    g.FillPath(pillBg, pill);
                }
                using (Font f = new Font("Segoe UI", 27f, FontStyle.Bold, GraphicsUnit.Pixel))
                using (StringFormat sf = new StringFormat())
                using (Brush txtBrush = new SolidBrush(Color.FromArgb(7, 14, 22)))
                {
                    sf.Alignment = StringAlignment.Center;
                    sf.LineAlignment = StringAlignment.Center;
                    g.DrawString("DESK", f, txtBrush, new RectangleF(54f, 189f, 148f, 40f), sf);
                }
            }
        }
    }

    private static void DrawDeckF1(Graphics g, int size)
    {
        Color red = Color.FromArgb(255, 34, 0);
        float scaleBoost = size <= 20 ? 1.55f : 1.0f;

        DrawTileBase(
            g,
            Color.FromArgb(44, 15, 19),
            Color.FromArgb(14, 6, 8),
            red,
            9f * scaleBoost);

        // Top F1 start-light gantry dots (5 red lights)
        if (size >= 32)
        {
            for (int i = 0; i < 5; i++)
            {
                float lx = 66f + (i * 31f);
                float ly = 44f;
                using (Brush glow = new SolidBrush(Color.FromArgb(90, red)))
                {
                    g.FillEllipse(glow, lx - 10f, ly - 10f, 20f, 20f);
                }
                using (Brush core = new SolidBrush(i >= 3 ? Color.White : red))
                {
                    g.FillEllipse(core, lx - 6f, ly - 6f, 12f, 12f);
                }
            }
        }

        // Bold italic "F1" racing monogram
        float textTop = size >= 32 ? 64f : 56f;
        float fontSize = size >= 32 ? 104f : 116f;
        using (Font f = new Font("Segoe UI", fontSize, FontStyle.Bold | FontStyle.Italic, GraphicsUnit.Pixel))
        using (StringFormat sf = new StringFormat())
        {
            sf.Alignment = StringAlignment.Center;
            sf.LineAlignment = StringAlignment.Center;
            RectangleF rect = new RectangleF(24f, textTop, 208f, 114f);

            using (Brush shadow = new SolidBrush(Color.FromArgb(180, red)))
            {
                g.DrawString("F1", f, shadow, new RectangleF(29f, textTop + 4f, 208f, 114f), sf);
            }
            using (Brush mainTxt = new SolidBrush(Color.White))
            {
                g.DrawString("F1", f, mainTxt, rect, sf);
            }
        }

        // Sleek racing speed stripe / telemetry bar beneath "F1"
        using (GraphicsPath bar = CreateRoundedRect(46f, 190f, 164f, 24f, 12f))
        {
            using (LinearGradientBrush barGrad = new LinearGradientBrush(
                new PointF(46f, 190f), new PointF(210f, 190f),
                red, Color.FromArgb(255, 130, 0)))
            {
                g.FillPath(barGrad, bar);
            }
        }
    }
}
"@

[RigIconFactory]::GenerateAll($srcDir)
Write-Host "Generated icons in $srcDir :"
Get-ChildItem (Join-Path $srcDir "*.ico") | ForEach-Object {
    Write-Host ("  {0} ({1} bytes)" -f $_.Name, $_.Length)
}
