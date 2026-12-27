using System;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Collections.Generic;

class Artwork
{
    static Color ColorOf(string c)
    {
        return ColorTranslator.FromHtml("#" + c);
    }

    static void Box(Graphics g, string c, float x, float y, float w, float h)
    {
        using (var b = new SolidBrush(ColorOf(c)))
            g.FillRectangle(b, x, y, w, h);
    }

    static void Text(Graphics g, string s, string c, float sz, float x, float y)
    {
        using (var b = new SolidBrush(ColorOf(c)))
        using (var f = new Font("Consolas", sz, FontStyle.Bold, GraphicsUnit.Pixel))
        using (var sf = new StringFormat
        {
            Alignment = StringAlignment.Center,
            LineAlignment = StringAlignment.Center
        }

        )
            g.DrawString(s, f, b, x, y, sf);
    }

    static void Round(Graphics g, string c, float x, float y, float w, float h, float r)
    {
        using (var p = new GraphicsPath())
        using (var b = new SolidBrush(ColorOf(c)))
        {
            p.AddArc(x, y, r * 2, r * 2, 180, 90);
            p.AddArc(x + w - r * 2, y, r * 2, r * 2, 270, 90);
            p.AddArc(x + w - r * 2, y + h - r * 2, r * 2, r * 2, 0, 90);
            p.AddArc(x, y + h - r * 2, r * 2, r * 2, 90, 90);
            p.CloseFigure();
            g.FillPath(b, p);
        }
    }

    static void Circle(Graphics g, string c, float x, float y, float r)
    {
        using (var b = new SolidBrush(ColorOf(c)))
            g.FillEllipse(b, x - r, y - r, 2 * r, 2 * r);
    }

    static void Pad(Graphics g, string c, float x, float y, float dim)
    {
        Box(g, c, x - dim / 2, y - dim / 6, dim, dim / 3);
        Box(g, c, x - dim / 6, y - dim / 2, dim / 3, dim);
    }

    static Bitmap Logo(int size)
    {
        var bmp = new Bitmap(size, size);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.ScaleTransform(size / 128f, size / 128f);
            Round(g, "1C2728", 2, 2, 124, 124, 26);
            Round(g, "9FDBC1", 12, 20, 104, 88, 13);
            Round(g, "203331", 19, 36, 90, 65, 7);
            Pad(g, "ACE3C6", 47, 68, 39);
            Circle(g, "EDC792", 88, 59, 7);
            Circle(g, "9BD8CA", 79, 78, 7);
        }

        return bmp;
    }

    static void Main()
    {
        var chunks = new List<byte[]>();
        int[] sizes =
        {
            16,
            24,
            32,
            48,
            64,
            128,
            256
        };
        foreach (int s in sizes)
            using (var bmp = Logo(s))
            using (var ms = new MemoryStream())
            {
                bmp.Save(ms, ImageFormat.Png);
                chunks.Add(ms.ToArray());
                if (s == 256)
                    bmp.Save("mark.png", ImageFormat.Png);
            }

        using (var bw = new BinaryWriter(File.Create("GoPanel.ico")))
        {
            bw.Write((ushort)0);
            bw.Write((ushort)1);
            bw.Write((ushort)sizes.Length);
            int offset = 6 + 16 * sizes.Length;
            for (int i = 0; i < sizes.Length; i++)
            {
                bw.Write((byte)sizes[i]);
                bw.Write((byte)sizes[i]);
                bw.Write((ushort)0);
                bw.Write((ushort)1);
                bw.Write((ushort)32);
                bw.Write(chunks[i].Length);
                bw.Write(offset);
                offset += chunks[i].Length;
            }

            foreach (byte[] data in chunks)
                bw.Write(data);
        }

        using (var art = new Bitmap(656, 1256))
        using (var g = Graphics.FromImage(art))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            using (var grad = new LinearGradientBrush(new Point(0, 0), new Point(0, 1256), ColorOf("192626"), ColorOf("112021")))
                g.FillRectangle(grad, 0, 0, 656, 1256);
            for (int y = 8; y < 1256; y += 24)
                for (int x = 8; x < 656; x += 24)
                    Circle(g, "2E4140", x, y, 1.6f);
            using (var p = new Pen(ColorOf("36514D"), 2))
            {
                g.DrawRectangle(p, 34, 34, 588, 1188);
                g.DrawRectangle(p, 43, 43, 570, 1170);
                for (int i = 0; i < 5; i++)
                    g.DrawEllipse(p, 328 - 158 - i * 53, 634 - 158 - i * 53, 316 + i * 106, 316 + i * 106);
            }

            Text(g, "GO PANEL", "B0E2C8", 90, 328, 175);
            Text(g, "LEGION GO S", "9FAFA8", 32, 328, 249);
            Round(g, "152324", 73, 540, 510, 230, 52);
            Round(g, "92CDB7", 71, 518, 514, 230, 52);
            Round(g, "263B3A", 76, 523, 504, 220, 48);
            Round(g, "111A1B", 155, 532, 346, 202, 9);
            Box(g, "223232", 166, 543, 324, 180);
            Box(g, "8FC4AD", 177, 556, 302, 18);
            for (int i = 0; i < 5; i++)
            {
                int y = 594 + 23 * i;
                if (i == 1)
                    Box(g, "A9DEC5", 181, y - 5, 186, 19);
                Box(g, i == 1 ? "263736" : "BACAC1", 189, y, (i * 17) % 62 + 64, 8);
                Box(g, i == 1 ? "263736" : "78AE9C", 327, y, 30, 8);
            }

            Box(g, "4A6C60", 377, 588, 2, 120);
            Box(g, "EBC993", 391, 594, 76, 10);
            for (int i = 0; i < 3; i++)
                Box(g, "799489", 391, 619 + 16 * i, 70 - 10 * i, 6);
            Circle(g, "10201F", 116, 586, 26);
            Circle(g, "52726A", 116, 586, 19);
            Pad(g, "8EBDAF", 116, 671, 45);
            Circle(g, "10201F", 540, 671, 26);
            Circle(g, "52726A", 540, 671, 19);
            Circle(g, "94D1BA", 522, 586, 8);
            Circle(g, "B3DAC8", 540, 568, 8);
            Circle(g, "D5C0AB", 558, 586, 8);
            Circle(g, "F5CE96", 540, 604, 8);
            Text(g, "WINDOWS   /   x64", "90B4A9", 29, 328, 1058);
            Text(g, "VERSION  2.7", "DADACF", 34, 328, 1116);
            art.Save("side.png", ImageFormat.Png);
        }
    }
}

