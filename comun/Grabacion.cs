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
    // If the capture changes size or encoder, it continues in another file. Also if the disk is disconnected: then in the usual Videos folder.
    public class Grabacion
    {
        readonly BuferVideo video; readonly Config c; readonly string nombre; readonly double cuadro;
        readonly List<Entrada> audios;
        double escrito, medidos; // to know how fast the disk fills up
        readonly object candado = new object();
        readonly List<Thread> cierres = new List<Thread>();
        readonly Thread hilo; volatile bool parar; bool cerrada;
        Parte parte, ultima; double ultimo, segundos; string carpeta; bool avisado; int fallas;
        public string Error; public string Archivo; public int Partes;
        public Action AlTerminar; public Action<int> PocoEspacio; // minutes left
        public string Otra; // folder it had to move to
        public double Segundos { get { return segundos; } }

        public Grabacion(BuferVideo v, List<Entrada> entradas, string nombre, Config c)
        {
            video = v; this.c = c; this.nombre = nombre; cuadro = 1.0 / c.Fps;
            audios = Clip.Usadas(c, entradas); carpeta = c.Carpeta;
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
            if (Error == null && ultima != null && ultima.Muerta) Error = Txt.T("No se pudo escribir el video");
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
                        if (parte == null)
                        {
                            var d = Disco.Donde(c.Carpeta, Disco.Reserva); if (d.Count == 0) { video.Devolver(z); Error = Txt.T("No hay espacio en el disco"); return; }
                            carpeta = fallas > 1 && d.Count > 1 ? d[1] : d[0]; // the first failure may be a one-off or a file size limit: the same folder is tried again
                            if (carpeta != c.Carpeta) Otra = carpeta;
                            try { parte = new Parte(this, z); } catch (Exception e) { video.Devolver(z); Registro.Log("Grabacion en " + carpeta + ": " + e.Message); if (++fallas > 3) { Error = Txt.T("No se pudo escribir el video"); return; } continue; }
                            ultima = parte; Partes++; Archivo = parte.Final;
                        }
                        long fin = (long)Math.Round(hasta * PistaAudio.Hz);
                        for (int i = 0; i < audios.Count; i++)
                            for (long m = parte.Muestra; m < fin; m += PistaAudio.Pedazo) parte.Audio[i].Add(audios[i].Audio.Extraer(m, (int)Math.Min(PistaAudio.Pedazo, fin - m)));
                        long bytes = z.Bytes(); parte.Video.Add(z); parte.Muestra = fin; parte.Hasta = hasta;
                        segundos += hasta - z.Inicio; ultimo = z.Inicio;
                        long libre = Disco.Libre(carpeta); if (parte.Hasta - parte.Desde > 30) fallas = 0;
                        if (parte.Caida || libre < 0)
                        {
                            // The disk is gone or doesn't accept more: goes back some seconds, still in memory, and continues in a new file.
                            Registro.Log("La grabacion se corto en " + parte.Final + (libre < 0 ? ": el disco ya no esta" : ""));
                            if (++fallas > 3) { Error = Txt.T("No se pudo escribir el video"); return; }
                            double atras = Math.Max(parte.Desde - 0.001, ultimo - Math.Min(20, c.Segundos - 3)); segundos -= parte.Hasta - atras - 0.001; ultimo = atras; CerrarParte();
                        }
                        else if (parte.Video.Count > 30) Error = Txt.T("El disco no alcanza a guardar tan rápido");
                        else if (libre < Disco.Reserva) Error = Txt.T("Se está acabando el espacio en el disco");
                        else if (!avisado && segundos > 5)
                        {
                            escrito += bytes; medidos += hasta - z.Inicio; double min = (libre - Disco.Reserva) / (escrito / medidos) / 60;
                            if (min < 10) { avisado = true; if (PocoEspacio != null) PocoEspacio((int)Math.Max(1, min)); }
                        }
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
            public readonly string Firma, Final; public readonly double Desde; public double Hasta; public long Muestra;
            public readonly BlockingCollection<Trozo> Video = new BlockingCollection<Trozo>();
            public readonly List<BlockingCollection<byte[]>> Audio = new List<BlockingCollection<byte[]>>();
            public volatile bool Muerta;
            // Writing to a program that has closed gives no error in .NET: it has to be asked.
            public bool Caida { get { return Muerta || p.HasExited; } }
            readonly Process p; readonly List<Thread> hilos = new List<Thread>(); readonly List<NamedPipeServerStream> tubos = new List<NamedPipeServerStream>();
            readonly StringBuilder err = new StringBuilder(); readonly BuferVideo bufer;

            public Parte(Grabacion g, Trozo z)
            {
                Firma = z.Firma; Desde = Hasta = z.Inicio; Muestra = (long)Math.Round(z.Inicio * PistaAudio.Hz); bufer = g.video;
                string dir = Path.Combine(g.carpeta, g.nombre); Directory.CreateDirectory(dir);
                string b = Path.Combine(dir, g.nombre + " " + Txt.T("grabación") + " " + DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss"));
                Final = b + ".mp4"; for (int i = 2; File.Exists(Final); i++) Final = b + " (" + i + ").mp4";
                var a = new StringBuilder("-hide_banner -loglevel error -n -thread_queue_size 4096 -f mpegts -i pipe:0"); string id = "openclips-" + Guid.NewGuid().ToString("N") + "-";
                for (int i = 0; i < g.audios.Count; i++)
                {
                    tubos.Add(new NamedPipeServerStream(id + i, PipeDirection.Out, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous, 0, 1 << 18));
                    a.Append(" -thread_queue_size 4096 -f s16le -ar 48000 -ac 2 -i \\\\.\\pipe\\" + id + i);
                }
                a.Append(Clip.Salida(g.c, g.audios));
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
                try { if (p.ExitCode != 0) Muerta = true; } catch (InvalidOperationException) { Muerta = true; }
                lock (err) if (err.Length > 0) Registro.Log("Grabacion, ffmpeg: " + err.ToString().Trim());
                p.Dispose();
            }
        }
    }
}
