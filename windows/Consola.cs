using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

namespace OpenClips
{
    // Connection with OpenCapture (the console through a capture card). The agreement is in its docs/openclips.md.
    public class Consola
    {
        public const string Paginas = "https://github.com/SharkyCodeAndMore/OpenCapture/releases/latest";
        const string Prefijo = "opencapture:"; // in the game list, each preset is "opencapture:" + its name
        public uint Pid; public bool ConSenal; public string Clave, Nombre, Audio; // Audio: the Windows input of its capture card, since OpenCapture 0.7.3

        static string Roaming { get { return Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData); } }
#if PRUEBA
        static string Archivo { get { return Environment.GetEnvironmentVariable("OPENCLIPS_ESTADO") ?? Path.Combine(Roaming, @"OpenCapture\estado.json"); } }
        static string Propia { get { return Path.Combine(Config.Dir, "OpenClips"); } }
#else
        static string Archivo { get { return Path.Combine(Roaming, @"OpenCapture\estado.json"); } }
        static string Propia { get { return Path.Combine(Roaming, "OpenClips"); } }
#endif
        public static string Instalada
        {
            get
            {
                string f = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Programs\opencapture\OpenCapture.exe");
                return File.Exists(f) ? f : null;
            }
        }
        public static void Abrir()
        {
            string f = Instalada;
            try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(f ?? Paginas) { WorkingDirectory = f != null ? Path.GetDirectoryName(f) : "" }); }
            catch (Exception e) { Registro.Log("Abrir OpenCapture: " + e.Message); }
        }

        public static bool Es(string exe) { return string.Equals(Path.GetFileName(exe ?? ""), "OpenCapture.exe", StringComparison.OrdinalIgnoreCase); }
        public static bool EsClave(string exe) { return exe != null && exe.StartsWith(Prefijo, StringComparison.Ordinal); }
        public static string Preajuste(string clave) { return clave.Substring(Prefijo.Length); }

        // What OpenCapture says about that window, or null if it doesn't mention it, the file is stale or it is being written.
        public static Consola Leer(IntPtr h)
        {
            try
            {
                if (!File.Exists(Archivo)) return null;
                string t; using (var f = new FileStream(Archivo, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) using (var r = new StreamReader(f, Encoding.UTF8)) t = r.ReadToEnd();
                var d = new JavaScriptSerializer().DeserializeObject(t) as Dictionary<string, object>; if (d == null) return null;
                uint pid = Convert.ToUInt32(d["pid"]); if (!Nativo.Vive(pid) || !Es(Nativo.RutaDe(pid))) return null;
                foreach (Dictionary<string, object> w in (System.Collections.IEnumerable)d["windows"])
                {
                    if (Convert.ToInt64(w["hwnd"]) != h.ToInt64()) continue;
                    object g, a; w.TryGetValue("game", out g); w.TryGetValue("audio", out a); string juego = (g as string ?? "").Trim(), n = Nombres.Limpio(juego);
                    return new Consola { Pid = pid, ConSenal = true.Equals(w["live"]), Clave = Prefijo + juego, Nombre = n.Length > 0 ? n : "OpenCapture", Audio = (a as string ?? "").Trim() };
                }
            }
            catch (Exception) { } // half written: it is read again in a second
            return null;
        }

        // What OpenClips is doing right now: which window it captures and whether a continuous recording is running ("no", "yes" or "saving").
        static string dicho;
        public static void Avisar(Hallazgo h, string graba, bool pausa)
        {
            try
            {
                string t = new JavaScriptSerializer().Serialize(new Dictionary<string, object> { { "app", "OpenClips" }, { "pid", System.Diagnostics.Process.GetCurrentProcess().Id },
                    { "hwnd", h != null && !h.Escritorio ? h.Ventana.ToInt64() : 0 }, { "recording", graba }, { "paused", pausa } });
                if (t == dicho) return;
                Directory.CreateDirectory(Propia); File.WriteAllText(Path.Combine(Propia, "estado.json"), t, new UTF8Encoding(false)); dicho = t;
            }
            catch (Exception) { } // being read: tried again in a second
        }
        public static void Callar() { try { File.Delete(Path.Combine(Propia, "estado.json")); } catch (Exception) { } }

        // So OpenCapture knows where OpenClips is.
        public static void Presentarse()
        {
            try
            {
                Directory.CreateDirectory(Propia); string f = Path.Combine(Propia, "app.json");
                string t = new JavaScriptSerializer().Serialize(new Dictionary<string, object> { { "app", "OpenClips" }, { "version", Actualizador.Numero }, { "exe", System.Reflection.Assembly.GetExecutingAssembly().Location }, { "grabar", true } }); // "grabar": it understands --grabar and --detener
                if (!File.Exists(f) || File.ReadAllText(f, Encoding.UTF8) != t) File.WriteAllText(f, t, new UTF8Encoding(false));
            }
            catch (Exception e) { Registro.Log("app.json: " + e.Message); }
        }
    }
}
