using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace OpenClips
{
    // An almost invisible pixel that changes 4 times per second: Windows only delivers a picture
    // when something moves, and without this, clips of an idle desktop would come out cut short.
    public class Latido : Form
    {
        readonly Timer t = new Timer { Interval = 250 }; bool par;
        public Latido()
        {
            FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual; MinimumSize = new Size(1, 1); Size = new Size(1, 1);
            BackColor = Color.Black; Opacity = 0.02;
            t.Tick += delegate { par = !par; BackColor = par ? Color.White : Color.Black; };
        }
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams { get { var p = base.CreateParams; p.ExStyle |= 0x08000000 | 0x80 | 0x20 | 0x80000 | 0x8; return p; } }
        public void Encender() { Location = Screen.PrimaryScreen.Bounds.Location; Show(); t.Start(); }
        public void Apagar() { t.Stop(); Hide(); }
    }

    // Small notice in the corner: doesn't steal focus, doesn't take clicks and doesn't show up in clips.
    public class Aviso : Form
    {
        readonly Timer t = new Timer { Interval = 30 };
        Vista v = Vista.Leer(); Bitmap foto; bool leyendo; int turno; // the picture of the theme, in place of the logo
        int fin; string titulo = "", detalle = "";

        public Aviso()
        {
            FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual;
            BackColor = Color.Black; DoubleBuffered = true; Opacity = 0;
            t.Tick += delegate
            {
                int q = fin - Environment.TickCount;
                if (q <= 0) { t.Stop(); Hide(); Soltar(); } else Opacity = Math.Min(0.94, q / 250.0);
            };
        }
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams
        { get { var p = base.CreateParams; p.ExStyle |= 0x08000000 | 0x80 | 0x20 | 0x80000 | 0x8; return p; } }
        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Nativo.SetWindowDisplayAffinity(Handle, 0x11); }

        public void Mostrar(string tit, string det, IntPtr junto, int ms)
        {
            v = Vista.Leer(); BackColor = v["AvFondo"]; Traer();
            titulo = tit; detalle = det ?? "";
            var a = (junto != IntPtr.Zero ? Screen.FromHandle(junto) : Screen.PrimaryScreen).Bounds;
            float e = DeviceDpi / 96f;
            using (var g = CreateGraphics()) using (var f1 = Letra(11, true)) using (var f2 = Letra(9, false))
            {
                int w = (int)Math.Max(g.MeasureString(titulo, f1).Width, g.MeasureString(detalle, f2).Width);
                Size = new Size(Math.Min(w + (int)(78 * e), a.Width / 2), (int)(62 * e));
            }
            Location = new Point(a.Right - Width - (int)(24 * e), a.Top + (int)(24 * e));
            fin = Environment.TickCount + ms; Opacity = 0.94;
            Invalidate();
            if (!Visible) Show();
            TopMost = false; TopMost = true;
            t.Start();
        }
        void Soltar() { turno++; leyendo = false; if (foto != null) foto.Dispose(); foto = null; }
        // Read apart, so the notice doesn't wait for it, and only while it is on screen.
        void Traer()
        {
            Soltar(); var f = v.Chica; if (f == null) return;
            int n = turno, lado = (int)(46 * DeviceDpi / 96f); leyendo = true;
            System.Threading.ThreadPool.QueueUserWorkItem(delegate
            {
                var b = Temas.Bytes(f); var i = b == null ? null : Chica.Abrir(b, lado);
                try { BeginInvoke((Action)delegate { if (n != turno) { if (i != null) i.Dispose(); return; } foto = i; leyendo = false; Invalidate(); }); }
                catch (InvalidOperationException) { if (i != null) i.Dispose(); }
            });
        }
        static Font Letra(float n, bool fuerte) { return new Font(fuerte ? "Segoe UI Semibold" : "Segoe UI", n); }

        protected override void OnPaint(PaintEventArgs p)
        {
            float e = DeviceDpi / 96f; var g = p.Graphics;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            if (foto != null) g.DrawImage(foto, new Rectangle((int)(29 * e - foto.Width / 2f), (Height - foto.Height) / 2, foto.Width, foto.Height)); // same room as the logo: the text starts at 56
            else if (!leyendo) using (var i = Icono.Dibujar((int)(30 * e), v["AvTexto"], null, true, false)) g.DrawImage(i, 16 * e, 16 * e);
            using (var f1 = Letra(11, true)) using (var f2 = Letra(9, false)) using (var gris = new SolidBrush(v["AvGris"])) using (var tinta = new SolidBrush(v["AvTexto"]))
            {
                g.DrawString(titulo, f1, tinta, 56 * e, (detalle.Length > 0 ? 9 : 19) * e);
                g.DrawString(detalle, f2, gris, 57 * e, 32 * e);
            }
            using (var l = new Pen(v["AvLinea"])) g.DrawRectangle(l, 0, 0, Width - 1, Height - 1);
        }

        static readonly System.Collections.Generic.Dictionary<string, short[]> tonos = new System.Collections.Generic.Dictionary<string, short[]>();
        public static void Sonar(string cual)
        {
            short[] s; lock (tonos) if (!tonos.TryGetValue(cual, out s)) tonos[cual] = s = Tono(cual);
            Altavoz.Tocar(s);
        }
        // suave: two low, round notes; gota: one short rising note; clic: a dry tap.
        static short[] Tono(string cual)
        {
            int hz = Altavoz.Hz; double dura = cual == "clic" ? 0.05 : cual == "gota" ? 0.16 : 0.42;
            int n = (int)(hz * dura); var m = new short[n];
            double fase = 0;
            for (int i = 0; i < n; i++)
            {
                double x = i / (double)hz, y;
                if (cual == "clic") y = Math.Sin(2 * Math.PI * 1100 * x) * Math.Exp(-x * 160) * 0.8;
                else if (cual == "gota") { fase += 2 * Math.PI * (420 + 2600 * x) / hz; y = Math.Sin(fase) * Math.Min(1, x * 250) * Math.Exp(-x * 26); }
                else if (cual == "error") y = Nota(x, 196) + Nota(x - 0.12, 165);
                else y = Nota(x, 392) * 0.8 + Nota(x - 0.09, 523.25);
                y *= Math.Min(1, (dura - x) * 60); // no pop at the end
                m[i] = (short)(y * 4200);
            }
            return m;
        }
        static double Nota(double x, double f)
        { return x < 0 ? 0 : (Math.Sin(2 * Math.PI * f * x) + 0.15 * Math.Sin(4 * Math.PI * f * x)) * Math.Min(1, x * 90) * Math.Exp(-x * 11); }
    }
}
