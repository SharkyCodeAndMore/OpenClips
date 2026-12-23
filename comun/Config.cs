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

    public class Config
    {
        public string Carpeta { get; set; }
        public string TeclaClip { get; set; }
        public string TeclaGrabar { get; set; }  // continuous recording
        public string TeclaMic { get; set; }
        public int Alto { get; set; }            // 1080, 1440 or 0 = same as the game
        public int Fps { get; set; }
        public string Formato { get; set; }      // h264, hevc
        public string Calidad { get; set; }      // ligera (low), normal, alta (high)
        public int Segundos { get; set; }
        public string Grafica { get; set; }      // auto, nvidia, intel, amd
        public string GraficaMedida { get; set; }// result of the performance test
        public string Fuente { get; set; }       // juego (game), monitor
        public bool Escritorio { get; set; }     // clips without a game too
        public string Microfono { get; set; }    // device id, empty = the Windows default
        public string Pistas { get; set; }       // ambas (both), mezcla (mix), separadas (separate)
        public bool GrabarMic { get; set; }
        public bool GrabarJuego { get; set; }
        public bool GrabarVoz { get; set; }
        public int VolMic { get; set; }          // percent; 100 = as it arrives
        public int VolJuego { get; set; }
        public int VolVoz { get; set; }
        public bool Avisos { get; set; }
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
            TeclaClip = "Alt+F6"; TeclaMic = "Alt+F7"; TeclaGrabar = "Alt+F8";
            Alto = 1080; Fps = 30; Formato = "h264"; Calidad = "normal"; Segundos = 60;
            Grafica = "auto"; GraficaMedida = ""; Fuente = "juego"; Microfono = "";
            Pistas = "ambas"; GrabarMic = GrabarJuego = GrabarVoz = true;
            VolMic = VolJuego = VolVoz = 100;
            Avisos = true; Sonido = true; Tono = "suave"; Idioma = "auto"; BuscarNuevas = true;
            ProgramasDeVoz = new List<string>();
            Juegos = new List<Juego>();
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
            if (c.Alias == null) c.Alias = new Dictionary<string, string>();
            c.VolMic = Math.Max(0, Math.Min(400, c.VolMic)); c.VolJuego = Math.Max(0, Math.Min(400, c.VolJuego)); c.VolVoz = Math.Max(0, Math.Min(400, c.VolVoz));
            if (c.Fps < 10 || c.Fps > 120) c.Fps = 30;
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
                string tmp = Ruta + ".tmp";
                File.WriteAllText(tmp, new JavaScriptSerializer().Serialize(c), new UTF8Encoding(false));
                if (File.Exists(Ruta)) File.Replace(tmp, Ruta, null); else File.Move(tmp, Ruta);
                return c;
            });
        }

        public Juego Buscar(string exe)
        {
            return Juegos.Find(delegate(Juego j) { return string.Equals(j.Exe, exe, StringComparison.OrdinalIgnoreCase); });
        }

        // What forces the encoder to restart when it changes.
        public string FirmaVideo()
        {
            return Alto + "|" + Fps + "|" + Formato + "|" + Calidad + "|" + Grafica + "|" + GraficaMedida + "|" + Fuente;
        }

        public int Kbps(int ancho, int alto)
        {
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
