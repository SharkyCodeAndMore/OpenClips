using System;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Threading;

namespace OpenClips
{
    // Keeps FFmpeg recording the game window into the RAM buffer.
    public class Captura
    {
        public readonly BuferVideo Bufer = new BuferVideo();
        public string Descripcion = "";
        public bool SoloMonitor;       // desktop: there is no game window
        public bool SoloVentana;       // OpenCapture: never the whole monitor
        public Action<double, double, bool> AlEmpezar; // real time, buffer delay, whether it starts from zero
        double ultimoDato, reloj, corrido; bool revisado; int lentos; // how far the buffer clock is behind the real one; checks in a row with the capture running late
        Process p; Thread lector;
        volatile int generacion;
        int intento; double arranque; IntPtr ventana; Config cfg;
        volatile bool recibio; bool conIntel;

        static string[] disponibles;
        // Tests once which encoders really work on this PC.
        public static string[] Disponibles()
        {
            if (disponibles != null) return disponibles;
            var l = new System.Collections.Generic.List<string>(); var motivos = new System.Collections.Generic.List<string>();
            foreach (string g in new[] { "nvidia", "intel", "amd" })
            {
                try
                {
                    using (var x = Process.Start(Ffmpeg.Info("-v error -f lavfi -i color=s=640x360:r=30:d=0.2 -pix_fmt nv12 -c:v h264_" + Sufijo(g) + " -f null -")))
                    {
                        string s = x.StandardError.ReadToEnd().Trim();
                        if (!x.WaitForExit(8000)) x.Kill(); else if (x.ExitCode == 0) l.Add(g); else motivos.Add(g + ": " + s.Split('\n')[0].Trim());
                    }
                }
                catch (Exception e) { Registro.Log("Codificador " + g + ": " + e.Message); }
            }
            Registro.Log("Graficas que pueden grabar: " + (l.Count > 0 ? string.Join(", ", l.ToArray()) : "ninguna, graba el procesador"));
            if (l.Count == 0) foreach (string s in motivos) Registro.Log("No disponible " + s);
            return disponibles = l.ToArray();
        }
        // The above in H.264 and those that can also do HEVC ("nvidia hevc"), for the list in the settings. The processor can always do both.
        static System.Collections.Generic.List<string> codecs;
        static readonly object revisando = new object();
        public static System.Collections.Generic.List<string> Codecs() { lock (revisando) return Codecs0(); }
        static System.Collections.Generic.List<string> Codecs0()
        {
            if (codecs != null) return codecs;
            var l = new System.Collections.Generic.List<string> { "cpu h264", "cpu hevc" }; var ps = new System.Collections.Generic.Dictionary<string, Process>();
            foreach (string g in Disponibles())
            {
                l.Add(g + " h264");
                try { ps[g] = Process.Start(Ffmpeg.Info("-v quiet -f lavfi -i color=s=640x360:r=30:d=0.2 -pix_fmt nv12 -c:v hevc_" + Sufijo(g) + " -f null -")); } catch (Exception e) { Registro.Log("HEVC " + g + ": " + e.Message); }
            }
            foreach (var x in ps) using (x.Value) if (!x.Value.WaitForExit(8000)) x.Value.Kill(); else if (x.Value.ExitCode == 0) l.Add(x.Key + " hevc");
            return codecs = l;
        }
        static string Sufijo(string g) { return g == "nvidia" ? "nvenc" : g == "intel" ? "qsv" : "amf"; }

        public static string Elegida(Config c)
        {
            if (c.Grafica == "cpu") return "cpu";
            var d = Disponibles();
            string q = c.Grafica == "auto" ? c.GraficaMedida : c.Grafica;
            if (Array.IndexOf(d, q) >= 0) return q;
            return d.Length > 0 ? d[0] : "cpu";
        }

        public static void Tamano(IntPtr h, Config c, out int w, out int a)
        {
            Nativo.RECT r; Nativo.GetClientRect(h, out r);
            uint pid; Nativo.GetWindowThreadProcessId(h, out pid);
            // OpenCapture keeps switching between window and fullscreen: always use the monitor size, so the buffer isn't cut.
            if (Consola.Es(Nativo.RutaDe(pid))) { var m = System.Windows.Forms.Screen.FromHandle(h).Bounds; r.R = m.Width; r.B = m.Height; }
            w = Math.Max(r.R, 2); a = Math.Max(r.B, 2);
            if (c.Alto > 0 && a > c.Alto) { w = (int)Math.Round(w * (double)c.Alto / a); a = c.Alto; }
            w &= ~1; a &= ~1;
        }

        // Becomes false if this PC can't do it: from then on, Intel records going through the processor.
        static volatile bool IntelDirecta = true;

