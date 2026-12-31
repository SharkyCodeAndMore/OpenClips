using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace OpenClips
{
    // A picture of the game, saved next to its clips.
    public static class FotoJuego
    {
        [DllImport("user32.dll")] static extern bool ClientToScreen(IntPtr h, ref Point p);

        // Straight from the screen: instant and in the game's own size. Null if it can't be trusted (another window in front, or the game comes out black).
        public static Bitmap DePantalla(IntPtr h, bool escritorio)
        {
            Bitmap b = null;
            try
            {
                Rectangle r;
                if (escritorio) r = Screen.PrimaryScreen.Bounds;
                else
                {
                    if (Nativo.GetAncestor(Nativo.GetForegroundWindow(), 2) != Nativo.GetAncestor(h, 2)) return null;
                    Nativo.RECT c; var p = new Point(); if (!Nativo.GetClientRect(h, out c) || !ClientToScreen(h, ref p)) return null;
                    r = Rectangle.Intersect(new Rectangle(p.X, p.Y, c.R, c.B), SystemInformation.VirtualScreen);
                }
                if (r.Width < 2 || r.Height < 2) return null;
                b = new Bitmap(r.Width, r.Height, PixelFormat.Format24bppRgb);
                using (var g = Graphics.FromImage(b)) g.CopyFromScreen(r.Location, Point.Empty, r.Size);
                if (!Negra(b)) return b;
            }
            catch (Exception e) { Registro.Log("Foto de pantalla: " + e.Message); }
            if (b != null) b.Dispose();
            return null;
        }

        static bool Negra(Bitmap b)
        {
            for (int y = 0; y < 40; y++) for (int x = 0; x < 40; x++)
            {
                var c = b.GetPixel((2 * x + 1) * b.Width / 80, (2 * y + 1) * b.Height / 80);
                if (c.R > 6 || c.G > 6 || c.B > 6) return false;
            }
            return true;
        }

        // Without "b", uses the last picture in the buffer. Returns the file, or null if there is no picture yet.
        public static string Guardar(Bitmap b, BuferVideo video, string juego, Config c, DateTime t)
        {
            double dura = 0; byte[] ts = b == null ? video.Ultimo(out dura) : null;
            if (b == null && ts == null) return null;
            var donde = Disco.Donde(c.Carpeta, 100000000); if (donde.Count == 0) throw new Exception(Txt.T("No hay espacio en el disco"));
            for (int k = 0; ; k++)
            {
                string parcial = null;
                try
                {
                    string n = Clip.Lugar(c, donde[k], juego, Txt.T("foto"), t), final = n + ".png";
                    for (int i = 2; File.Exists(final); i++) final = n + " (" + i + ").png";
                    parcial = Path.Combine(Path.GetDirectoryName(n), "." + Guid.NewGuid().ToString("N") + ".png");
                    if (b != null) b.Save(parcial, ImageFormat.Png); else DeVideo(ts, dura, parcial);
                    File.Move(parcial, final);
                    Registro.Log("Foto" + (b != null ? "" : " del bufer") + ": " + final);
                    return final;
                }
                catch (Exception e)
                {
                    if (k + 1 >= donde.Count) throw;
                    Registro.Log("No se pudo guardar en " + donde[k] + ": " + e.Message);
                }
                finally { if (parcial != null) try { File.Delete(parcial); } catch { } }
            }
        }

        static void DeVideo(byte[] ts, double dura, string archivo)
        {
            // Only the last few pictures are written, each over the previous one.
            var info = Ffmpeg.Info("-hide_banner -loglevel error -y -f mpegts -i pipe:0 -an -vf \"select=gte(t\\," + Math.Max(0, dura - 0.06).ToString("0.000", CultureInfo.InvariantCulture)
                + ")\" -fps_mode passthrough -update 1 -c:v png \"" + archivo + "\"");
            info.RedirectStandardInput = true;
            using (var p = Process.Start(info))
            {
                var leer = p.StandardError.ReadToEndAsync();
                try { p.StandardInput.BaseStream.Write(ts, 0, ts.Length); p.StandardInput.Close(); } catch (IOException) { }
                string err = leer.Result; p.WaitForExit();
                // The very last picture may still be arriving: a complaint about it doesn't matter if the file is there.
                if (!File.Exists(archivo)) throw new Exception("FFmpeg: " + err.Trim());
            }
        }
    }
}
