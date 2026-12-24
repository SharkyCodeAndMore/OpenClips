using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Net;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Timer = System.Windows.Forms.Timer;

namespace OpenClips
{
    public class Nueva { public string Version, Url, Sha, Pagina, Archivo, Firma; }

    // Looks for versions on GitHub, downloads only OpenClips.exe, checks its SHA-256 and its signature and replaces the current one.
    // Contract between versions: "--probar" returns 0 and "--actualizado" signals the "Lista" event once it is working.
    public static partial class Actualizador
    {
#if PRUEBA
        public static readonly string Prefijo = "OpenClipsPrueba" + Environment.GetEnvironmentVariable("OPENCLIPS_CASO") + ".";
        static readonly string Api = Environment.GetEnvironmentVariable("OPENCLIPS_API"), Origen = "http://127.0.0.1:";
#else
        public const string Prefijo = "OpenClips.";
        const string Api = "https://api.github.com/repos/SharkyCodeAndMore/OpenClips/releases?per_page=10", Origen = "https://github.com/SharkyCodeAndMore/OpenClips/releases/";
#endif
        static string Exe { get { return Assembly.GetExecutingAssembly().Location; } }
        static readonly string yo = Exe;

        static HttpWebResponse Pedir(string url)
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            var r = (HttpWebRequest)WebRequest.Create(url);
            r.UserAgent = "OpenClips"; r.Timeout = r.ReadWriteTimeout = 20000;
            return (HttpWebResponse)r.GetResponse();
        }

        // The highest version above this one, or null.
        public static Nueva Buscar() { return Buscar("OpenClips.exe", new Version(Numero)); }
        static Nueva Buscar(string archivo, Version tope)
        {
            string t; using (var r = Pedir(Api)) using (var s = new StreamReader(r.GetResponseStream(), Encoding.UTF8)) t = s.ReadToEnd();
            Nueva mejor = null;
            foreach (Dictionary<string, object> x in (System.Collections.IEnumerable)new JavaScriptSerializer { MaxJsonLength = 8000000 }.DeserializeObject(t))
            {
                Version v;
                if ((bool)x["draft"] || !Version.TryParse(((string)x["tag_name"]).TrimStart('v'), out v) || v <= tope) continue;
                foreach (Dictionary<string, object> a in (System.Collections.IEnumerable)x["assets"])
                {
                    object d; string url = (string)a["browser_download_url"];
                    if ((string)a["name"] != archivo || !url.StartsWith(Origen) || !a.TryGetValue("digest", out d)) continue;
                    var m = Regex.Match(d as string ?? "", "^sha256:([0-9a-fA-F]{64})$"); if (!m.Success) continue;
                    tope = v; mejor = new Nueva { Version = v.ToString(), Url = url, Sha = m.Groups[1].Value, Pagina = (string)x["html_url"], Archivo = archivo };
                    // If it is missing, the version is still offered, and installing it fails with a notice.
                    foreach (Dictionary<string, object> f in (System.Collections.IEnumerable)x["assets"])
                        if ((string)f["name"] == archivo + ".sig" && ((string)f["browser_download_url"]).StartsWith(Origen)) mejor.Firma = (string)f["browser_download_url"];
                }
            }
            return mejor;
        }

        static string BajarFirma(string url)
        {
            var b = new byte[4096]; int n = 0, k;
            using (var r = Pedir(url)) using (var e = r.GetResponseStream()) while (n < b.Length && (k = e.Read(b, n, b.Length - n)) > 0) n += k;
            return Encoding.ASCII.GetString(b, 0, n);
        }

        // Downloads a published file and checks its SHA-256 and its signature. Nothing may open it before this ends.
        static void Bajar(Nueva n, string f, long tope, Action<int> avance, Func<bool> cancelado)
        {
            if (n.Firma == null) throw new FirmaMala("la version " + n.Version + " no trae la firma de " + n.Archivo);
            using (var r = Pedir(n.Url)) using (var e = r.GetResponseStream()) using (var s = File.Create(f))
            {
                var b = new byte[65536]; int k, antes = -1; long total = 0, largo = r.ContentLength;
                while ((k = e.Read(b, 0, b.Length)) > 0)
                {
                    if ((total += k) > tope) throw new Exception("la descarga es demasiado grande");
                    if (cancelado != null && cancelado()) throw new Exception("cancelada");
                    s.Write(b, 0, k);
                    int p = largo > 0 ? (int)(total * 100 / largo) : 0;
                    if (avance != null && p != antes) avance(antes = p);
                }
            }
            if (!Firma.Sha(f).Equals(n.Sha, StringComparison.OrdinalIgnoreCase)) throw new Exception("la descarga llego incompleta o alterada");
            if (!Firma.Vale(f, n.Archivo, n.Version, BajarFirma(n.Firma))) throw new FirmaMala("la firma de " + n.Archivo + " no corresponde a la version " + n.Version);
        }

