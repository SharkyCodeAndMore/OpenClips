using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;
using Timer = System.Windows.Forms.Timer;

namespace OpenClips
{
    public class Bandeja : ApplicationContext
    {
        Config c = Config.Cargar(); DateTime fecha;
        readonly NotifyIcon ico = new NotifyIcon();
        readonly Aviso aviso = new Aviso();
        readonly VentanaTeclas teclas = new VentanaTeclas();
        readonly Latido latido = new Latido();
        readonly Detector detector = new Detector();
        readonly Captura cap = new Captura();
        readonly FuenteAudio mic, juego, voz;
        readonly Timer seg = new Timer { Interval = 1000 }, rapido = new Timer { Interval = 35 };
        readonly Nativo.WinEventProc gancho;
        Hallazgo actual; bool pausada, silencio, guardando, midiendo; uint pidJuego; int sinVentana, vuelve; Nativo.RECT tam, medida;
        int ultClip, ultMic; bool abajoClip, abajoMic;
        Tecla tClip, tMic;

        public Bandeja()
        {
            var h = aviso.Handle; // crea la ventana en este hilo
            mic = new FuenteAudio("microfono", null, delegate { return c.Microfono; });
            juego = new FuenteAudio("juego", delegate { return actual != null && actual.Escritorio ? PidExcluido() : pidJuego; }, null);
            voz = new FuenteAudio("voz", delegate { return Nativo.Raiz(c.ProgramasDeVoz); }, null);
            cap.AlEmpezar = delegate(double t0, double atraso, bool cero) { foreach (var f in new[] { mic, juego, voz }) f.Pista.Continuar(t0, atraso, cero); };
            var m = new ContextMenuStrip { ShowImageMargin = false, Renderer = new Oscuro(), BackColor = Color.FromArgb(16, 16, 16), ForeColor = Color.White };
            m.Opening += delegate { Menu(m); };
            ico.ContextMenuStrip = m; ico.Visible = true;
            ico.DoubleClick += delegate { AbrirAjustes(); };
            Menu(m); Pintar();
            teclas.Al = Pulsada; PonerTeclas(true);
            gancho = delegate { Reanudar(); Intentar(false); };
            Nativo.SetWinEventHook(3, 3, IntPtr.Zero, gancho, 0, 0, 0);
            Nativo.SetWinEventHook(0x17, 0x17, IntPtr.Zero, gancho, 0, 0, 0); // ventana restaurada
            seg.Tick += delegate { Cada(); }; seg.Start();
            rapido.Tick += delegate
            {
                if (pausada) Reanudar();
                bool a = tClip.Presionada(), b = tMic.Presionada();
                if (a && !abajoClip) Pulsada(1); if (b && !abajoMic) Pulsada(2);
                abajoClip = a; abajoMic = b;
            };
            ThreadPool.QueueUserWorkItem(delegate { try { Captura.Disponibles(); } catch (Exception e) { Registro.Log(e.ToString()); } });
            if (File.Exists(Config.Ruta)) fecha = File.GetLastWriteTimeUtc(Config.Ruta);
            Registro.Log("OpenClips listo");
            if (!File.Exists(Config.Ruta)) { Config.Editar(delegate { }); AbrirAjustes(); } // primera vez: que se vea que esta abierto
        }

        void Decir(string t, string d, int ms) { if (c.Avisos) aviso.Mostrar(t, d, actual != null ? actual.Ventana : IntPtr.Zero, ms); }

        void PonerTeclas(bool avisar)
        {
            tClip = Tecla.Leer(c.TeclaClip); tMic = Tecla.Leer(c.TeclaMic);
            bool a = teclas.Poner(1, c.TeclaClip), b = teclas.Poner(2, c.TeclaMic);
            if (a && b) return;
            Registro.Log("Tecla ocupada por otro programa: " + (a ? c.TeclaMic : c.TeclaClip));
            if (avisar) Decir("Tecla ocupada: " + (a ? c.TeclaMic : c.TeclaClip), "Otro programa ya la usa. Cámbiala en Ajustes.", 5000);
        }