        // Input, filter and encoder arguments. "origen", in microseconds, sets the video clock.
        public static string Argumentos(IntPtr h, Config c, string g, bool monitor, long origen)
        {
            int w, a; Tamano(h, c, out w, out a);
            int k = c.Kbps(w, a);
            string f = monitor ? "hmonitor=" + (ulong)Nativo.MonitorFromWindow(h, 2).ToInt64() : "hwnd=" + (ulong)h.ToInt64();
            string x = "((PTS-STARTPTS)*TB*1000000)";
            // Windows only delivers 1 of every N refreshes: if the FPS don't divide the monitor's rate (120 on 180 Hz would give 90),
            // everything is captured and the excess is dropped inside the graphics card.
            int hz = Nativo.Hertz(h); bool exacto = Math.Abs(hz / (double)c.Fps - Math.Round(hz / (double)c.Fps)) < 0.03;
            string filtro = "gfxcapture=" + f + ":max_framerate=" + (exacto ? c.Fps : 1000) + ":capture_cursor=1:width=" + w + ":height=" + a + ":resize_mode=scale_aspect"
                + ",setpts='(" + x + "+if(lt(N,30),st(0,if(eq(N,0),RTCTIME,min(ld(0),RTCTIME-" + x + "))),ld(0))-" + origen + ")/(TB*1000000)'" + (exacto ? "" : ",fps=" + c.Fps);
            string cod = c.Formato == "hevc" ? "hevc" : "h264", op, antes = "";
            // The encoder gets a queue of 4 frames. Without it, each frame waits for its turn on the graphics card, and with a game using 99% of it
            // only about 40 of 60 come out: the video falls behind and repeats pictures (measured with Halo on an RTX 3060).
            if (g == "nvidia") op = "-c:v " + cod + "_nvenc -preset p2 -tune ll -rc vbr -surfaces 16 -delay 4";
            else if (g == "intel" && IntelDirecta)
            {
                // Windows delivers the pictures already on the Intel card, without going through the processor. The other way, with a game filling an
                // RTX 3060, only 30 to 40 of 60 come out; this way, 55 to 60 (measured with Gears at 1440p).
                antes = "-init_hw_device d3d11va=i:,vendor_id=0x8086 -init_hw_device qsv=q@i -filter_hw_device i ";
                filtro += ",hwmap=derive_device=qsv,vpp_qsv=format=nv12:out_color_matrix=bt709:out_range=tv";
                op = "-c:v " + cod + "_qsv -preset veryfast -async_depth 4 -colorspace bt709 -color_primaries bt709 -color_trc bt709 -color_range tv";
            }
            else
            {
                filtro += ",hwdownload,format=bgra,scale=out_color_matrix=bt709:out_range=tv,format=" + (g == "cpu" ? "yuv420p" : "nv12");
                if (g == "intel") op = "-c:v " + cod + "_qsv -preset veryfast -async_depth 4";
                // Not vbr_latency: it gives keyframes the same size as the rest, and still pictures flicker every second (seen on an RX 580).
                else if (g == "amd") op = "-c:v " + cod + "_amf -quality speed -rc vbr_peak";
                else op = "-c:v " + (cod == "hevc" ? "libx265" : "libx264") + " -preset ultrafast -tune zerolatency";
                op += " -colorspace bt709 -color_primaries bt709 -color_trc bt709 -color_range tv";
            }
            return "-hide_banner -loglevel warning -nostats " + antes + "-filter_complex \"" + filtro + "\" " + op
                + " -b:v " + k + "k -maxrate " + k * 3 / 2 + "k -bufsize " + k * 2 + "k -bf 0 -g " + c.Fps + " -fps_mode cfr -r " + c.Fps;
        }