        // Leaves the new version next to this one, already checked. Throws an exception if something doesn't match.
        public static void Descargar(Nueva n)
        {
            string f = yo + ".nueva";
            try
            {
                Bajar(n, f, 50000000, null, null);
                using (var p = Process.Start(new ProcessStartInfo(f, "--probar") { UseShellExecute = false }))
                {
                    if (!p.WaitForExit(15000)) { p.Kill(); throw new Exception("la version nueva no responde"); }
                    if (p.ExitCode != 0) throw new Exception("la version nueva no abre");
                }
            }
            catch { Borrar(f); throw; }
        }

        // Called once the tray has closed. Swaps the program, opens it and, if it doesn't work, goes back to the previous one.
        public static void Cambiar()
        {
            string nueva = yo + ".nueva", vieja = yo + ".anterior"; bool ajustes = false, movido = false; Process p = null;
            using (var lista = new EventWaitHandle(false, EventResetMode.ManualReset, Prefijo + "Lista"))
                try
                {
                    ajustes = CerrarOtros();
                    if (File.Exists(vieja)) File.Delete(vieja);
                    File.Move(yo, vieja); movido = true;
                    File.Move(nueva, yo);
                    p = Process.Start(yo, "--actualizado" + (ajustes ? " --ajustes" : ""));
                    for (int i = 0; i < 60; i++)
                    {
                        if (lista.WaitOne(500)) { Registro.Log("Actualizado desde " + Numero); return; }
                        if (p.HasExited) break;
                    }
                    throw new Exception("la version nueva no arranco bien");
                }
                catch (Exception e)
                {
                    Registro.Log("Actualizar: " + e.Message);
                    if (p != null) try { if (!p.HasExited) { p.Kill(); p.WaitForExit(5000); } } catch { }
                    if (movido) { CerrarOtros(); Borrar(yo); if (!File.Exists(yo)) File.Move(vieja, yo); }
                    Borrar(nueva);
                }
            Process.Start(yo, "--fallo" + (ajustes ? " --ajustes" : ""));
        }

