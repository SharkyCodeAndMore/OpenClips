using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace OpenClips
{
    public class Juego
    {
        public string Exe { get; set; }
        public string Nombre { get; set; }
        public bool Ignorar { get; set; }
    }

    // An audio track of the clips. "mic", "juego" and "voz" always exist; the rest are added by the user.
    public class Canal
    {
        public string Id { get; set; }
        public string Nombre { get; set; }       // track name; empty = the usual one
        public string Tipo { get; set; }         // mic, juego, voz (automatic, as OpenClips picks them), dispositivo (audio device), programa (program), escritorio (everything that plays)
        public string Fuente { get; set; }       // device id, or process name without .exe; for mic, empty = the Windows default
        public string Origen { get; set; }       // readable name of the source; also finds a device whose id changed
        public int Volumen { get; set; }
        public bool Mezcla { get; set; }         // also in the mix, not only in its own track
        public bool Activo { get; set; }
        public Canal() { Volumen = 100; Mezcla = Activo = true; Nombre = Fuente = Origen = ""; }

        public static readonly string[] Fijos = { "mic", "juego", "voz" };
        public bool EsFijo() { return Array.IndexOf(Fijos, Id) >= 0; }
        public string Titulo() { return !string.IsNullOrEmpty(Nombre) ? Nombre : Id == "mic" ? Txt.T("Micrófono") : Id == "juego" ? Txt.T("Juego") : Id == "voz" ? "Discord" : "Audio"; }
        public bool Valido()
        {
            if (string.IsNullOrEmpty(Id)) return false;
            if (Tipo == "escritorio" || EsFijo() && Tipo == Id) return true;
            return (Tipo == "programa" || Tipo == "dispositivo") && !string.IsNullOrEmpty(Fuente);
        }
    }

    public class Config
    {
        public const int MaxCanales = 7; // the three fixed ones and four more
        public string Carpeta { get; set; }
        public bool PorDia { get; set; }         // inside the folder of the game, one for each day
        public string TeclaClip { get; set; }
        public string TeclaGrabar { get; set; }  // continuous recording
        public string TeclaMic { get; set; }
        public string TeclaFoto { get; set; }    // picture of the game
        public int Alto { get; set; }            // 1080, 1440 or 0 = same as the game
        public int Fps { get; set; }
        public string Formato { get; set; }      // h264, hevc
        public int Mbps { get; set; }            // chosen video bitrate; 0 = according to size and FPS
        public string Calidad { get; set; }      // ligera (low), normal, alta (high); only with Mbps = 0. Up to 0.6.0 it was the only choice
        public const int MinMbps = 2, MaxMbps = 200;
        public int Segundos { get; set; }
        public string Grafica { get; set; }      // auto, nvidia, intel, amd, cpu
        public string GraficaMedida { get; set; }// result of the performance test
        public string Fuente { get; set; }       // juego (game), monitor
        public bool Escritorio { get; set; }     // clips without a game too
        public string Pistas { get; set; }       // ambas (both), mezcla (mix), separadas (separate)
        public List<Canal> Canales { get; set; } // audio tracks, the fixed ones first
        // Up to 0.4.4 the three sounds were stored here. Read once to fill in Canales, and kept up to date in case that version comes back.
        public string Microfono { get; set; }
        public bool GrabarMic { get; set; }
        public bool GrabarJuego { get; set; }
        public bool GrabarVoz { get; set; }
        public int VolMic { get; set; }
        public int VolJuego { get; set; }
        public int VolVoz { get; set; }
        public bool Avisos { get; set; }
        public bool Contador { get; set; }       // recording time on screen
        public string Tema { get; set; }         // id of the chosen theme; empty = OpenClips as always. While the apps share a theme, this one waits
        public bool BuscarNuevas { get; set; }   // check GitHub for a new version
        public string Idioma { get; set; }       // auto, es, en, fr
        public bool Sonido { get; set; }
        public string Tono { get; set; }         // suave (soft), gota (drop), clic (click)
        public List<string> ProgramasDeVoz { get; set; }
        public List<Juego> Juegos { get; set; }
        public Dictionary<string, string> Alias { get; set; } // detected name -> folder

        public Config()
        {
            Carpeta = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyVideos), "OpenClips");
            TeclaClip = "Alt+F6"; TeclaMic = "Alt+F7"; TeclaGrabar = "Alt+F8"; TeclaFoto = "Alt+F5";
            Alto = 1080; Fps = 30; Formato = "h264"; Calidad = "normal"; Segundos = 60;
            Grafica = "auto"; GraficaMedida = ""; Fuente = "juego"; Microfono = "";
            Pistas = "ambas"; GrabarMic = GrabarJuego = GrabarVoz = true;
            VolMic = VolJuego = VolVoz = 100;
            Avisos = true; Sonido = true; Tono = "suave"; Idioma = "auto"; Tema = ""; BuscarNuevas = true;
            ProgramasDeVoz = new List<string>();
            Juegos = new List<Juego>(); Canales = new List<Canal>();
            Alias = new Dictionary<string, string>();
        }

        public static string Dir = AppDomain.CurrentDomain.BaseDirectory;
        public static string Ruta { get { return Path.Combine(Dir, "config.json"); } }

        static T ConCandado<T>(Func<T> f)
        {
            using (var m = new Mutex(false, "OpenClips.Config"))
            {
                bool mio = false;
                try { try { mio = m.WaitOne(3000); } catch (AbandonedMutexException) { mio = true; } return f(); }
                finally { if (mio) m.ReleaseMutex(); }
            }
        }

        static Config Leer()
        {
            Config c = null;
            if (File.Exists(Ruta))
            {
                try { c = new JavaScriptSerializer().Deserialize<Config>(File.ReadAllText(Ruta, Encoding.UTF8)); }
                catch (Exception e)
                {
                    Registro.Log("config.json no se pudo leer: " + e.Message);
                    try { File.Copy(Ruta, Ruta + ".danado", true); } catch { }
                }
            }
            if (c == null) c = new Config();
            if (c.ProgramasDeVoz == null || c.ProgramasDeVoz.Count == 0)
                c.ProgramasDeVoz = new List<string> { "Discord", "DiscordPTB", "DiscordCanary" };
            if (c.Juegos == null) c.Juegos = new List<Juego>();
            if (c.Canales == null) c.Canales = new List<Canal>();
            var ids = new HashSet<string>(); c.Canales.RemoveAll(delegate(Canal x) { return x == null || !x.Valido() || !ids.Add(x.Id); });
            var viejos = new[] { new Canal { Fuente = c.Microfono ?? "", Volumen = c.VolMic, Activo = c.GrabarMic }, new Canal { Volumen = c.VolJuego, Activo = c.GrabarJuego }, new Canal { Volumen = c.VolVoz, Activo = c.GrabarVoz } };
            for (int i = 0; i < 3; i++)
            {
                var k = c.De(Canal.Fijos[i]); if (k == null) { k = viejos[i]; k.Id = k.Tipo = Canal.Fijos[i]; } else c.Canales.Remove(k);
                c.Canales.Insert(i, k);
            }
            if (c.Canales.Count > MaxCanales) c.Canales.RemoveRange(MaxCanales, c.Canales.Count - MaxCanales);
            foreach (var x in c.Canales) x.Volumen = Math.Max(0, Math.Min(400, x.Volumen));
            if (c.Alias == null) c.Alias = new Dictionary<string, string>();
            // Settings from before 0.9.3 don't have this key, and its usual one may already be taken by another.
            foreach (string t in new[] { "Alt+F5", "Alt+F9", "Alt+F11", "Alt+F12" }) { if (c.TeclaFoto != c.TeclaClip && c.TeclaFoto != c.TeclaMic && c.TeclaFoto != c.TeclaGrabar) break; c.TeclaFoto = t; }
            if (c.Fps < 10 || c.Fps > 120) c.Fps = 30;
            if (c.Mbps != 0) c.Mbps = Math.Max(MinMbps, Math.Min(MaxMbps, c.Mbps));
            if (c.Segundos < 10 || c.Segundos > 600) c.Segundos = 60;
            Txt.Poner(c.Idioma);
            return c;
        }

        public static Config Cargar() { return ConCandado<Config>(Leer); }

        // Reads, changes and saves: the settings window and the tray are separate processes.
        public static Config Editar(Action<Config> cambio)
        {
            return ConCandado<Config>(delegate
            {
                var c = Leer();
                cambio(c); Txt.Poner(c.Idioma);
                Canal m = c.De("mic"), j = c.De("juego"), v = c.De("voz");
                c.Microfono = m.Tipo == "mic" ? m.Fuente : ""; c.GrabarMic = m.Activo; c.GrabarJuego = j.Activo; c.GrabarVoz = v.Activo; c.VolMic = m.Volumen; c.VolJuego = j.Volumen; c.VolVoz = v.Volumen;
                string tmp = Ruta + ".tmp";
                File.WriteAllText(tmp, new JavaScriptSerializer().Serialize(c), new UTF8Encoding(false));
                if (File.Exists(Ruta)) File.Replace(tmp, Ruta, null); else File.Move(tmp, Ruta);
                return c;
            });
        }

        public Canal De(string id) { return Canales.Find(delegate(Canal x) { return x.Id == id; }); }

        public Juego Buscar(string exe)
        {
            return Juegos.Find(delegate(Juego j) { return string.Equals(j.Exe, exe, StringComparison.OrdinalIgnoreCase); });
        }

        // What forces the encoder to restart when it changes.
        public string FirmaVideo()
        {
            return Alto + "|" + Fps + "|" + Formato + "|" + (Mbps > 0 ? Mbps.ToString() : Calidad) + "|" + Grafica + "|" + GraficaMedida + "|" + Fuente;
        }

        public int Kbps(int ancho, int alto)
        {
            if (Mbps > 0) return Mbps * 1000;
            // Reference: 1080p30 = 16, 1080p60 = 25, 1440p30 = 31, 1440p60 = 50 Mbps
            double mp = ancho * (double)alto / (1920.0 * 1080.0);
            double k = 16000 * Math.Pow(mp, 1.18) * Math.Pow(Fps / 30.0, 0.66);
            if (Calidad == "ligera") k *= 0.6; else if (Calidad == "alta") k *= 1.6;
            if (Formato == "hevc") k *= 0.7;
            return (int)Math.Max(2000, Math.Min(k, 120000));
        }
    }

    public static class Registro
    {
        static readonly object candado = new object();
        public static void Log(string s)
        {
            lock (candado)
            {
                try
                {
                    string f = Path.Combine(Config.Dir, "openclips.log");
                    if (File.Exists(f) && new FileInfo(f).Length > 1000000) { File.Delete(f + ".1"); File.Move(f, f + ".1"); }
                    File.AppendAllText(f, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff ") + s + Environment.NewLine, Encoding.UTF8);
                }
                catch { }
            }
        }
    }
}