        void Pulsada(int id)
        {
            int n = Environment.TickCount; // la misma pulsacion puede llegar por dos caminos
            if (id == 1) { if (n - ultClip < 700 && ultClip != 0) return; ultClip = n; GuardarClip(); }
            else { if (n - ultMic < 400 && ultMic != 0) return; ultMic = n; Silenciar(); }
        }

        void Cada()
        {
            try
            {
                if (File.Exists(Config.Ruta))
                {
                    var f = File.GetLastWriteTimeUtc(Config.Ruta);
                    if (f != fecha) { fecha = f; Recargar(); }
                }
                if (midiendo) return;
                if (actual != null)
                {
                    if (actual.Escritorio) { if (!c.Escritorio) Terminar(); else if (cap.Activa) cap.Vigilar(); else cap.Iniciar(actual.Ventana, c, true); }
                    else if (!Nativo.Vive(actual.Pid)) { Terminar(); }
                    else if (!Nativo.IsWindow(actual.Ventana)) { if (cap.Activa) { cap.Detener(); Pausar(); sinVentana = 0; Registro.Log("Ventana del juego cerrada; espero otra"); } else if (++sinVentana > 8) Terminar(); }
                    else if (Nativo.IsIconic(actual.Ventana)) { if (!pausada) { pausada = true; vuelve = 0; cap.Detener(); Pausar(); Registro.Log("Minimizado: bufer en pausa"); } }
                    else if (pausada) Reanudar();
                    else if (!cap.Activa) cap.Iniciar(actual.Ventana, c, true);
                    else if (Nativo.GetClientRect(actual.Ventana, out medida) && medida.R >= 320 && medida.B >= 180) { tam = medida; cap.Vigilar(); }
                }
                Intentar(true);
                if (actual == null && c.Escritorio && !guardando)
                    Empezar(new Hallazgo { Ventana = Nativo.GetDesktopWindow(), Nombre = "Escritorio", Escritorio = true });
            }
            catch (Exception e) { Registro.Log("Ciclo: " + e); }
        }

        void Pausar() { mic.Pista.Pausar(); juego.Pista.Pausar(); voz.Pista.Pausar(); }

        // Al volver al juego no espera al siguiente segundo.
        void Reanudar()
        {
            try
            {
                if (midiendo || !pausada || actual == null || actual.Escritorio || !Nativo.IsWindow(actual.Ventana) || Nativo.IsIconic(actual.Ventana)) return;
                // Al restaurarse la ventana pasa por tamanos raros: espera a que recupere el suyo.
                Nativo.RECT r; Nativo.GetClientRect(actual.Ventana, out r);
                int n = Environment.TickCount; if (vuelve == 0) vuelve = n;
                bool igual = r.R == tam.R && r.B == tam.B;
                if (!igual && (n - vuelve < 2500 || r.R < 320 || r.B < 180)) return;
                pausada = false; vuelve = 0; cap.Iniciar(actual.Ventana, c, true);
            }
            catch (Exception e) { Registro.Log("Reanudar: " + e); }
        }

        // En el escritorio se graba todo el sonido menos Discord, que tiene su pista.
        uint PidExcluido() { uint d = Nativo.Raiz(c.ProgramasDeVoz); return d != 0 ? d : (uint)Process.GetCurrentProcess().Id; }

        void Recargar()
        {
            var v = c; c = Config.Cargar();
            if (v.TeclaClip != c.TeclaClip || v.TeclaMic != c.TeclaMic) PonerTeclas(true);
            if (actual == null) return;
            var j = actual.Escritorio ? null : c.Buscar(actual.Exe);
            if (j != null) { if (j.Ignorar) { Terminar(); return; } actual.Nombre = j.Nombre; }
            if (v.Segundos == c.Segundos)
            {
                double s = c.Segundos + 20;
                Cambiar(mic, v.GrabarMic, c.GrabarMic, s); Cambiar(juego, v.GrabarJuego, c.GrabarJuego, s); Cambiar(voz, v.GrabarVoz, c.GrabarVoz, s);
            }
            if (v.Segundos != c.Segundos) { var a = actual; Terminar(); Empezar(a); }
            else if (v.FirmaVideo() != c.FirmaVideo()) { cap.Bufer.Vaciar(); if (!pausada) cap.Iniciar(actual.Ventana, c, true); }
        }