        // Closes the other windows of this same program. Returns whether there were any.
        public static bool CerrarOtros() { return CerrarOtros(yo); }
        static bool CerrarOtros(string exe)
        {
            bool hubo = false; int mio = Process.GetCurrentProcess().Id;
            foreach (var p in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(exe)))
                using (p)
                {
                    if (p.Id == mio || !string.Equals(Nativo.RutaDe((uint)p.Id), exe, StringComparison.OrdinalIgnoreCase)) continue;
                    hubo = true;
                    try { p.CloseMainWindow(); if (!p.WaitForExit(3000)) { p.Kill(); p.WaitForExit(3000); } } catch { }
                }
            return hubo;
        }
        // "--cerrar [program]", used by the installer: asks the open copy to exit as from its menu, so a recording isn't lost,
        // and then closes whatever is left of that program (versions before 0.5.0 don't know how to answer).
        public static int Cerrar(string exe)
        {
            EventWaitHandle e; Mutex m;
            if (EventWaitHandle.TryOpenExisting(Prefijo + "Cerrar", out e))
            {
                using (e) e.Set();
                for (int i = 0; i < 260 && Mutex.TryOpenExisting(Prefijo + "Bandeja", out m); i++) { m.Dispose(); Thread.Sleep(250); }
            }
            CerrarOtros(exe); return 0;
        }

        // The button only replaces the program: keeps the version shown in Windows' list of apps up to date.
        public static void Anotar()
        {
            try
            {
                using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\{6D0B5C0E-6C0B-4C55-9C35-0E1B7F5A2C41}_is1", true))
                    if (k != null && string.Equals((k.GetValue("InstallLocation") as string ?? "").TrimEnd('\\'), Path.GetDirectoryName(yo), StringComparison.OrdinalIgnoreCase) && (k.GetValue("DisplayVersion") as string) != Numero) k.SetValue("DisplayVersion", Numero);
            }
            catch (Exception x) { Registro.Log("Lista de aplicaciones: " + x.Message); }
        }
        static void Borrar(string f) { for (int i = 0; i < 10; i++) try { File.Delete(f); return; } catch { Thread.Sleep(200); } }

        public static void Funciona()
        {
            EventWaitHandle e;
            if (EventWaitHandle.TryOpenExisting(Prefijo + "Lista", out e)) using (e) e.Set();
        }

        // Settings and the tray are separate processes: they communicate through this file.
        // pedida (requested), juego (in game), descargando (downloading), error, firma (the signature did not match)
        static string Senal { get { return Path.Combine(Config.Dir, "actualizar.txt"); } }
        public static string Estado
        {
            get { try { return File.Exists(Senal) ? File.ReadAllText(Senal) : ""; } catch { return ""; } }
            set { try { if (value == "") File.Delete(Senal); else File.WriteAllText(Senal, value); } catch { } }
        }
    }

    // Small box with buttons. Doesn't steal focus and goes away on its own.
    public class AvisoNueva : Form
    {
        readonly Timer t = new Timer { Interval = 30000 };
        public AvisoNueva(string version, Action si)
        {
            AutoScaleMode = AutoScaleMode.None; FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual; BackColor = Color.Black; ForeColor = Color.White;
            var h = Handle; float e = DeviceDpi / 96f; Func<double, int> px = delegate(double n) { return (int)(n * e); };
            var a = Screen.PrimaryScreen.WorkingArea;
            var ic = new PictureBox { Image = Icono.Dibujar(px(30), Color.White, null, true, false), Bounds = new Rectangle(px(16), px(16), px(30), px(30)) };
            var tit = new Label { Text = Txt.T("Hay una versión nueva de OpenClips"), Font = new Font("Segoe UI Semibold", 11), AutoSize = true, Location = new Point(px(54), px(9)) };
            var det = new Label { Text = Txt.T("Versión {0}. Tus ajustes y tus clips no se tocan", version), Font = new Font("Segoe UI", 9), ForeColor = Color.FromArgb(170, 170, 170), AutoSize = true, Location = new Point(px(55), px(32)) };
            Controls.Add(ic); Controls.Add(tit); Controls.Add(det);
            var b1 = Boton(Txt.T("Actualizar"), Color.White, Color.Black, e); var b2 = Boton(Txt.T("Luego"), Color.FromArgb(34, 34, 34), Color.White, e);
            b1.Location = new Point(px(57), px(62)); b2.Location = new Point(b1.Left + b1.Width + px(8), px(62));
            b1.Click += delegate { Close(); si(); }; b2.Click += delegate { Close(); };
            Controls.Add(b1); Controls.Add(b2);
            Size = new Size(Math.Max(tit.Left + tit.PreferredWidth, det.Left + det.PreferredWidth) + px(22), px(108));
            Location = new Point(a.Right - Width - px(24), a.Top + px(24));
            t.Tick += delegate { Close(); }; t.Start();
            FormClosed += delegate { t.Dispose(); };
        }
        internal static Button Boton(string s, Color fondo, Color letra, float e)
        {
            var b = new Button { Text = s, BackColor = fondo, ForeColor = letra, FlatStyle = FlatStyle.Flat, Font = new Font("Segoe UI", 9), Cursor = Cursors.Hand, TabStop = false };
            b.FlatAppearance.BorderSize = 0; b.Size = new Size(b.PreferredSize.Width + (int)(20 * e), (int)(31 * e)); return b;
        }
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams { get { var p = base.CreateParams; p.ExStyle |= 0x08000000 | 0x80 | 0x8; return p; } }
        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Nativo.SetWindowDisplayAffinity(Handle, 0x11); }
        protected override void OnPaint(PaintEventArgs p) { using (var l = new Pen(Color.FromArgb(60, 60, 60))) p.Graphics.DrawRectangle(l, 0, 0, Width - 1, Height - 1); }
    }
}
