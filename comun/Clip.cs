using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;

namespace OpenClips
{
    public static class Ffmpeg
    {
        static string ruta;
        public static string Ruta
        {
            get
            {
                if (ruta != null) return ruta;
                string junto = Path.Combine(Config.Dir, "ffmpeg.exe");
                return ruta = File.Exists(junto) ? junto : "ffmpeg";
            }
        }
        // Only the one that comes with the app counts: one installed separately may be too old to work.
        public static bool Existe { get { return File.Exists(Path.Combine(Config.Dir, "ffmpeg.exe")); } }
        public static ProcessStartInfo Info(string args)
        {
            return new ProcessStartInfo(Ruta, args)
            {
                UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardError = true, StandardErrorEncoding = Encoding.UTF8
            };
        }
    }

    // An audio source of the clip, with its track name and volume.
    public class Entrada { public string Nombre; public PistaAudio Audio; public int Volumen; public bool Mezcla = true; }

    public static class Clip
    {
        // The ones that end up somewhere: with everything together, a track left out of the mix has no place.
        public static List<Entrada> Usadas(Config c, List<Entrada> e) { return c.Pistas == "mezcla" ? e.FindAll(delegate(Entrada x) { return x.Mezcla; }) : e; }

        // Mix, volumes and track names. Input 0 is the video and the rest are audio.
        public static string Salida(Config c, List<Entrada> e)
        {
            var a = new StringBuilder(); int n = e.Count, juntas = e.FindAll(delegate(Entrada x) { return x.Mezcla; }).Count;
            bool mezcla = juntas > 0 && c.Pistas != "separadas", sueltas = c.Pistas != "mezcla";
            var t = new List<string>();
            if (n > 0)
            {
                // Volume of each source, with a limiter so raising it doesn't clip.
                a.Append(" -filter_complex \"");
                for (int i = 0; i < n; i++)
                {
                    bool m = mezcla && e[i].Mezcla;
                    a.Append((i > 0 ? ";" : "") + "[" + (i + 1) + ":a]volume=" + (e[i].Volumen / 100.0).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture));
                    if (e[i].Volumen > 100) a.Append(",alimiter=limit=0.95:level=0:latency=1");
                    a.Append(m && sueltas ? ",asplit=2[x" + i + "][s" + i + "]" : m ? "[x" + i + "]" : "[s" + i + "]");
                }
                if (mezcla)
                {
                    a.Append(";"); for (int i = 0; i < n; i++) if (e[i].Mezcla) a.Append("[x" + i + "]");
                    a.Append("amix=inputs=" + juntas + ":normalize=0,alimiter=limit=0.95:level=0:latency=1[m]");
                    t.Add(Txt.T("Mezcla"));
                }
                a.Append("\"");
            }
            a.Append(" -map 0:v" + (mezcla ? " -map [m]" : ""));
            if (sueltas) for (int i = 0; i < n; i++) { a.Append(" -map [s" + i + "]"); t.Add(e[i].Nombre); }
            a.Append(" -c:v copy -c:a aac -b:a 192k -ar 48000");
            if (c.Formato == "hevc") a.Append(" -tag:v hvc1");
            for (int i = 0; i < t.Count; i++)
            {
                string s = Nombres.Limpio(t[i]); // also removes quotes: the user can write it
                // The title goes without accents: Windows players misread its length and add a random character at the end.
                a.Append(" -metadata:s:a:" + i + " \"title=" + Nombres.SinAcentos(s) + "\" -metadata:s:a:" + i + " \"handler_name=" + s + "\""
                       + " -disposition:a:" + i + " " + (i == 0 ? "default" : "0"));
            }
            return a.ToString();
        }

        // "2026-12-25 Fri": the date goes first so the folders stay in order.
        public static string Dia(DateTime t) { return t.ToString("yyyy-MM-dd ", CultureInfo.InvariantCulture) + t.ToString("dddd", CultureInfo.GetCultureInfo(Txt.Idioma)).Substring(0, 3); }
        public static string Hora(DateTime t) { return t.ToString("HH-mm-ss", CultureInfo.InvariantCulture); }
        // Where a video goes, without ".mp4", and creates its folder. By default "Game\Game clip 2026-12-25 21-35-12"; by day, "Game\2026-12-25 Fri\21-35-12 clip".
        public static string Lugar(Config c, string carpeta, string juego, string que, DateTime t)
        {
            string hora = Hora(t), dir = Path.Combine(carpeta, juego), n;
            if (c.PorDia)
            {
                dir = Path.Combine(dir, Dia(t));
                n = hora + " " + que;
            }
            else n = juego + " " + que + " " + t.ToString("yyyy-MM-dd ", CultureInfo.InvariantCulture) + hora;
            Directory.CreateDirectory(dir); return Path.Combine(dir, n);
        }

