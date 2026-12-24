using System;
using System.Drawing;
using System.Windows.Forms;

namespace OpenClips
{
    // Small clock in the corner with the time of the continuous recording. Like the notices, it isn't captured and lets clicks through.
    public class Contador : Form
    {
        string texto = ""; bool quieto; Vista v;
        public Contador()
        {
            FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual;
            BackColor = Color.Black; DoubleBuffered = true; Opacity = 0.8;
        }
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams { get { var p = base.CreateParams; p.ExStyle |= 0x08000000 | 0x80 | 0x20 | 0x80000 | 0x8; return p; } }
        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Nativo.SetWindowDisplayAffinity(Handle, 0x11); }

        // Top left: the notices go on the right.
        public void Poner(string t, bool pausa, IntPtr junto)
        {
            if (Visible && t == texto && pausa == quieto) return;
            if (!Visible) { v = Vista.Leer(); BackColor = v["AvFondo"]; }
            texto = t; quieto = pausa; float e = DeviceDpi / 96f;
            var a = (junto != IntPtr.Zero ? Screen.FromHandle(junto) : Screen.PrimaryScreen).Bounds;
            using (var g = CreateGraphics()) using (var f = Letra()) Size = new Size((int)(g.MeasureString(new string('0', t.Length), f).Width + 34 * e), (int)(30 * e));
            Location = new Point(a.Left + (int)(24 * e), a.Top + (int)(24 * e));
            Invalidate(); if (!Visible) Show();
            TopMost = false; TopMost = true;
        }
        static Font Letra() { return new Font("Segoe UI Semibold", 11); }
        protected override void OnPaint(PaintEventArgs p)
        {
            float e = DeviceDpi / 96f; var g = p.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias; g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            using (var b = new SolidBrush(quieto ? Color.Gray : Color.FromArgb(232, 64, 56))) g.FillEllipse(b, 11 * e, 10 * e, 10 * e, 10 * e);
            using (var f = Letra()) using (var tinta = new SolidBrush(v["AvTexto"])) g.DrawString(texto, f, tinta, 26 * e, 4 * e);
        }
    }
}
