using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Collections.Generic;

class GenIcon
{
    static void Main(string[] args)
    {
        string outPath = args.Length > 0 ? args[0] : "ResSwitch.ico";
        int[] sizes = new int[] { 16, 20, 24, 32, 40, 48, 64, 128 };
        List<byte[]> images = new List<byte[]>();
        foreach (int s in sizes) images.Add(MakeDib(s));

        using (FileStream fs = new FileStream(outPath, FileMode.Create))
        using (BinaryWriter w = new BinaryWriter(fs))
        {
            w.Write((ushort)0); w.Write((ushort)1); w.Write((ushort)sizes.Length);
            int offset = 6 + 16 * sizes.Length;
            for (int i = 0; i < sizes.Length; i++)
            {
                int s = sizes[i];
                w.Write((byte)(s >= 256 ? 0 : s));
                w.Write((byte)(s >= 256 ? 0 : s));
                w.Write((byte)0); w.Write((byte)0);
                w.Write((ushort)1); w.Write((ushort)32);
                w.Write(images[i].Length);
                w.Write(offset);
                offset += images[i].Length;
            }
            foreach (byte[] img in images) w.Write(img);
        }
        Console.WriteLine("written " + outPath);
    }

    static byte[] MakeDib(int s)
    {
        using (Bitmap bmp = new Bitmap(s, s, PixelFormat.Format32bppArgb))
        {
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                g.Clear(Color.Transparent);

                float r = s * 0.24f;
                RectangleF rect = new RectangleF(0, 0, s, s);
                using (GraphicsPath p = Round(rect, r))
                using (SolidBrush b = new SolidBrush(Color.FromArgb(255, 47, 107, 224)))
                    g.FillPath(b, p);

                // 白色 R
                float fontSize = s * 0.62f;
                using (FontFamily fam = PickFamily())
                using (Font f = new Font(fam, fontSize, FontStyle.Bold, GraphicsUnit.Pixel))
                using (SolidBrush wb = new SolidBrush(Color.White))
                using (StringFormat sf = new StringFormat())
                {
                    sf.Alignment = StringAlignment.Center;
                    sf.LineAlignment = StringAlignment.Center;
                    RectangleF tr = new RectangleF(0, s * 0.02f, s, s);
                    g.DrawString("R", f, wb, tr, sf);
                }
            }

            return ToDib(bmp);
        }
    }

    static FontFamily PickFamily()
    {
        foreach (string n in new string[] { "Segoe UI", "Microsoft YaHei UI", "Arial" })
        {
            try { return new FontFamily(n); } catch { }
        }
        return FontFamily.GenericSansSerif;
    }

    static GraphicsPath Round(RectangleF r, float radius)
    {
        GraphicsPath p = new GraphicsPath();
        float d = radius * 2;
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    static byte[] ToDib(Bitmap bmp)
    {
        int w = bmp.Width, h = bmp.Height;
        int stride = w * 4;
        int maskStride = ((w + 31) / 32) * 4;
        int size = 40 + stride * h + maskStride * h;
        byte[] data = new byte[size];

        using (MemoryStream ms = new MemoryStream(data))
        using (BinaryWriter bw = new BinaryWriter(ms))
        {
            bw.Write(40); bw.Write(w); bw.Write(h * 2);
            bw.Write((ushort)1); bw.Write((ushort)32);
            bw.Write(0); bw.Write(stride * h); bw.Write(0); bw.Write(0); bw.Write(0); bw.Write(0);
            for (int y = h - 1; y >= 0; y--)
                for (int x = 0; x < w; x++)
                {
                    Color c = bmp.GetPixel(x, y);
                    bw.Write(c.B); bw.Write(c.G); bw.Write(c.R); bw.Write(c.A);
                }
            for (int y = 0; y < h; y++)
                for (int i = 0; i < maskStride; i++) bw.Write((byte)0);
        }
        return data;
    }
}
