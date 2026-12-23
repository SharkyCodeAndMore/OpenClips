using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Threading;

namespace OpenClips
{
    // Continuous recording: takes each already compressed second from the buffer and sends it to FFmpeg, which writes the MP4 live.
    // If the capture changes size or encoder, it continues in another file.
    public class Grabacion
    {
        readonly BuferVideo video; readonly Config c; readonly string nombre; readonly double cuadro;
        readonly List<string> pistas = new List<string>(); readonly List<PistaAudio> audios = new List<PistaAudio>(); readonly List<int> vol = new List<int>();
        readonly object candado = new object();
        readonly List<Thread> cierres = new List<Thread>();
        readonly Thread hilo; volatile bool parar; bool cerrada;
        Parte parte; double ultimo, segundos;
        public string Error; public string Archivo; public int Partes;
        public Action AlTerminar;
        public double Segundos { get { return segundos; } }

        public Grabacion(BuferVideo v, PistaAudio mic, PistaAudio juego, PistaAudio voz, string nombre, Config c)
        {
            video = v; this.c = c; this.nombre = nombre; cuadro = 1.0 / c.Fps;
            Clip.Fuentes(c, mic, juego, voz, pistas, audios, vol);
            ultimo = v.UltimoInicio() - 0.001;
            hilo = new Thread(Ciclo) { IsBackground = true, Name = "Grabacion" }; hilo.Start();
        }

        void Ciclo()
        {
            while (!parar && Error == null) { Jalar(2); for (int i = 0; i < 5 && !parar; i++) Thread.Sleep(50); }
            // Waits for the current second to be complete, without cutting it from the clip buffer.
            double meta = video.UltimoInicio() - 0.001;
            for (int i = 0; i < 34 && Error == null && !cerrada && video.UltimoInicio() < meta + 0.01; i++) Thread.Sleep(50);
            bool quieto = video.UltimoInicio() < meta + 0.01; // paused: nothing else is coming
            if (Error == null && !cerrada) Thread.Sleep(350); // audio arrives a little later than video
            Jalar(quieto ? 0 : 1);
            lock (candado) CerrarParte();
            foreach (var t in cierres) t.Join(60000);
            Registro.Log("Grabacion " + segundos.ToString("0.0") + " s en " + Partes + " archivo(s): " + Archivo + (Error != null ? " | " + Error : ""));
            if (AlTerminar != null) AlTerminar();
        }

        public void Detener() { parar = true; }
        public bool Esperar(int ms) { return hilo.Join(ms); }

        // Capture has stopped and the buffer is about to be emptied: takes what is left and doesn't read it again.
        public void Rematar() { lock (candado) { Jalar(0); cerrada = parar = true; } }

        void Jalar(int dejar)
        {
            lock (candado)
                try
                {
                    double hasta; Trozo z;
                    while (!cerrada && Error == null && (z = video.Siguiente(ultimo, dejar, cuadro, out hasta)) != null)
                    {
                        if (parte != null && (z.Firma != parte.Firma || Math.Abs(z.Inicio - parte.Hasta) > 0.5)) CerrarParte();
                        if (parte == null) { parte = new Parte(this, z); Partes++; if (Archivo == null) Archivo = parte.Final; }
                        long fin = (long)Math.Round(hasta * PistaAudio.Hz);
                        for (int i = 0; i < audios.Count; i++) parte.Audio[i].Add(audios[i].Extraer(parte.Muestra / (double)PistaAudio.Hz, fin / (double)PistaAudio.Hz));
                        parte.Video.Add(z); parte.Muestra = fin; parte.Hasta = hasta;
                        segundos += hasta - z.Inicio; ultimo = z.Inicio;
                        if (parte.Muerta) Error = Txt.T("No se pudo escribir el video");
                        else if (parte.Video.Count > 30) Error = Txt.T("El disco no alcanza a guardar tan rápido");
                        else if (new DriveInfo(Path.GetPathRoot(Path.GetFullPath(c.Carpeta))).AvailableFreeSpace < 1500000000L) Error = Txt.T("Se está acabando el espacio en el disco");
                    }
                }
                catch (Exception e) { Error = e.Message; Registro.Log("Grabacion: " + e); }
        }

        void CerrarParte()
        {
            if (parte == null) return;
            var x = parte; parte = null; x.Terminar();
            var t = new Thread(x.Cerrar) { IsBackground = true }; t.Start(); cierres.Add(t);
        }

