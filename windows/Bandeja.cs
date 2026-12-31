using System;
using System.Collections.Generic;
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
        readonly Timer seg = new Timer { Interval = 1000 }, rapido = new Timer { Interval = 35 }, niveles = new Timer { Interval = 60 }, cuenta = new Timer { Interval = 100 };
        readonly Contador contador = new Contador(); readonly System.Diagnostics.Stopwatch llevo = new System.Diagnostics.Stopwatch();
        readonly Nativo.WinEventProc gancho;
        Nueva nueva; AvisoNueva cuadro; bool avisarNueva, pedida, bajando, descargada, buscando; DateTime revisar = DateTime.UtcNow.AddSeconds(8);
        public bool Reemplazar; // on exit, switch to the downloaded version
        Hallazgo actual; bool pausada, silencio, guardando, midiendo, cerrando, pendiente; uint pidJuego; int sinVentana, vuelve; Nativo.RECT tam, medida;
        int ultClip, ultMic, ultGrabar, ultFoto; bool abajoClip, abajoMic, abajoGrabar, abajoFoto;
        EventWaitHandle pedirClip, pedirCerrar, pedirGrabar, pedirDetener; RegisteredWaitHandle esperaClip, esperaCerrar, esperaGrabar, esperaDetener; int porGrabar; int sinSenal, sinAudio;
        Grabacion grab; // continuous recording in progress or closing
        Tecla tClip, tMic, tGrabar, tFoto;

        public Bandeja(bool actualizado, bool fallo)
        {
            var h = aviso.Handle; // creates the window on this thread
            cap.AlEmpezar = delegate(double t0, double atraso, bool cero) { reloj.Continuar(t0, atraso, cero); foreach (var f in Todas()) f.Pista.Continuar(t0, atraso, cero); };
            var m = new ContextMenuStrip { ShowImageMargin = false, Renderer = new Oscuro(), BackColor = Color.FromArgb(16, 16, 16), ForeColor = Color.White };
            m.Opening += delegate { Menu(m); };
            ico.ContextMenuStrip = m; ico.Visible = true;
            ico.DoubleClick += delegate { AbrirAjustes(); };
            Menu(m); Pintar();
            teclas.Al = Pulsada; PonerTeclas(true);
            gancho = delegate { Reanudar(); Intentar(false); };
            Nativo.SetWinEventHook(3, 3, IntPtr.Zero, gancho, 0, 0, 0);
            Nativo.SetWinEventHook(0x17, 0x17, IntPtr.Zero, gancho, 0, 0, 0); // window restored
            seg.Tick += delegate { Cada(); }; seg.Start();
            niveles.Tick += delegate { Niveles(); };
            cuenta.Tick += delegate { Contar(); };
            rapido.Tick += delegate
            {
                if (pausada) Reanudar();
                bool a = tClip.Presionada(), b = tMic.Presionada(), d = tGrabar.Presionada(), f = tFoto.Presionada();
                if (a && !abajoClip) Pulsada(1); if (b && !abajoMic) Pulsada(2); if (d && !abajoGrabar) Pulsada(3); if (f && !abajoFoto) Pulsada(4);
                abajoClip = a; abajoMic = b; abajoGrabar = d; abajoFoto = f;
            };
            ThreadPool.QueueUserWorkItem(delegate { try { Captura.Disponibles(); } catch (Exception e) { Registro.Log(e.ToString()); } });
            if (File.Exists(Config.Ruta)) fecha = File.GetLastWriteTimeUtc(Config.Ruta);
            // "OpenClips.exe --guardar" wakes this event.
            pedirClip = new EventWaitHandle(false, EventResetMode.AutoReset, Actualizador.Prefijo + "Guardar");
            esperaClip = ThreadPool.RegisterWaitForSingleObject(pedirClip, delegate { try { aviso.BeginInvoke((Action)delegate { Pulsada(1); }); } catch (InvalidOperationException) { } }, null, -1, false);
            // "--grabar" and "--detener", from OpenCapture's record button. Two separate orders, so the two apps can't end up reversed.
            pedirGrabar = new EventWaitHandle(false, EventResetMode.AutoReset, Actualizador.Prefijo + "Grabar");
            esperaGrabar = ThreadPool.RegisterWaitForSingleObject(pedirGrabar, delegate { try { aviso.BeginInvoke((Action)delegate { porGrabar = 10; GrabarConsola(); }); } catch (InvalidOperationException) { } }, null, -1, false);
            pedirDetener = new EventWaitHandle(false, EventResetMode.AutoReset, Actualizador.Prefijo + "Detener");
            esperaDetener = ThreadPool.RegisterWaitForSingleObject(pedirDetener, delegate { try { aviso.BeginInvoke((Action)delegate { porGrabar = 0; if (grab != null && actual != null && actual.Consola) Grabar(); }); } catch (InvalidOperationException) { } }, null, -1, false);
            // "--cerrar", from the installer.
            pedirCerrar = new EventWaitHandle(false, EventResetMode.AutoReset, Actualizador.Prefijo + "Cerrar");
            esperaCerrar = ThreadPool.RegisterWaitForSingleObject(pedirCerrar, delegate { try { aviso.BeginInvoke((Action)delegate { Salir(false); }); } catch (InvalidOperationException) { } }, null, -1, true);
#if !PRUEBA
            Actualizador.Anotar();
#endif
            Consola.Presentarse(); FuenteAudio.Calentar();
            Registro.Log("OpenClips listo, version " + Actualizador.Numero);
            if (Actualizador.Estado != "pedida") Actualizador.Estado = "";
            if (actualizado || fallo)
            {
                var ya = new Timer { Interval = 3000 }; // three seconds running: this version can be trusted now
                ya.Tick += delegate
                {
                    ya.Dispose(); if (actualizado) Actualizador.Funciona();
                    if (actualizado) Decir(Txt.T("OpenClips se actualizó"), Txt.T("Ya tienes la versión {0}", Actualizador.Numero), 4000);
                    else Decir(Txt.T("No se pudo actualizar"), Txt.T("Sigues con la versión que ya tenías"), 6000);
                };
                ya.Start();
            }
            if (!File.Exists(Config.Ruta)) { Config.Editar(delegate { }); AbrirAjustes(); } // first time: make it clear that it is open
        }

        void Decir(string t, string d, int ms) { if (c.Avisos) aviso.Mostrar(t, d, actual != null ? actual.Ventana : IntPtr.Zero, ms); }

        void PonerTeclas(bool avisar)
        {
            tClip = Tecla.Leer(c.TeclaClip); tMic = Tecla.Leer(c.TeclaMic); tGrabar = Tecla.Leer(c.TeclaGrabar); tFoto = Tecla.Leer(c.TeclaFoto);
            // Right after updating, the previous version takes a few seconds to release them: retry before warning.
            for (int i = 0; i < faltan.Length; i++) faltan[i] = true;
            avisarTeclas = avisar; intentosTeclas = 0; FaltanTeclas();
        }
        readonly bool[] faltan = new bool[4]; bool avisarTeclas; int intentosTeclas;
        void FaltanTeclas()
        {
            var s = new[] { c.TeclaClip, c.TeclaMic, c.TeclaGrabar, c.TeclaFoto }; string mal = null;
            for (int i = 0; i < faltan.Length; i++) if (faltan[i]) { faltan[i] = !teclas.Poner(i + 1, s[i]); if (faltan[i]) mal = mal ?? s[i]; }
            intentosTeclas++;
            if (mal == null) { if (intentosTeclas > 1) Registro.Log("Teclas listas"); return; }
            if (intentosTeclas != 1 && intentosTeclas != 10) return;
            Registro.Log("Tecla ocupada por otro programa: " + mal);
            if (avisarTeclas && intentosTeclas == 10) Decir(Txt.T("{0} no va a funcionar", mal), Txt.T("Otro programa ya usa esa tecla. Elige otra en Ajustes"), 5000);
        }

        void Pulsada(int id)
        {
            int n = Environment.TickCount; // the same key press can arrive by two routes
            if (id == 1) { if (n - ultClip < 700 && ultClip != 0) return; ultClip = n; GuardarClip(); }
            else if (id == 3) { if (n - ultGrabar < 700 && ultGrabar != 0) return; ultGrabar = n; Grabar(); }
            else if (id == 4) { if (n - ultFoto < 400 && ultFoto != 0) return; ultFoto = n; TomarFoto(); }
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
                if (Array.IndexOf(faltan, true) >= 0) FaltanTeclas();
                if (midiendo) return;
                Actualizacion();
                if (Reemplazar) return;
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
                RevisarConsola(); RevisarAudio(); if (porGrabar > 0) GrabarConsola(); Avisar();
                bool ve = actual != null && !pausada && Medidor.Pedido; if (ve != niveles.Enabled) { FuenteAudio.Medir = ve; niveles.Enabled = ve; }
                Intentar(true);
                if (actual == null && c.Escritorio && !guardando)
                    Empezar(new Hallazgo { Ventana = Nativo.GetDesktopWindow(), Nombre = Txt.T("Escritorio"), Escritorio = true });
            }
            catch (Exception e) { Registro.Log("Ciclo: " + e); }
        }

        bool Jugando { get { return actual != null && !actual.Escritorio; } }

        // Every second: checks once a day, notifies outside the game and never restarts in the middle of one.
        void Actualizacion()
        {
            if (Actualizador.Estado == "pedida") { pedida = true; Actualizador.Estado = Jugando ? "juego" : "descargando"; }
            if (Jugando && cuadro != null) { cuadro.Close(); avisarNueva = true; }
            if (!buscando && !bajando && !descargada && (pedida && nueva == null || c.BuscarNuevas && DateTime.UtcNow > revisar))
            {
                buscando = true;
                ThreadPool.QueueUserWorkItem(delegate
                {
                    Nueva n = null; bool bien = true;
                    try { n = Actualizador.Buscar(); } catch (Exception e) { bien = false; Registro.Log("Buscar version: " + e.Message); }
                    aviso.BeginInvoke((Action)delegate
                    {
                        buscando = false; revisar = DateTime.UtcNow.AddHours(bien ? 24 : 1);
                        if (n != null) { Registro.Log("Hay version nueva: " + n.Version); nueva = n; avisarNueva = !pedida; }
                        else if (pedida) NoSePudo();
                    });
                });
            }
            if (Jugando || guardando || grab != null) return;
            if (avisarNueva && nueva != null && !pedida)
            {
                avisarNueva = false; if (cuadro != null) cuadro.Close();
                cuadro = new AvisoNueva(nueva.Version, Actualizar); cuadro.FormClosed += delegate { cuadro = null; }; cuadro.Show();
            }
            if (descargada) { Reemplazar = true; Terminar(); teclas.DestroyHandle(); esperaClip.Unregister(null); pedirClip.Dispose(); esperaCerrar.Unregister(null); pedirCerrar.Dispose(); esperaGrabar.Unregister(null); pedirGrabar.Dispose(); esperaDetener.Unregister(null); pedirDetener.Dispose(); Consola.Callar(); // releases the keys for the new version
                ico.Visible = false; Registro.Log("Cambio a la version " + nueva.Version); ExitThread(); return; }
            if (pedida && nueva != null && !bajando)
            {
                bajando = true; Actualizador.Estado = "descargando"; var n = nueva; if (cuadro != null) cuadro.Close();
                Decir(Txt.T("Actualizando OpenClips"), Txt.T("Se va a cerrar y abrir solo"), 15000);
                ThreadPool.QueueUserWorkItem(delegate
                {
                    bool bien = true, firma = false;
                    try { Actualizador.Descargar(n); } catch (Exception e) { bien = false; firma = e is FirmaMala; Registro.Log("Descargar: " + e.Message); }
                    aviso.BeginInvoke((Action)delegate { bajando = false; if (bien) descargada = true; else NoSePudo(firma); });
                });
            }
        }
        void Actualizar()
        {
            pedida = true;
            if (!Jugando && grab != null) Decir(Txt.T("Se actualiza cuando termines de grabar"), "", 3000);
            if (Jugando) { Actualizador.Estado = "juego"; Decir(Txt.T("Se actualiza cuando cierres el juego"), Txt.T("Así no pierdes lo que llevas grabado"), 3000); }
        }
        void NoSePudo(bool firma = false)
        {
            pedida = false; nueva = null; Actualizador.Estado = firma ? "firma" : "error"; // it is looked up again on the next attempt
            if (firma) Decir(Txt.T("Actualización bloqueada"), Txt.T("No trae la firma de OpenClips. No se instaló nada"), 10000);
            else Decir(Txt.T("No se pudo actualizar"), Txt.T("Sigues con la versión que ya tenías"), 6000);
        }

        void Pausar() { reloj.Pausar(); foreach (var f in Todas()) f.Pista.Pausar(); }

        // ---- Audio channels ----
        class Abierto { public Canal Canal; public FuenteAudio Fuente; }
        readonly List<Abierto> abiertos = new List<Abierto>(); // also read from the capture thread
        readonly PistaAudio reloj = new PistaAudio();          // no sound: remembers the clock for channels opened halfway
        List<FuenteAudio> Todas() { lock (abiertos) return abiertos.ConvertAll(delegate(Abierto x) { return x.Fuente; }); }
        FuenteAudio Fuente(string id) { lock (abiertos) { var x = abiertos.Find(delegate(Abierto y) { return y.Canal.Id == id; }); return x != null ? x.Fuente : null; } }

        FuenteAudio Abrir(Canal k)
        {
            string n = k.Id == "mic" ? "microfono" : k.EsFijo() ? k.Id : "extra " + k.Nombre; FuenteAudio f;
            if (k.Tipo == "mic") f = new FuenteAudio(n, null, delegate { return k.Fuente; });
            else if (k.Tipo == "juego") f = new FuenteAudio(n, delegate { return actual != null && actual.Escritorio ? PidExcluido() : pidJuego; }, null)
                { Excluir = actual.Escritorio, Linea = delegate { var a = actual; return a != null ? a.Linea : null; } };
            else if (k.Tipo == "voz") f = new FuenteAudio(n, delegate { return Nativo.Raiz(c.ProgramasDeVoz); }, null);
            else if (k.Tipo == "dispositivo") f = new FuenteAudio(n, null, null) { Aparato = delegate { return Microfonos.Conectado(k.Fuente, k.Origen); } };
            else if (k.Tipo == "programa") { var p = new List<string> { k.Fuente }; f = new FuenteAudio(n, delegate { return Nativo.Raiz(p); }, null); }
            else { uint yo = (uint)Process.GetCurrentProcess().Id; f = new FuenteAudio(n, delegate { return yo; }, null) { Excluir = true }; } // everything except the app's own sounds
            f.Silencio = k.Id == "mic" && silencio;
            return f;
        }

        // Leaves open exactly the channels in the settings. During a recording it waits: its tracks can't change halfway.
        void Canales(bool ya = false)
        {
            if (actual == null || grab != null || guardando && !ya) return; // nor while a clip is being saved from them
            foreach (var x in abiertos.ToArray())
            {
                var k = c.De(x.Canal.Id); if (k != null && k.Activo && k.Tipo == x.Canal.Tipo && k.Fuente == x.Canal.Fuente) continue;
                lock (abiertos) abiertos.Remove(x); x.Fuente.Parar();
            }
            foreach (var k in c.Canales)
            {
                if (!k.Activo || Fuente(k.Id) != null) continue;
                var x = new Abierto { Canal = k, Fuente = Abrir(k) };
                lock (abiertos) { abiertos.Add(x); x.Fuente.Pista.Como(reloj); }
                x.Fuente.Iniciar(c.Segundos + 20);
            }
        }
        // What the clip would get: with the channel's volume already applied.
        void Niveles()
        {
            var l = new List<KeyValuePair<string, double>>();
            foreach (var k in c.Canales) { var f = Fuente(k.Id); if (f != null) l.Add(new KeyValuePair<string, double>(k.Id, f.TomarPico() * k.Volumen / 100)); }
            try { Medidor.Escribir(l); } catch (Exception e) { niveles.Stop(); Registro.Log("Medidor: " + e.Message); }
        }
        void CerrarCanales() { var l = Todas(); lock (abiertos) abiertos.Clear(); foreach (var f in l) f.Parar(); }

        // What goes into the clip, with the current names and volumes.
        List<Entrada> Entradas()
        {
            var l = new List<Entrada>(); var j = c.De("juego");
            // Without a game, the game track already has everything that plays: adding another one to the mix would double it.
            bool todo = actual != null && actual.Escritorio && j.Activo && j.Mezcla && j.Tipo == "juego";
            foreach (var k in c.Canales)
            {
                var f = Fuente(k.Id); if (f == null) continue;
                bool repetido = todo && !k.EsFijo() && !(k.Tipo == "dispositivo" && !Microfonos.EsSalida(k.Fuente));
                l.Add(new Entrada { Nombre = k.Titulo(), Audio = f.Pista, Volumen = k.Volumen, Mezcla = k.Mezcla && !repetido });
            }
            return l;
        }

        // When returning to the game, it doesn't wait for the next second.
        void Reanudar()
        {
            try
            {
                if (midiendo || !pausada || actual == null || actual.Escritorio || !Nativo.IsWindow(actual.Ventana) || Nativo.IsIconic(actual.Ventana)) return;
                // While being restored, the window goes through odd sizes: wait until it gets its own back.
                Nativo.RECT r; Nativo.GetClientRect(actual.Ventana, out r);
                int n = Environment.TickCount; if (vuelve == 0) vuelve = n;
                bool igual = r.R == tam.R && r.B == tam.B;
                if (!igual && (n - vuelve < 2500 || r.R < 320 || r.B < 180)) return;
                pausada = false; vuelve = 0; cap.Iniciar(actual.Ventana, c, true);
            }
            catch (Exception e) { Registro.Log("Reanudar: " + e); }
        }

        // On the desktop, all sound is recorded except Discord, which has its own track.
        uint PidExcluido() { var v = c.De("voz"); uint d = Nativo.Raiz(v.Tipo == "programa" ? new List<string> { v.Fuente } : c.ProgramasDeVoz); return d != 0 ? d : (uint)Process.GetCurrentProcess().Id; }

        void Recargar()
        {
            var v = c; c = Config.Cargar();
            if (v.TeclaClip != c.TeclaClip || v.TeclaMic != c.TeclaMic || v.TeclaGrabar != c.TeclaGrabar || v.TeclaFoto != c.TeclaFoto) PonerTeclas(true);
            if (v.Idioma != c.Idioma) Pintar();
            if (actual == null) return;
            var j = actual.Escritorio ? null : c.Buscar(actual.Exe);
            if (j != null) { if (j.Ignorar) { Terminar(); return; } actual.Nombre = j.Nombre; }
            if (v.Segundos == c.Segundos) Canales();
            if (grab != null) { if (v.Segundos != c.Segundos || v.FirmaVideo() != c.FirmaVideo()) pendiente = true; } // applied when the recording ends
            else if (v.Segundos != c.Segundos) { var a = actual; Terminar(); Empezar(a); }
            else if (v.FirmaVideo() != c.FirmaVideo()) { cap.Bufer.Vaciar(); if (!pausada) cap.Iniciar(actual.Ventana, c, true); }
        }

        void Intentar(bool tic)
        {
            if (midiendo || grab != null && actual != null && actual.Escritorio) return; // don't cut a desktop recording
            try
            {
                var h = detector.Revisar(c, tic);
                if (h == null) return;
                if (actual != null && h.Pid == actual.Pid && h.Consola && actual.Consola && h.Ventana != actual.Ventana)
                {
                    if (grab != null && Nativo.IsWindow(actual.Ventana)) return; // another OpenCapture window: don't cut the recording
                }
                else if (actual != null && h.Pid == actual.Pid)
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

        // If the game's sound doesn't open, it is almost always a pending antivirus permission.
        void RevisarAudio()
        {
            var j = Fuente("juego"); if (actual == null || pausada || j == null || c.De("juego").Tipo != "juego" || j.Estado == "ok") { sinAudio = 0; return; }
            if (++sinAudio != 8) return;
            Registro.Log("El audio del juego no abre");
            Decir(Txt.T("Tus clips van a salir sin el sonido del juego"), Txt.T("Revisa si tu antivirus está pidiendo permiso para OpenClips"), 8000);
        }

        // OpenCapture changed presets or lost its signal.
        void RevisarConsola()
        {
            if (actual == null || !actual.Consola) return;
            var o = Consola.Leer(actual.Ventana); if (o == null) return;
            actual.Linea = o.Audio;
            sinSenal = o.ConSenal ? 0 : sinSenal + 1;
            if (sinSenal > 10 && grab == null) { Terminar(); return; }
            if (string.Equals(o.Clave, actual.Exe, StringComparison.OrdinalIgnoreCase)) return;
            var j = c.Buscar(o.Clave);
            if (j != null && j.Ignorar) { Terminar(); return; }
            actual.Exe = o.Clave; actual.Nombre = j != null ? j.Nombre : o.Nombre;
            if (j == null) Recordar(actual);
            Registro.Log("OpenCapture cambio a: " + actual.Nombre); Pintar();
            Decir(Txt.T("Grabando {0}", actual.Nombre), Txt.T("Presiona {0} para guardar un clip", c.TeclaClip), 3000);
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
            actual = h; pidJuego = h.Pid; pausada = false; sinSenal = 0;
            Registro.Log(h.Escritorio ? "Grabando el escritorio" : "Juego: " + h.Nombre + " (" + h.Exe + ", proceso " + h.Pid + ")");
            cap.SoloMonitor = h.Escritorio; cap.SoloVentana = h.Consola;
            if (h.Escritorio) latido.Encender(); else latido.Apagar();
            cap.Iniciar(h.Ventana, c, true);
            CerrarCanales(); Canales(true);
            rapido.Start(); Pintar();
            if (!h.Escritorio) Decir(Txt.T("Grabando {0}", h.Nombre), Txt.T(silencio ? "Presiona {0} para guardar un clip. Tu micrófono está silenciado" : "Presiona {0} para guardar un clip", c.TeclaClip), 3000);
        }

        void Terminar()
        {
            if (actual == null) return;
            Registro.Log("Fin de " + actual.Nombre);
            rapido.Stop(); latido.Apagar(); cap.Detener();
            if (grab != null) { cerrando = true; grab.Rematar(); } // before releasing the buffer
            actual = null;
            if (!guardando) Soltar();
            Pintar();
        }
        void Soltar() { cap.Bufer.Vaciar(); CerrarCanales(); GC.Collect(); }

        void GuardarClip()
        {
            if (guardando || midiendo) return;
            if (actual == null) { Decir(Txt.T("No hay ningún juego abierto"), Txt.T("Si quieres clips sin jugar, actívalo en Ajustes"), 2500); return; }
            guardando = true; Pintar(); Registro.Log("Guardando clip" + (pausada ? " (minimizado)" : ""));
            var cfg = c; string nombre = actual.Nombre; var pistas = Entradas();
            // Immediate response: writing the file takes time, but the moment is already captured.
            Decir(Txt.T("Guardando clip..."), nombre, 15000);
            if (c.Sonido) Aviso.Sonar(c.Tono);
            ThreadPool.QueueUserWorkItem(delegate
            {
                string f = null, err = null;
                try { Thread.Sleep(350); f = Clip.Guardar(cap.Bufer, pistas, nombre, cfg); if (f == null) err = Txt.T("Apenas empezó a grabar. Espera unos segundos"); }
                catch (Exception e) { err = e.Message; Registro.Log("Guardar: " + e); }
                aviso.BeginInvoke((Action)delegate
                {
                    guardando = false; Pintar();
                    if (cfg.Sonido && err != null) Aviso.Sonar("error");
                    if (err == null) Guardado(f, nombre, cfg); else Decir(Txt.T("No se pudo guardar el clip"), err.Length > 90 ? err.Substring(0, 90) : err, 5000);
                    if (actual == null) Soltar(); else Canales();
                });
            });
        }

        void TomarFoto()
        {
            if (actual == null) { Decir(Txt.T("No hay ningún juego abierto"), Txt.T("Si quieres fotos sin jugar, activa Grabar también sin juego en Ajustes"), 3000); return; }
            if (pausada) { Decir(Txt.T("No se pudo tomar la foto"), Txt.T("El juego está minimizado"), 3000); return; }
            var t = DateTime.Now; var b = FotoJuego.DePantalla(actual.Ventana, actual.Escritorio); // first of all: the moment passes
            var cfg = c; string nombre = actual.Nombre;
            if (c.Sonido) Aviso.Sonar(c.Tono);
            ThreadPool.QueueUserWorkItem(delegate
            {
                string f = null, err = null;
                try { f = FotoJuego.Guardar(b, cap.Bufer, nombre, cfg, t); if (f == null) err = Txt.T("Apenas empezó a grabar. Espera unos segundos"); }
                catch (Exception e) { err = e.Message; Registro.Log("Foto: " + e); }
                finally { if (b != null) b.Dispose(); }
                try
                {
                    aviso.BeginInvoke((Action)delegate
                    {
                        if (err != null) { if (cfg.Sonido) Aviso.Sonar("error"); Decir(Txt.T("No se pudo tomar la foto"), err.Length > 90 ? err.Substring(0, 90) : err, 5000); }
                        else if (!Disco.Dentro(f, cfg.Carpeta)) Decir(Txt.T("Foto guardada en otra carpeta"), Txt.T("No se pudo usar {0}. Quedó en {1}", Corta(cfg.Carpeta), Corta(new Config().Carpeta)), 9000);
                        else Decir(Txt.T("Foto guardada"), nombre, 2200);
                    });
                }
                catch (InvalidOperationException) { } // the app has already closed
            });
        }
        // From the menu: waits for it to disappear, so it doesn't come out in the picture.
        void FotoDelMenu() { var t = new Timer { Interval = 400 }; t.Tick += delegate { t.Dispose(); TomarFoto(); }; t.Start(); }

        // The clip's notice: also says if it had to go somewhere else or if the disk is filling up (at most once an hour).
        DateTime avisoEspacio;
        void Guardado(string f, string nombre, Config cfg)
        {
            if (!Disco.Dentro(f, cfg.Carpeta)) { Decir(Txt.T("Clip guardado en otra carpeta"), Txt.T("No se pudo usar {0}. Quedó en {1}", Corta(cfg.Carpeta), Corta(new Config().Carpeta)), 9000); return; }
            long l = Disco.Libre(cfg.Carpeta);
            if (l >= 0 && l < 5000000000L && DateTime.UtcNow > avisoEspacio) { avisoEspacio = DateTime.UtcNow.AddHours(1); Decir(Txt.T("Clip guardado"), Txt.T("Solo quedan {0} GB en el disco", Disco.Gb(l)), 5000); }
            else Decir(Txt.T("Clip guardado"), nombre, 2200);
        }
        static string Corta(string s) { return s.Length > 34 ? s.Substring(0, 3) + "..." + s.Substring(s.Length - 28) : s; }

        // OpenCapture asked to record. Only its window is recorded: if it isn't the current one yet, it waits a few seconds for it.
        void GrabarConsola()
        {
            if (grab != null && !cerrando) { porGrabar = 0; return; }
            if (grab == null && !midiendo && !pausada && cap.Activa && actual != null && actual.Consola) { porGrabar = 0; Grabar(); return; }
            if (--porGrabar > 0) return;
            Registro.Log("OpenCapture pidio grabar, pero su ventana no esta lista");
            Decir(Txt.T("No se pudo grabar"), Txt.T("OpenClips no detecta la consola en OpenCapture"), 5000);
        }
        // Tells OpenCapture what is going on, so its button matches the key.
        void Avisar() { Consola.Avisar(actual, grab == null ? "no" : cerrando ? "saving" : "yes", pausada); }

        // One key to start and the same one to stop.
        void Grabar()
        {
            if (grab != null) { if (!cerrando) { cerrando = true; Decir(Txt.T("Guardando grabación..."), "", 15000); grab.Detener(); Avisar(); } return; }
            if (midiendo) return;
            if (actual == null) { Decir(Txt.T("No hay ningún juego abierto"), Txt.T("Si quieres grabar sin jugar, actívalo en Ajustes"), 2500); return; }
            string nombre = actual.Nombre; cerrando = false; Registro.Log("Empieza grabacion continua");
            if (Disco.Donde(c.Carpeta, Disco.Reserva + 500000000).Count == 0) { Registro.Log("Sin espacio para grabar"); if (c.Sonido) Aviso.Sonar("error"); Decir(Txt.T("No hay espacio para grabar"), Txt.T("Libera espacio o elige otra carpeta en Ajustes"), 6000); return; }
            var g = grab = new Grabacion(cap.Bufer, Entradas(), nombre, c);
            g.PocoEspacio = delegate(int min) { Registro.Log("Queda espacio para unos " + min + " min"); try { aviso.BeginInvoke((Action)delegate { Decir(Txt.T("Se está acabando el espacio en el disco"), Txt.T("Queda para unos {0} min de grabación", min), 6000); }); } catch (InvalidOperationException) { } };
            var cfg = c; bool sonido = c.Sonido; string tono = c.Tono;
            g.AlTerminar = delegate
            {
                try
                {
                    aviso.BeginInvoke((Action)delegate
                    {
                        grab = null; cerrando = false; Pintar(); Canales();
                        if (pendiente && actual != null && !guardando) { var x = actual; Terminar(); Empezar(x); } pendiente = false;
                        if (g.Error != null) { if (sonido) Aviso.Sonar("error"); Decir(g.Partes > 0 ? Txt.T("La grabación se detuvo") : Txt.T("No se pudo grabar"), g.Error.Length > 90 ? g.Error.Substring(0, 90) : g.Error, 6000); }
                        else if (g.Partes == 0) Decir(Txt.T("No se pudo grabar"), Txt.T("Apenas empezó a grabar. Espera unos segundos"), 5000);
                        else { if (sonido) Aviso.Sonar(tono); if (g.Otra != null) Decir(Txt.T("Grabación guardada en otra carpeta"), Txt.T("No se pudo usar {0}. Quedó en {1}", Corta(cfg.Carpeta), Corta(g.Otra)), 9000); else Decir(Txt.T("Grabación guardada"), nombre + ", " + Reloj(g.Segundos), 3000); }
                    });
                }
                catch (InvalidOperationException) { } // the app has already closed
            };
            llevo.Restart(); cuenta.Start();
            if (sonido) Aviso.Sonar(tono);
            Pintar(); Decir(Txt.T("Empezó la grabación"), Txt.T("Presiona {0} para detenerla", c.TeclaGrabar), 3000);
        }
        // Time on screen. It stops while the game is minimized, as the recording does.
        void Contar()
        {
            if (grab == null || cerrando || actual == null) { cuenta.Stop(); llevo.Stop(); contador.Hide(); return; }
            if (pausada) llevo.Stop(); else llevo.Start();
            if (c.Contador) contador.Poner(Reloj(Math.Floor(llevo.Elapsed.TotalSeconds)), pausada, actual.Ventana); else contador.Hide();
        }
        static string Reloj(double s) { var t = TimeSpan.FromSeconds(s); return t.TotalHours >= 1 ? (int)t.TotalHours + t.ToString("\\:mm\\:ss") : t.ToString("m\\:ss"); }

        void Silenciar()
        {
            silencio = !silencio; var f = Fuente("mic"); if (f != null) f.Silencio = silencio; Pintar();
            Registro.Log("Microfono " + (silencio ? "silenciado" : "activo"));
            Decir(silencio ? Txt.T("Micrófono silenciado") : Txt.T("Micrófono encendido"), silencio ? Txt.T("Tu voz no se va a grabar") : Txt.T("Tu voz ya se está grabando"), 2000);
        }

        void Medir()
        {
            if (actual == null || actual.Escritorio || midiendo || grab != null) return;
            midiendo = true; var a = actual; cap.Detener();
            ThreadPool.QueueUserWorkItem(delegate
            {
                string mejor = "", err = null;
                try
                {
                    for (int i = 6; i > 0; i--) { Di(Txt.T("Vuelve al juego, empiezo en {0}", i), Txt.T("Sigue jugando normal, de preferencia con acción")); Thread.Sleep(1000); }
                    Rendimiento.Comparar(a.Ventana, c, a.Nombre, delegate(string s) { Di(s, Txt.T("No abras menús ni pauses el juego")); }, out mejor);
                }
                catch (Exception e) { err = e.Message; Registro.Log("Prueba: " + e); }
                aviso.BeginInvoke((Action)delegate
                {
                    midiendo = false; pausada = false;
                    if (mejor != "") c = Config.Editar(delegate(Config x) { x.GraficaMedida = mejor; });
                    if (File.Exists(Config.Ruta)) fecha = File.GetLastWriteTimeUtc(Config.Ruta);
                    Decir(mejor != "" ? Txt.T("Te conviene grabar con {0}", Nom(mejor)) : Txt.T("No se pudo hacer la prueba"), err ?? Txt.T("Los números están en pruebas.txt"), 6000);
                });
            });
        }
        void Di(string t, string d) { aviso.BeginInvoke((Action)delegate { aviso.Mostrar(t, d, actual != null ? actual.Ventana : IntPtr.Zero, 11000); }); }
        public static string Nom(string g) { return g == "nvidia" ? "NVIDIA" : g == "intel" ? "Intel" : g == "amd" ? "AMD" : g == "cpu" ? Txt.T("Procesador") : g; }

        void Menu(ContextMenuStrip m)
        {
            m.Items.Clear();
            m.Items.Add(new ToolStripMenuItem(actual == null ? Txt.T("Esperando a que abras un juego") : actual.Escritorio ? Txt.T("Grabando el escritorio") : Txt.T(pausada ? "En pausa: {0}" : "Grabando {0}", actual.Nombre)) { Enabled = false });
            m.Items.Add(new ToolStripSeparator());
            Item(m, Txt.T("Guardar clip") + "\t" + c.TeclaClip, GuardarClip, actual != null);
            Item(m, Txt.T("Tomar foto") + "\t" + c.TeclaFoto, FotoDelMenu, actual != null && !pausada);
            Item(m, (grab == null ? Txt.T("Empezar a grabar") : Txt.T("Detener grabación, {0}", Reloj(grab.Segundos))) + "\t" + c.TeclaGrabar, Grabar, actual != null && !cerrando);
            Item(m, (silencio ? Txt.T("Encender micrófono") : Txt.T("Silenciar micrófono")) + "\t" + c.TeclaMic, Silenciar, true);
            Item(m, Txt.T("Ver mis clips"), delegate { Directory.CreateDirectory(c.Carpeta); Process.Start("explorer.exe", "\"" + c.Carpeta + "\""); }, true);
            m.Items.Add(new ToolStripSeparator());
            if (actual != null && !actual.Escritorio)
            {
                Item(m, Txt.T("Probar qué gráfica graba mejor"), Medir, !midiendo && grab == null);
                Item(m, Txt.T("Esto no es un juego, no lo grabes"), delegate { string e = actual.Exe; Config.Editar(delegate(Config x) { x.Buscar(e).Ignorar = true; }); }, true);
            }
            else if (detector.UltimoExe != null && Nativo.IsWindow(detector.UltimaVentana)) // only if it is still open
            {
                string e = detector.UltimoExe, t = Nombres.DeTienda(e) ?? Nombres.DePrograma(e, detector.UltimoTitulo);
                Item(m, Txt.T("Grabar este programa: {0}", t.Length > 40 ? t.Substring(0, 40).Trim() + "..." : t), delegate { Recordar(new Hallazgo { Exe = e, Nombre = t }); }, true);
            }
            if (nueva != null) Item(m, Txt.T("Actualizar a la versión {0}", nueva.Version), Actualizar, !pedida);
            Item(m, Consola.Instalada != null ? Txt.T("Abrir OpenCapture") : Txt.T("¿Juegas en consola? Usa OpenCapture"), Consola.Abrir, true);
            Item(m, Txt.T("Ajustes"), AbrirAjustes, true);
            m.Items.Add(new ToolStripSeparator());
            Item(m, Txt.T("Salir"), delegate { Salir(true); }, true);
        }
        // "todo": also the settings window. Whoever asks with "--cerrar" closes it by itself, and must not be closed.
        void Salir(bool todo) { seg.Stop(); niveles.Stop(); cuenta.Stop(); contador.Hide(); var g = grab; Terminar(); ico.Visible = false; if (g != null) g.Esperar(60000); Consola.Callar(); if (todo) Actualizador.CerrarOtros(); Registro.Log("Salir"); ExitThread(); }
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
            Avisar();
            Medidor.Ocupar(Jugando && !actual.Consola || grab != null); // a game in OpenCapture runs on the console, not on this PC
            bool claro = false;
            using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                if (k != null) claro = Convert.ToInt32(k.GetValue("SystemUsesLightTheme", 0)) == 1;
            Color t = claro ? Color.Black : Color.White;
            if (guardando) t = Color.FromArgb(120, t);
            using (var b = Icono.Dibujar(SystemInformation.SmallIconSize.Width, t, null, actual != null, silencio, grab != null))
            {
                IntPtr h = b.GetHicon(); var viejo = ico.Icon;
                ico.Icon = (Icon)Icon.FromHandle(h).Clone(); Nativo.DestroyIcon(h);
                if (viejo != null) viejo.Dispose();
            }
#if PRUEBA
            const string quien = "OCs Claude Test: ";
#else
            const string quien = "OpenClips: ";
#endif
            string s = quien + (actual == null ? Txt.T("esperando un juego") : actual.Nombre) + (silencio ? " (" + Txt.T("micrófono silenciado") + ")" : "");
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
            if (a.Length == 1 && a[0] == "--probar") return 0; // the previous version checks that this one opens
            if (a.Length > 0 && a[0] == "--cerrar") return Actualizador.Cerrar(a.Length > 1 ? a[1] : Application.ExecutablePath);
            if (a.Length > 0 && a[0] == "--guardar") // asks the copy already open for the clip; if there is none, does nothing
            {
                EventWaitHandle g;
                if (EventWaitHandle.TryOpenExisting(Actualizador.Prefijo + "Guardar", out g)) using (g) g.Set();
                return 0;
            }
            if (a.Length > 0 && (a[0] == "--grabar" || a[0] == "--detener")) // the same for a continuous recording; returns 3 if there is none open
            {
                EventWaitHandle g;
                if (!EventWaitHandle.TryOpenExisting(Actualizador.Prefijo + (a[0] == "--grabar" ? "Grabar" : "Detener"), out g)) return 3;
                using (g) g.Set();
                return 0;
            }
            if (a.Length == 2 && a[0] == "--icono") { Icono.GuardarIco(a[1]); return 0; }
            AppDomain.CurrentDomain.UnhandledException += delegate(object s, UnhandledExceptionEventArgs e) { Registro.Log("ERROR " + e.ExceptionObject); };
            bool ajustes = a.Length > 0 && a[0] == "--ajustes", libre;
            bool cambiar, actualizado = a.Length > 0 && a[0] == "--actualizado", fallo = a.Length > 0 && a[0] == "--fallo";
            using (var m = new Mutex(true, Actualizador.Prefijo + (ajustes ? "Ajustes" : "Bandeja"), out libre))
            {
                if (!libre)
                {
                    if (!ajustes) Process.Start(Application.ExecutablePath, "--ajustes"); // opening it again shows the settings
                    return 0;
                }
                if (ajustes) { Ajustes.Abrir(); return 0; }
                if (!Nativo.SetProcessDpiAwarenessContext(new IntPtr(-4))) Registro.Log("Sin DPI por monitor");
                Application.EnableVisualStyles();
                Application.ThreadException += delegate(object s, ThreadExceptionEventArgs e) { Registro.Log("ERROR " + e.Exception); };
                if (!Ffmpeg.Existe) // downloaded only OpenClips.exe
                {
                    Config.Cargar(); // sets the language
                    Registro.Log("Falta ffmpeg.exe junto a OpenClips.exe");
                    if (actualizado) Actualizador.Funciona(); // it opened fine: keep the previous version from removing it while it downloads
                    if (!Falta.Resolver()) return 0;
#if PRUEBA
                    if (Environment.GetEnvironmentVariable("OPENCLIPS_SOLO") == "falta") return 7;
#endif
                }
                if (a.Length > 1 && a[1] == "--ajustes") Process.Start(Application.ExecutablePath, "--ajustes"); // it was open before updating
                var b = new Bandeja(actualizado, fallo); Application.Run(b); cambiar = b.Reemplazar;
            }
            if (cambiar) Actualizador.Cambiar();
            return 0;
        }
    }
}