        // Joins the already encoded video with the chosen tracks: the mix and each source.
        // If the folder can't be used, the clip goes to the usual one in Videos: the moment doesn't come back.
        public static string Guardar(BuferVideo video, List<Entrada> entradas, string nombre, Config c)
        {
            string tmp = null;
            try
            {
                double ini, fin;
                var trozos = video.Tomar(1.0 / c.Fps, out ini, out fin);
                if (trozos == null) return null;
                entradas = Usadas(c, entradas); long audio = (long)((fin - ini) * 192000) * entradas.Count, total = audio + 50000000;
                foreach (var d in trozos) total += d.Count;

                var donde = Disco.Donde(c.Carpeta, total); if (donde.Count == 0) throw new Exception(Txt.T("No hay espacio en el disco"));
                // The audio waits in a temporary file; if that disk is the full one, next to the clip.
                tmp = Path.Combine(Disco.Libre(Path.GetTempPath()) > audio + 50000000 ? Path.GetTempPath() : donde[0], "openclips-" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(tmp);
                for (int i = 0; i < entradas.Count; i++)
                    using (var f = File.Create(Path.Combine(tmp, (i + 1) + ".pcm")))
                    {
                        long de = (long)Math.Round(ini * PistaAudio.Hz), a = de + (long)Math.Round((fin - ini) * PistaAudio.Hz);
                        for (; de < a; de += PistaAudio.Pedazo) { var b = entradas[i].Audio.Extraer(de, (int)Math.Min(PistaAudio.Pedazo, a - de)); f.Write(b, 0, b.Length); }
                    }

                for (int k = 0; ; k++)
                    try
                    {
                        string final = Unir(trozos, entradas, tmp, donde[k], nombre, c);
                        Registro.Log("Clip " + (fin - ini).ToString("0.0") + " s: " + final);
                        return final;
                    }
                    catch (Exception e)
                    {
                        if (k + 1 >= donde.Count) throw;
                        Registro.Log("No se pudo guardar en " + donde[k] + ": " + e.Message);
                    }
            }
            finally
            {
                video.Soltar();
                if (tmp != null) try { Directory.Delete(tmp, true); } catch { }
            }
        }

        static string Unir(List<ArraySegment<byte>> trozos, List<Entrada> entradas, string tmp, string carpeta, string nombre, Config c)
        {
            string parcial = null;
            try
            {
                string b = Lugar(c, carpeta, nombre, "clip", DateTime.Now), final = b + ".mp4";
                for (int i = 2; File.Exists(final); i++) final = b + " (" + i + ").mp4";
                parcial = Path.Combine(Path.GetDirectoryName(b), "." + Guid.NewGuid().ToString("N") + ".mp4");

                var a = new StringBuilder("-hide_banner -loglevel error -y -f mpegts -i pipe:0");
                for (int i = 1; i <= entradas.Count; i++) a.Append(" -f s16le -ar 48000 -ac 2 -i \"" + Path.Combine(tmp, i + ".pcm") + "\"");
                a.Append(Salida(c, entradas));
                a.Append(" \"" + parcial + "\"");
                var info = Ffmpeg.Info(a.ToString()); info.RedirectStandardInput = true;
                using (var p = Process.Start(info))
                {
                    var leer = p.StandardError.ReadToEndAsync();
                    try // the video goes straight from RAM to FFmpeg, with no temporary file
                    {
                        var s = p.StandardInput.BaseStream;
                        foreach (var d in trozos) s.Write(d.Array, d.Offset, d.Count);
                        s.Flush(); p.StandardInput.Close();
                    }
                    catch (IOException) { }
                    string err = leer.Result;
                    p.WaitForExit();
                    if (p.ExitCode != 0) throw new Exception("FFmpeg: " + err.Trim());
                    if (err.Length > 0) Registro.Log("Aviso al unir: " + err.Trim());
                }
                File.Move(parcial, final);
                return final;
            }
            finally { if (parcial != null) try { File.Delete(parcial); } catch { } }
        }
    }
}
