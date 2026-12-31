using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

namespace OpenClips
{
    // Open circular arrow with a play triangle. Everything is drawn as vectors.
    public static class Icono
    {
        public static Bitmap Dibujar(int n, Color tinta, Color? fondo, bool relleno, bool tachado, bool grabando = false)
        {
            var b = new Bitmap(n, n, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(b))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                float s = n / 100f; g.ScaleTransform(s, s);
                if (fondo.HasValue)
                    using (var p = new GraphicsPath()) using (var br = new SolidBrush(fondo.Value))
                    {
                        float r = 44; p.AddArc(0, 0, r, r, 180, 90); p.AddArc(100 - r, 0, r, r, 270, 90);
                        p.AddArc(100 - r, 100 - r, r, r, 0, 90); p.AddArc(0, 100 - r, r, r, 90, 90); p.CloseFigure();
                        g.FillPath(br, p);
                        g.TranslateTransform(50, 50); g.ScaleTransform(0.68f, 0.68f); g.TranslateTransform(-50, -50);
                    }
                bool chico = n <= 24;
                float t = chico ? 12 : 9, R = 50 - t / 2 - 3;
                using (var pen = new Pen(tinta, t) { StartCap = LineCap.Round, EndCap = LineCap.Flat })
                using (var br = new SolidBrush(tinta))
                {
                    g.DrawArc(pen, 50 - R, 50 - R, 2 * R, 2 * R, -20, 290); // open at the top right
                    double a = 270 * Math.PI / 180; float x = 50 + R * (float)Math.Cos(a), y = 50 + R * (float)Math.Sin(a), k = t * 1.25f;
                    g.FillPolygon(br, new[] { new PointF(x - 1, y - k), new PointF(x + k * 1.7f, y), new PointF(x - 1, y + k) });
                    var tri = new[] { new PointF(40, 32), new PointF(70, 50), new PointF(40, 68) };
                    if (grabando) using (var rojo = new SolidBrush(Color.FromArgb(255, 59, 48))) g.FillEllipse(rojo, 29, 29, 42, 42);
                    else using (var pj = new Pen(tinta, chico ? 9 : 6) { LineJoin = LineJoin.Round })
                    {
                        if (relleno) g.FillPolygon(br, tri);
                        g.DrawPolygon(pj, tri);
                    }
                    if (tachado)
                    {
                        g.CompositingMode = CompositingMode.SourceCopy;
                        using (var q = new Pen(Color.Transparent, 26)) g.DrawLine(q, 14, 90, 90, 14);
                        g.CompositingMode = CompositingMode.SourceOver;
                        using (var q = new Pen(tinta, 10) { StartCap = LineCap.Round, EndCap = LineCap.Round }) g.DrawLine(q, 14, 90, 90, 14);
                    }
                }
#if PRUEBA
                // The test copy has a yellow band over the drawing, so it isn't mistaken for the real one.
                g.ResetTransform(); g.ScaleTransform(s, s); g.SetClip(new RectangleF(0, 74, 100, 26));
                using (var p = new GraphicsPath()) using (var am = new SolidBrush(Color.FromArgb(255, 176, 32)))
                {
                    if (fondo.HasValue) { p.AddArc(0, 0, 44, 44, 180, 90); p.AddArc(56, 0, 44, 44, 270, 90); p.AddArc(56, 56, 44, 44, 0, 90); p.AddArc(0, 56, 44, 44, 90, 90); p.CloseFigure(); }
                    else p.AddRectangle(new RectangleF(0, 74, 100, 26));
                    g.FillPath(am, p);
                }
#endif
            }
            return b;
        }

        public static void GuardarIco(string ruta)
        {
            int[] tam = { 16, 20, 24, 32, 48, 64, 128, 256 };
            var png = new List<byte[]>();
            foreach (int n in tam) using (var m = new MemoryStream()) using (var b = Dibujar(n, Color.White, Color.Black, true, false)) { b.Save(m, ImageFormat.Png); png.Add(m.ToArray()); }
            using (var w = new BinaryWriter(File.Create(ruta)))
            {
                w.Write((short)0); w.Write((short)1); w.Write((short)tam.Length);
                int o = 6 + 16 * tam.Length;
                for (int i = 0; i < tam.Length; i++)
                { w.Write((byte)(tam[i] % 256)); w.Write((byte)(tam[i] % 256)); w.Write((short)0); w.Write((short)1); w.Write((short)32); w.Write(png[i].Length); w.Write(o); o += png[i].Length; }
                foreach (var p in png) w.Write(p);
            }
        }
    }
}