        public void Iniciar(IntPtr h, Config c, bool deNuevo)
        {
            Detener();
            ventana = h; cfg = c;
            if (deNuevo) intento = 0;
            string g = Elegida(c); bool mon = SoloMonitor || !SoloVentana && c.Fuente == "monitor";
            // Plans B, C and D: whole monitor, another graphics card, and both.
            if (intento % 2 == 1 && !SoloMonitor && !SoloVentana) mon = !mon;
            if (intento >= 2) { var d = Disponibles(); int i = Array.IndexOf(d, g); g = d.Length > 1 ? d[(i + 1) % d.Length] : "cpu"; }
            conIntel = g == "intel";
            Bufer.Segundos = c.Segundos;
            double t0 = Nativo.Ahora(); corrido = Nativo.Corrido(); revisado = false;
            // 20 ms: average delay between FFmpeg's clock and the picture, measured with flashes and beeps.
            string arg = Argumentos(h, c, g, mon, (long)((t0 + corrido) * 1e6) - 20000) + " -muxdelay 0 -muxpreload 0 -flush_packets 1 -f mpegts pipe:1";
            int w, a; Tamano(h, c, out w, out a);
            Descripcion = w + "x" + a + " " + c.Fps + " fps, " + (c.Formato == "hevc" ? "HEVC" : "H.264") + ", " + g + (mon ? ", monitor completo" : "");
            double atraso = Bufer.NuevaSesion(t0, Descripcion, 1.0 / c.Fps); reloj = atraso; lentos = 0;
            if (AlEmpezar != null) AlEmpezar(t0, atraso, atraso == 0);
            if (atraso > 0) Registro.Log("El bufer continua; se omiten " + atraso.ToString("0.0") + " s en total");
            Registro.Log("Grabando " + Descripcion + ", " + c.Kbps(w, a) / 1000 + " Mbps");
            var info = Ffmpeg.Info(arg); info.RedirectStandardOutput = true;
            arranque = ultimoDato = t0; recibio = false;
            int gen = ++generacion;
            var x = p = Process.Start(info);
            try { x.PriorityClass = ProcessPriorityClass.AboveNormal; } catch { }
            x.ErrorDataReceived += delegate(object s, DataReceivedEventArgs e) { if (!string.IsNullOrEmpty(e.Data)) Registro.Log("ffmpeg: " + e.Data); };
            x.BeginErrorReadLine();
            lector = new Thread(delegate()
            {
                var b = new byte[65536];
                try
                {
                    int n; var s = x.StandardOutput.BaseStream;
                    while (gen == generacion && (n = s.Read(b, 0, b.Length)) > 0)
                    {
                        if (!recibio) { recibio = true; Registro.Log("Primer video a los " + (Nativo.Ahora() - t0).ToString("0.00", CultureInfo.InvariantCulture) + " s"); }
                        ultimoDato = Nativo.Ahora();
                        Bufer.Agregar(b, n);
                    }
                }
                catch (Exception e) { if (gen == generacion) Registro.Log("Lector: " + e.Message); }
            }) { IsBackground = true, Priority = ThreadPriority.AboveNormal };
            lector.Start();
        }

        public bool Activa { get { return p != null; } }

        // Called every second: if something failed, tries the next plan.
        public void Vigilar()
        {
            if (p == null) return;
            bool murio = p.HasExited; double t = Nativo.Ahora() - arranque;
            // PC locked or suspended: restart clean instead of filling the gap.
            if (!murio && SoloMonitor && Nativo.Ahora() - ultimoDato > 6) { Iniciar(ventana, cfg, true); return; }
            if (!murio && recibio)
            {
                // FFmpeg looks at the clock of the PC only when it starts. If the time was changed right then, the video would be out of place.
                if (!revisado && t > 2)
                {
                    revisado = true; double m = Nativo.Corrido() - corrido;
                    if (Math.Abs(m) > 0.03) { Registro.Log("Cambio la hora de la PC (" + m.ToString("0.00", CultureInfo.InvariantCulture) + " s) al empezar; empieza de nuevo"); Iniciar(ventana, cfg, false); return; }
                }
                // Data keeps coming but from longer and longer ago: the graphics card can't keep up. Starting again goes back to the present.
                double fin = Bufer.UltimoFin(), a = Nativo.Ahora() - reloj - fin;
                lentos = fin >= 0 && a > 3 && Nativo.Ahora() - ultimoDato < 0.5 ? lentos + 1 : 0;
                if (lentos < 6) return;
                Registro.Log("La captura va " + a.ToString("0.0", CultureInfo.InvariantCulture) + " s atrasada; empieza de nuevo");
                Iniciar(ventana, cfg, false); return;
            }
            if (!murio && t < 6) return;
            if (!recibio && conIntel && IntelDirecta)
            {
                IntelDirecta = false; Registro.Log("La captura directa en Intel no funciona aqui; pasa por el procesador");
                Iniciar(ventana, cfg, false); return;
            }
            if (recibio && t > 10) intento = 0; else intento = (intento + 1) % 4;
            if (murio && t < 1.5 && intento == 0) return; // don't keep retrying without a pause
            Registro.Log("La captura se detuvo; intento " + intento);
            Iniciar(ventana, cfg, false);
        }

        public void Detener()
        {
            generacion++;
            var x = p; p = null;
            if (x == null) return;
            try { if (!x.HasExited) { x.Kill(); x.WaitForExit(2000); } } catch { }
            if (lector != null) lector.Join(2000);
            x.Dispose();
        }
    }
}