        class Parte
        {
            public readonly string Firma, Final; public double Hasta; public long Muestra;
            public readonly BlockingCollection<Trozo> Video = new BlockingCollection<Trozo>();
            public readonly List<BlockingCollection<byte[]>> Audio = new List<BlockingCollection<byte[]>>();
            public volatile bool Muerta;
            readonly Process p; readonly List<Thread> hilos = new List<Thread>(); readonly List<NamedPipeServerStream> tubos = new List<NamedPipeServerStream>();
            readonly StringBuilder err = new StringBuilder(); readonly BuferVideo bufer;

            public Parte(Grabacion g, Trozo z)
            {
                Firma = z.Firma; Hasta = z.Inicio; Muestra = (long)Math.Round(z.Inicio * PistaAudio.Hz); bufer = g.video;
                string dir = Path.Combine(g.c.Carpeta, g.nombre); Directory.CreateDirectory(dir);
                string b = Path.Combine(dir, g.nombre + " " + Txt.T("grabación") + " " + DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss"));
                Final = b + ".mp4"; for (int i = 2; File.Exists(Final); i++) Final = b + " (" + i + ").mp4";
                var a = new StringBuilder("-hide_banner -loglevel error -n -thread_queue_size 4096 -f mpegts -i pipe:0"); string id = "openclips-" + Guid.NewGuid().ToString("N") + "-";
                for (int i = 0; i < g.audios.Count; i++)
                {
                    tubos.Add(new NamedPipeServerStream(id + i, PipeDirection.Out, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous, 0, 1 << 18));
                    a.Append(" -thread_queue_size 4096 -f s16le -ar 48000 -ac 2 -i \\\\.\\pipe\\" + id + i);
                }
                a.Append(Clip.Salida(g.c, g.pistas, g.vol));
                // Fragmented while recording (if the power goes out, what was written can be opened) and a normal MP4 when it ends.
                a.Append(" -movflags +hybrid_fragmented+delay_moov -frag_duration 2000000 \"" + Final + "\"");
                var info = Ffmpeg.Info(a.ToString()); info.RedirectStandardInput = true;
                p = Process.Start(info);
                p.ErrorDataReceived += delegate(object s, DataReceivedEventArgs e) { if (e.Data != null) lock (err) { if (err.Length < 4000) err.AppendLine(e.Data); } };
                p.BeginErrorReadLine();
                Hilo(delegate
                {
                    var s = p.StandardInput.BaseStream;
                    foreach (var t in Video.GetConsumingEnumerable())
                        try { if (!Muerta) for (int k = 0; k < t.Bloques.Count; k++) s.Write(t.Bloques[k], 0, k < t.Bloques.Count - 1 ? t.Bloques[k].Length : t.EnUltimo); }
                        catch (IOException) { Muerta = true; }
                        finally { bufer.Devolver(t); }
                    try { p.StandardInput.Close(); } catch (IOException) { }
                });
                for (int i = 0; i < tubos.Count; i++)
                {
                    var q = new BlockingCollection<byte[]>(); Audio.Add(q); var tubo = tubos[i];
                    Hilo(delegate
                    {
                        try
                        {
                            var r = tubo.BeginWaitForConnection(null, null);
                            while (!r.AsyncWaitHandle.WaitOne(500)) if (p.HasExited) { Muerta = true; return; }
                            tubo.EndWaitForConnection(r);
                            foreach (var d in q.GetConsumingEnumerable()) tubo.Write(d, 0, d.Length);
                            tubo.WaitForPipeDrain();
                        }
                        catch (IOException) { Muerta = true; }
                        finally { tubo.Dispose(); }
                    });
                }
            }
            void Hilo(Action f) { var t = new Thread(delegate() { try { f(); } catch (Exception e) { Muerta = true; Registro.Log("Grabacion: " + e); } }) { IsBackground = true }; hilos.Add(t); t.Start(); }

            public void Terminar() { Video.CompleteAdding(); foreach (var q in Audio) q.CompleteAdding(); }
            public void Cerrar()
            {
                foreach (var t in hilos) t.Join(30000);
                if (!p.WaitForExit(30000)) { Registro.Log("Grabacion: FFmpeg no termino"); try { p.Kill(); } catch { } }
                lock (err) if (err.Length > 0) Registro.Log("Grabacion, ffmpeg: " + err.ToString().Trim());
                p.Dispose();
            }
        }
    }
}