        static void Cambiar(FuenteAudio f, bool antes, bool ahora, double s) { if (ahora && !antes) f.Iniciar(s); else if (antes && !ahora) f.Parar(); }

        void Intentar(bool tic)
        {
            if (midiendo) return;
            try
            {
                var h = detector.Revisar(c, tic);
                if (h == null) return;
                if (actual != null && h.Pid == actual.Pid)
                {
                    if (h.Ventana != actual.Ventana && !Nativo.IsWindow(actual.Ventana)) { actual.Ventana = h.Ventana; pausada = false; cap.Iniciar(h.Ventana, c, true); }
                    return;
                }
                if (actual != null) Terminar();
                if (h.Nuevo) Recordar(h);
                Empezar(h);
            }
            catch (Exception e) { Registro.Log("Deteccion: " + e); }
        }

        void Recordar(Hallazgo h)
        {
            string a; if (c.Alias.TryGetValue(h.Nombre, out a) && !string.IsNullOrWhiteSpace(a)) h.Nombre = a;
            c = Config.Editar(delegate(Config x)
            {
                var j = x.Buscar(h.Exe);
                if (j == null) x.Juegos.Add(new Juego { Exe = h.Exe, Nombre = h.Nombre }); else { j.Ignorar = false; h.Nombre = j.Nombre; }
            });
            fecha = File.GetLastWriteTimeUtc(Config.Ruta);
        }

        void Empezar(Hallazgo h)
        {
            actual = h; pidJuego = h.Pid; pausada = false;
            Registro.Log(h.Escritorio ? "Grabando el escritorio" : "Juego: " + h.Nombre + " (" + h.Exe + ", proceso " + h.Pid + ")");
            cap.SoloMonitor = juego.Excluir = h.Escritorio;
            if (h.Escritorio) latido.Encender(); else latido.Apagar();
            cap.Iniciar(h.Ventana, c, true);
            double s = c.Segundos + 20;
            mic.Silencio = silencio;
            if (c.GrabarMic) mic.Iniciar(s); if (c.GrabarJuego) juego.Iniciar(s); if (c.GrabarVoz) voz.Iniciar(s);
            rapido.Start(); Pintar();
            if (!h.Escritorio) Decir(h.Nombre + ": clips listos", c.TeclaClip + " guarda los últimos " + Dur(c.Segundos) + (silencio ? "  |  micrófono silenciado" : ""), 3000);
        }

        void Terminar()
        {
            if (actual == null) return;
            Registro.Log("Fin de " + actual.Nombre);
            actual = null; rapido.Stop(); latido.Apagar(); cap.Detener();
            if (!guardando) Soltar();
            Pintar();
        }
        void Soltar() { cap.Bufer.Vaciar(); mic.Parar(); juego.Parar(); voz.Parar(); GC.Collect(); }

        static string Dur(int s) { return s < 60 ? s + " s" : s / 60 + " min" + (s % 60 != 0 ? " " + s % 60 + " s" : ""); }

        void GuardarClip()
        {
            if (guardando || midiendo) return;
            if (actual == null) { Decir("No hay ningún juego activo", "Para clips sin juego, activa el escritorio en Ajustes", 2500); return; }
            guardando = true; Pintar(); Registro.Log("Guardando clip" + (pausada ? " (minimizado)" : ""));
            var cfg = c; string nombre = actual.Nombre;
            // Respuesta inmediata: escribir el archivo tarda, pero el momento ya quedo capturado.
            Decir("Guardando clip", nombre, 15000);
            if (c.Sonido) Aviso.Sonar(c.Tono);
            ThreadPool.QueueUserWorkItem(delegate
            {
                string f = null, err = null;
                try { Thread.Sleep(350); f = Clip.Guardar(cap.Bufer, mic.Pista, juego.Pista, voz.Pista, nombre, cfg); if (f == null) err = "Todavía no hay video en el búfer"; }
                catch (Exception e) { err = e.Message; Registro.Log("Guardar: " + e); }
                aviso.BeginInvoke((Action)delegate
                {
                    guardando = false; Pintar();
                    if (cfg.Sonido && err != null) Aviso.Sonar("error");
                    if (err == null) Decir("Clip guardado", nombre, 2200); else Decir("No se guardó el clip", err.Length > 90 ? err.Substring(0, 90) : err, 5000);
                    if (actual == null) Soltar();
                });
            });
        }

