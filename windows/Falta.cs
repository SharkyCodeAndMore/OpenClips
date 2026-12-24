using System;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Threading;
using System.Windows.Forms;

namespace OpenClips
{
    // Whoever downloads only OpenClips.exe doesn't have FFmpeg: it is taken from the published OpenClips.zip, after checking its SHA-256 and its signature.
    public static partial class Actualizador
    {
        public static void BajarFfmpeg(Action<int> avance, Func<bool> cancelado)
        {
            string zip = Path.Combine(Config.Dir, "OpenClips.zip.parte"), tmp = Path.Combine(Config.Dir, "ffmpeg.exe.parte"), fin = Path.Combine(Config.Dir, "ffmpeg.exe");
            try
            {
                var n = Buscar("OpenClips.zip", new Version(0, 0)); if (n == null) throw new Exception("no hay descarga publicada");
                Bajar(n, zip, 400000000, avance, cancelado);
                bool esta = false;
                using (var z = ZipFile.OpenRead(zip))
                    foreach (var x in z.Entries)
                    {
                        string[] p = x.FullName.Replace('\\', '/').Split('/'); string nombre = p[p.Length - 1];
                        if (nombre == "ffmpeg.exe") { x.ExtractToFile(tmp, true); esta = true; }
                        else if (p.Length > 1 && p[p.Length - 2] == "licencias" && nombre != "" && nombre.IndexOfAny(Path.GetInvalidFileNameChars()) < 0)
                        {
                            string d = Path.Combine(Config.Dir, "licencias"); Directory.CreateDirectory(d); x.ExtractToFile(Path.Combine(d, nombre), true);
                        }
                    }
                if (!esta) throw new Exception("el ZIP no trae ffmpeg.exe");
                File.Move(tmp, fin); Registro.Log("ffmpeg.exe descargado, version " + n.Version);
            }
            finally { Borrar(zip); Borrar(tmp); }
        }
    }

    public class Falta : Form
    {
        readonly Label det; readonly Button si, no; readonly Panel barra, lleno; volatile bool cancelar; bool bajando;

        // Returns true once recording is possible.
        public static bool Resolver() { using (var f = new Falta()) return f.ShowDialog() == DialogResult.OK; }

        public Falta()
        {
            AutoScaleMode = AutoScaleMode.None; FormBorderStyle = FormBorderStyle.FixedSingle; MaximizeBox = MinimizeBox = false; StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.Black; ForeColor = Color.White; Text = "OpenClips"; Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
#if PRUEBA
            StartPosition = FormStartPosition.Manual; Location = new Point(-4000, -4000); // off screen
#endif
            var h = Handle; float e = DeviceDpi / 96f; Func<double, int> px = delegate(double n) { return (int)(n * e); };
            var ic = new PictureBox { Image = Icono.Dibujar(px(34), Color.White, null, true, false), Bounds = new Rectangle(px(22), px(24), px(34), px(34)) };
            var tit = new Label { Text = Txt.T("Falta una parte para grabar"), Font = new Font("Segoe UI Semibold", 13), AutoSize = true, Location = new Point(px(70), px(18)) };
            det = new Label { Text = Txt.T("OpenClips la descarga por ti. Son unos 90 MB y solo es esta vez"), Font = new Font("Segoe UI", 9.5f), ForeColor = Color.FromArgb(170, 170, 170), Bounds = new Rectangle(px(71), px(48), px(400), px(42)) };
            barra = new Panel { BackColor = Color.FromArgb(48, 48, 48), Bounds = new Rectangle(px(73), px(94), px(380), px(4)), Visible = false };
            lleno = new Panel { BackColor = Color.White, Bounds = new Rectangle(0, 0, 0, px(4)) }; barra.Controls.Add(lleno);
            si = AvisoNueva.Boton(Txt.T("Descargar"), Color.White, Color.Black, e); no = AvisoNueva.Boton(Txt.T("Salir"), Color.FromArgb(34, 34, 34), Color.White, e);
            si.Location = new Point(px(73), px(112)); no.Location = new Point(si.Right + px(8), px(112));
            si.Click += delegate { Bajar(); }; no.Click += delegate { Close(); };
            Controls.AddRange(new Control[] { ic, tit, det, barra, si, no });
            ClientSize = new Size(px(490), px(164));
            FormClosing += delegate { cancelar = true; };
        }

#if PRUEBA
        protected override CreateParams CreateParams { get { var p = base.CreateParams; p.ExStyle |= 0x08000000; return p; } } // without taking focus
#endif

        void Bajar()
        {
            if (bajando) return;
            bajando = true; si.Enabled = false; lleno.Width = 0; barra.Visible = true; det.Text = Txt.T("Descargando, {0}%", 0);
            new Thread(delegate()
            {
                string err = null;
                try
                {
                    Actualizador.BajarFfmpeg(delegate(int n) { En(delegate { lleno.Width = barra.Width * n / 100; det.Text = n < 100 ? Txt.T("Descargando, {0}%", n) : Txt.T("Ya casi, preparando todo"); }); }, delegate { return cancelar; });
                }
                catch (Exception e) { err = e.Message; if (!cancelar) Registro.Log("Descargar ffmpeg: " + e.Message); }
                En(delegate
                {
                    bajando = false;
                    if (err == null) { DialogResult = DialogResult.OK; return; }
                    si.Enabled = true; barra.Visible = false; det.Text = Txt.T("No se pudo descargar. Revisa tu internet y el espacio en tu disco, e inténtalo otra vez");
                });
            }).Start(); // not a background thread: when canceled, it finishes deleting what was left half done
        }
        void En(Action a) { if (!cancelar) try { BeginInvoke(a); } catch (InvalidOperationException) { } }
    }
}