        void Silenciar()
        {
            silencio = !silencio; mic.Silencio = silencio; Pintar();
            Registro.Log("Microfono " + (silencio ? "silenciado" : "activo"));
            Decir(silencio ? "Micrófono silenciado" : "Micrófono activo", silencio ? "Los clips salen sin tu voz" : "Tu voz se graba en su pista", 2000);
        }

        void Medir()
        {
            if (actual == null || actual.Escritorio || midiendo) return;
            midiendo = true; var a = actual; cap.Detener();
            ThreadPool.QueueUserWorkItem(delegate
            {
                string mejor = "", err = null;
                try
                {
                    for (int i = 6; i > 0; i--) { Di("Vuelve al juego: empieza en " + i, "Quédate en una zona con acción"); Thread.Sleep(1000); }
                    Rendimiento.Comparar(a.Ventana, c, a.Nombre, delegate(string s) { Di(s, "No abras menús"); }, out mejor);
                }
                catch (Exception e) { err = e.Message; Registro.Log("Prueba: " + e); }
                aviso.BeginInvoke((Action)delegate
                {
                    midiendo = false; pausada = false;
                    if (mejor != "") c = Config.Editar(delegate(Config x) { x.GraficaMedida = mejor; });
                    if (File.Exists(Config.Ruta)) fecha = File.GetLastWriteTimeUtc(Config.Ruta);
                    Decir(mejor != "" ? "Conviene más: " + Nom(mejor) : "No se pudo medir", err ?? "Resultados en pruebas.txt", 6000);
                });
            });
        }
        void Di(string t, string d) { aviso.BeginInvoke((Action)delegate { aviso.Mostrar(t, d, actual != null ? actual.Ventana : IntPtr.Zero, 11000); }); }
        public static string Nom(string g) { return g == "nvidia" ? "NVIDIA" : g == "intel" ? "Intel" : g == "amd" ? "AMD" : g; }

        void Menu(ContextMenuStrip m)
        {
            m.Items.Clear();
            m.Items.Add(new ToolStripMenuItem(actual == null ? "Esperando un juego" : actual.Nombre + (pausada ? " (minimizado)" : "")) { Enabled = false });
            m.Items.Add(new ToolStripSeparator());
            Item(m, "Guardar clip\t" + c.TeclaClip, GuardarClip, actual != null);
            Item(m, (silencio ? "Activar micrófono" : "Silenciar micrófono") + "\t" + c.TeclaMic, Silenciar, true);
            Item(m, "Abrir carpeta de clips", delegate { Directory.CreateDirectory(c.Carpeta); Process.Start("explorer.exe", "\"" + c.Carpeta + "\""); }, true);
            m.Items.Add(new ToolStripSeparator());
            if (actual != null && !actual.Escritorio)
            {
                Item(m, "Comparar gráficas en este juego", Medir, !midiendo);
                Item(m, "Esto no es un juego", delegate { string e = actual.Exe; Config.Editar(delegate(Config x) { x.Buscar(e).Ignorar = true; }); }, true);
            }
            else if (detector.UltimoExe != null)
            {
                string e = detector.UltimoExe, t = Nombres.DeTienda(e) ?? Nombres.DePrograma(e, detector.UltimoTitulo);
                Item(m, "Agregar como juego: " + t, delegate { Recordar(new Hallazgo { Exe = e, Nombre = t }); }, true);
            }
            Item(m, "Ajustes", AbrirAjustes, true);
            m.Items.Add(new ToolStripSeparator());
            Item(m, "Salir", delegate { Terminar(); ico.Visible = false; Registro.Log("Salir"); ExitThread(); }, true);
        }
        static void Item(ContextMenuStrip m, string s, Action a, bool si)
        {
            var p = s.Split('\t');
            var i = new ToolStripMenuItem(p[0].Replace("&", "&&")) { Enabled = si, ForeColor = Color.White, Padding = new Padding(0, 3, 0, 3) };
            if (p.Length > 1) i.ShortcutKeyDisplayString = p[1];
            i.Click += delegate { try { a(); } catch (Exception e) { Registro.Log("Menu: " + e); } }; m.Items.Add(i);
        }
        static void AbrirAjustes() { Process.Start(Application.ExecutablePath, "--ajustes"); }

        void Pintar()
        {
            bool claro = false;
            using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                if (k != null) claro = Convert.ToInt32(k.GetValue("SystemUsesLightTheme", 0)) == 1;
            Color t = claro ? Color.Black : Color.White;
            if (guardando) t = Color.FromArgb(120, t);
            using (var b = Icono.Dibujar(SystemInformation.SmallIconSize.Width, t, null, actual != null, silencio))
            {
                IntPtr h = b.GetHicon(); var viejo = ico.Icon;
                ico.Icon = (Icon)Icon.FromHandle(h).Clone(); Nativo.DestroyIcon(h);
                if (viejo != null) viejo.Dispose();
            }
            string s = "OpenClips: " + (actual == null ? "esperando un juego" : actual.Nombre) + (silencio ? " (sin micrófono)" : "");
            ico.Text = s.Length > 63 ? s.Substring(0, 63) : s;
        }

        class Oscuro : ToolStripProfessionalRenderer
        {
            public Oscuro() : base(new Colores()) { RoundedEdges = false; }
            protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
            { e.TextColor = e.Item.Enabled ? Color.White : Color.FromArgb(140, 140, 140); base.OnRenderItemText(e); }
            class Colores : ProfessionalColorTable
            {
                static readonly Color n = Color.FromArgb(16, 16, 16), s = Color.FromArgb(48, 48, 48);
                public override Color ToolStripDropDownBackground { get { return n; } }
                public override Color MenuBorder { get { return s; } }
                public override Color MenuItemBorder { get { return s; } }
                public override Color MenuItemSelected { get { return s; } }
                public override Color SeparatorDark { get { return s; } }
                public override Color SeparatorLight { get { return n; } }
                public override Color ImageMarginGradientBegin { get { return n; } }
                public override Color ImageMarginGradientMiddle { get { return n; } }
                public override Color ImageMarginGradientEnd { get { return n; } }
            }
        }
    }

    static class Programa
    {
        [STAThread]
        static int Main(string[] a)
        {
            if (a.Length == 2 && a[0] == "--icono") { Icono.GuardarIco(a[1]); return 0; }
            AppDomain.CurrentDomain.UnhandledException += delegate(object s, UnhandledExceptionEventArgs e) { Registro.Log("ERROR " + e.ExceptionObject); };
            bool ajustes = a.Length > 0 && a[0] == "--ajustes", libre;
            using (var m = new Mutex(true, ajustes ? "OpenClips.Ajustes" : "OpenClips.Bandeja", out libre))
            {
                if (!libre)
                {
                    if (!ajustes) Process.Start(Application.ExecutablePath, "--ajustes"); // abrirla otra vez muestra los ajustes
                    return 0;
                }
                if (ajustes) { Ajustes.Abrir(); return 0; }
                if (!Nativo.SetProcessDpiAwarenessContext(new IntPtr(-4))) Registro.Log("Sin DPI por monitor");
                Application.EnableVisualStyles();
                Application.ThreadException += delegate(object s, ThreadExceptionEventArgs e) { Registro.Log("ERROR " + e.Exception); };
                Application.Run(new Bandeja());
            }
            return 0;
        }
    }
}
