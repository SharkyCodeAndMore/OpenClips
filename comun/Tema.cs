using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace OpenClips
{
    // Themes shared by OpenRack, OpenCapture and OpenClips. The format is in OpenRack/docs/themes.md.
    // A theme is only data: everything is checked each time it is read, and what breaks a rule is skipped.
    public class TemaMalo : Exception { public TemaMalo(string porque) : base(porque) { } } // invalido, nuevo (made for a later version), oficial, disco

    // A picture of a theme, or one of the person's own.
    public class Foto
    {
        public string Archivo; public double Cubrir = 0.6, Borroso, Alto = 0.8, Opacidad = 1; public bool Izquierda;
        public Tema De; // null = the person's own
    }

    public class Tema
    {
        public string Id; public bool Oscuro; public Dictionary<string, object> Nombre;
        public Dictionary<string, uint> Colores = new Dictionary<string, uint>(); // the nine of the format, as AARRGGBB
        public Dictionary<string, Foto> Fotos = new Dictionary<string, Foto>();
        public string Titulo() { object s; return (string)(Nombre.TryGetValue(Txt.Idioma, out s) ? s : Nombre["en"]); }

        // Every color of OpenClips: its name, how it looks without a theme, and which color of the theme takes its place, at what strength.
        static readonly object[] tabla =
        {
            "Fondo", 0x0A0A0A, "background", 1.0,  "Lado", 0x111111, "surface", 1.0,  "Texto", 0xFFFFFF, "text", 1.0,  "Gris", 0x8C8C8C, "muted", 1.0,
            "Nav", 0xA8A8A8, "muted", 1.0,  "Elegido", 0x242424, "hover", 1.0,  "Apagado", 0x4A4A4A, "muted", 0.5,  "Linea", 0x1C1C1C, "line", 1.0,
            "Campo", 0x1A1A1A, "surface", 1.0,  "Boton", 0x1A1A1A, "raised", 1.0,  "Orilla", 0x1A1A1A, "line", 1.0,  "Encima", 0x2A2A2A, "hover", 1.0,
            "Fuerte", 0xFFFFFF, "accent", 1.0,  "SobreFuerte", 0x000000, "onAccent", 1.0,  "FuerteEncima", 0xD0D0D0, "accent", 0.85,
            "Foco", 0x888888, "accent", 1.0,  "FocoFuerte", 0x888888, "muted", 1.0, // the second one, for what can be filled with the accent
            "Riel", 0x2A2A2A, "hover", 1.0,  "OrillaRiel", 0x2A2A2A, "line", 1.0,  "Bola", 0x8A8A8A, "muted", 1.0,  "Rollo", 0x3A3A3A, "muted", 0.5,
            "Menu", 0x222222, "raised", 1.0,  "OrillaMenu", 0x333333, "line", 1.0,  "MenuEncima", 0x383838, "hover", 1.0,  "ListaEncima", 0x333333, "hover", 1.0,  "ListaApagada", 0x777777, "muted", 1.0,
            "Tarjeta", 0x121212, "surface", 1.0,  "OrillaTarjeta", 0x1E1E1E, "line", 1.0,  "OrillaAbierta", 0x464646, "muted", 0.6,  "Medidor", 0x262626, "hover", 1.0,
            // Notices, the recording clock and the other small windows
            "AvFondo", 0x000000, "raised", 1.0,  "AvTexto", 0xFFFFFF, "text", 1.0,  "AvGris", 0xAAAAAA, "muted", 1.0,  "AvLinea", 0x3C3C3C, "line", 1.0,
            "AvBoton", 0x222222, "hover", 1.0,  "AvFuerte", 0xFFFFFF, "accent", 1.0,  "AvSobre", 0x000000, "onAccent", 1.0,  "AvRiel", 0x303030, "hover", 1.0
        };
        // Without a theme, OpenClips as always.
        public static Dictionary<string, uint> Paleta(Tema t)
        {
            var r = new Dictionary<string, uint>();
            for (int i = 0; i < tabla.Length; i += 4)
            {
                uint c = 0xFF000000 | (uint)(int)tabla[i + 1];
                if (t != null) { c = t.Colores[(string)tabla[i + 2]]; c = (uint)Math.Round((c >> 24) * (double)tabla[i + 3]) << 24 | c & 0xFFFFFF; }
                r[(string)tabla[i]] = c;
            }
            r["Fondo"] |= 0xFF000000; // the window can't be see-through
            return r;
        }
        // "b" with "a" over it: "a" at strength n (0 to 1), besides its own transparency. The result is opaque.
        public static uint Sobre(uint a, uint b, double n = 1)
        {
            double k = (a >> 24) / 255.0 * n; uint r = 0xFF000000;
            for (int s = 0; s <= 16; s += 8) r |= (uint)Math.Round((a >> s & 255) * k + (b >> s & 255) * (1 - k)) << s;
            return r;
        }
    }

    public static class Temas
    {
        public static readonly string[] Oficiales = { "vitrina", "nogal", "papel", "arcade", "cenote", "cartucho" }; // they come inside the program
        static readonly string[] nueve = { "background", "surface", "raised", "hover", "text", "muted", "line", "accent", "onAccent" };
        const int MaxArchivo = 32 << 20, MaxFoto = 16 << 20, MaxJson = 64 << 10, MaxTemas = 200, MaxLado = 4096, MaxLadoElegida = 16384;
        const string Ext = ".opentheme";

        public static string Dir
        {
            get
            {
#if PRUEBA
                string p = Environment.GetEnvironmentVariable("OPENCLIPS_TEMAS"); if (p != null) return p;
#endif
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "OpenThemes");
            }
        }

        // ---- What is on screen ----
        // The theme that the apps share or, without one that works, the one chosen here. null = OpenClips as always.
        public static Tema Actual(Config c) { return Buscar(Activo()) ?? Buscar(c.Tema); }
        // The file is also the switch: while it exists, the three apps use the same theme.
        public static bool Compartido { get { return File.Exists(Path.Combine(Dir, "active.json")); } }
        static string Activo()
        {
            try { return Json(LeerArchivo(Path.Combine(Dir, "active.json"), 4096))["id"] as string; }
            catch { return null; }
        }
        // null stops sharing.
        public static void Compartir(string id)
        {
            string f = Path.Combine(Dir, "active.json");
            if (id != null) { Escribir("active.json", Encoding.UTF8.GetBytes("{\"format\":1,\"id\":\"" + id + "\"}")); return; }
            try { File.Delete(f); }
            catch (DirectoryNotFoundException) { } // there was nothing to turn off
            catch (Exception e) { Registro.Log("active.json: " + e.Message); throw new TemaMalo("disco"); }
        }
        // Date and size of what the apps share: when it changes, there is something new to show.
        public static string Sello()
        {
            var s = new StringBuilder();
            try
            {
                var l = Archivos(); l.Add(Path.Combine(Dir, "active.json")); l.Add(Path.Combine(Dir, "mine.json"));
                foreach (string f in l) { var i = new FileInfo(f); if (i.Exists) s.Append(i.Name).Append(i.Length).Append('.').Append(i.LastWriteTimeUtc.Ticks).Append('|'); }
            }
            catch (IOException) { } catch (UnauthorizedAccessException) { }
            return s.ToString();
        }
        static List<string> Archivos()
        {
            var l = new List<string>(); if (!Directory.Exists(Dir)) return l;
            foreach (string f in Directory.GetFiles(Dir, "*" + Ext)) if (f.EndsWith(Ext)) l.Add(f); // "*.ext" can also find longer extensions
            l.Sort(StringComparer.Ordinal); if (l.Count > MaxTemas) l.RemoveRange(MaxTemas, l.Count - MaxTemas); return l;
        }

        // ---- Themes ----
        public static List<Tema> Lista()
        {
            var l = new List<Tema>(); foreach (string id in Oficiales) l.Add(Buscar(id));
            try { foreach (string f in Archivos()) { string id = Path.GetFileNameWithoutExtension(f); if (Array.IndexOf(Oficiales, id) < 0) l.Add(Buscar(id)); } }
            catch (IOException) { } catch (UnauthorizedAccessException) { }
            l.RemoveAll(delegate(Tema t) { return t == null; }); return l;
        }
        // null if it isn't there or something in it is wrong.
        public static Tema Buscar(string id)
        {
            if (id == null || !Id.IsMatch(id)) return null;
            try { using (var s = Abrir(id)) { var t = Leer(new Zip(s)); return t.Id == id ? t : null; } }
            catch { return null; }
        }
        static Stream Abrir(string id)
        {
            if (Array.IndexOf(Oficiales, id) >= 0) return Assembly.GetExecutingAssembly().GetManifestResourceStream(id + Ext);
            return Compartida(Path.Combine(Dir, id + Ext));
        }
        // Lets the other apps replace the file while it is being read.
        static FileStream Compartida(string f) { return new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete); }

        // Checks the file and copies it whole to the shared folder.
        public static Tema Instalar(string ruta)
        {
            byte[] b; try { b = LeerArchivo(ruta, MaxArchivo); } catch (IOException) { throw new TemaMalo("disco"); } catch (UnauthorizedAccessException) { throw new TemaMalo("disco"); }
            Tema t; try { t = Leer(new Zip(new MemoryStream(b))); } catch (TemaMalo) { throw; } catch { throw new TemaMalo("invalido"); }
            if (Array.IndexOf(Oficiales, t.Id) >= 0) throw new TemaMalo("oficial");
            Escribir(t.Id + Ext, b); return t;
        }

        static readonly Regex Id = new Regex(@"\A(?!(con|prn|aux|nul|com[0-9]|lpt[0-9])\z)[a-z0-9][a-z0-9-]{0,39}\z"), Color = new Regex(@"\A#([0-9A-Fa-f]{6}|[0-9A-Fa-f]{8})\z"),
            Foto = new Regex(@"\A(images|mine)/[a-z0-9_-]{1,64}\.(png|jpg|jpeg|webp)\z");

        static Tema Leer(Zip z)
        {
            foreach (string n in z.Nombres) if (n != "theme.json" && n != "images/" && !(Foto.IsMatch(n) && n.StartsWith("images/"))) throw new TemaMalo("invalido");
            var j = Json(z.Leer("theme.json", MaxJson)); object v;
            if (!j.TryGetValue("format", out v) || !(v is int || v is long) || Convert.ToInt64(v) < 1) throw new TemaMalo("invalido");
            if (Convert.ToInt64(v) > 1) throw new TemaMalo("nuevo");
            var t = new Tema { Id = j["id"] as string, Nombre = Grupo(j["name"]) }; bool bien = t.Id != null && Id.IsMatch(t.Id);
            foreach (object n in t.Nombre.Values) bien &= Texto(n, 40);
            bien &= t.Nombre.TryGetValue("en", out v) && ((string)v).Trim() != "";
            if (j.TryGetValue("author", out v)) bien &= Texto(v, 80);
            if (j.TryGetValue("version", out v)) bien &= Texto(v, 20);
            if (j.TryGetValue("apps", out v)) Grupo(v); // openclips has no keys of its own yet
            string e = j["scheme"] as string; t.Oscuro = e == "dark"; bien &= t.Oscuro || e == "light";
            var c = Grupo(j["colors"]);
            foreach (string n in nueve)
            {
                string s = c[n] as string; if (s == null || !Color.IsMatch(s)) throw new TemaMalo("invalido");
                // Alpha goes last in the file and first here.
                t.Colores[n] = Convert.ToUInt32((s.Length == 9 ? s.Substring(7) : "FF") + s.Substring(1, 6), 16);
            }
            if (j.TryGetValue("images", out v)) t.Fotos = Fotos(Grupo(v), "images/", t);
            foreach (var f in t.Fotos.Values) bien &= z.Hay(f.Archivo);
            if (!bien) throw new TemaMalo("invalido"); return t;
        }
        static Dictionary<string, object> Grupo(object o) { var d = o as Dictionary<string, object>; if (d == null) throw new TemaMalo("invalido"); return d; }
        static bool Texto(object o, int max)
        {
            string s = o as string; if (s == null) return false; int n = 0;
            foreach (char c in s) { if (char.IsControl(c)) return false; if (!char.IsLowSurrogate(c)) n++; }
            return n <= max;
        }
        static Dictionary<string, Foto> Fotos(Dictionary<string, object> d, string carpeta, Tema de)
        {
            var r = new Dictionary<string, Foto>(); object v;
            foreach (string cual in new[] { "background", "character", "notice" })
            {
                if (!d.TryGetValue(cual, out v) || v == null) continue;
                var g = Grupo(v); var f = new Foto { Archivo = g["file"] as string, De = de };
                if (f.Archivo == null || !Foto.IsMatch(f.Archivo) || !f.Archivo.StartsWith(carpeta)) throw new TemaMalo("invalido");
                if (cual == "background") { f.Cubrir = Numero(g, "dim", 0.6, 0, 1); f.Borroso = Numero(g, "blur", 0, 0, 40); }
                if (cual == "character")
                {
                    f.Alto = Numero(g, "size", 0.8, 0.3, 1); f.Opacidad = Numero(g, "opacity", 1, 0.1, 1);
                    if (g.TryGetValue("side", out v)) { f.Izquierda = "left".Equals(v); if (!f.Izquierda && !"right".Equals(v)) throw new TemaMalo("invalido"); }
                }
                r[cual] = f;
            }
            return r;
        }
        static double Numero(Dictionary<string, object> d, string k, double normal, double min, double max)
        {
            object v; if (!d.TryGetValue(k, out v)) return normal;
            if (!(v is int || v is long || v is decimal || v is double)) throw new TemaMalo("invalido");
            double n = Convert.ToDouble(v); if (!(n >= min && n <= max)) throw new TemaMalo("invalido"); return n;
        }
        // The .NET reader also takes things that aren't JSON, such as 'this' or keys without quotes, so the other apps would refuse a theme that works here.
        static readonly Regex Cadena = new Regex(@"""(?>(?:[^""\\\x00-\x1f]|\\(?:[""\\/bfnrt]|u[0-9a-fA-F]{4}))*)"""), Suelto = new Regex(@"\A(?:[\s{}\[\],:0-9eE+.-]|true|false|null)*\z");
        static Dictionary<string, object> Json(byte[] b)
        {
            string s = new UTF8Encoding(false, true).GetString(b); if (s.StartsWith("\uFEFF", StringComparison.Ordinal)) s = s.Substring(1);
            if (!Suelto.IsMatch(Cadena.Replace(s, "0"))) throw new TemaMalo("invalido");
            return Grupo(new JavaScriptSerializer().DeserializeObject(s));
        }

        // ---- Pictures ----
        // The person's own, over any theme: mine.json and the files in mine/. If something in it is wrong, as if there were none.
        public static Dictionary<string, Foto> Mias() { try { return Fotos(Grupo(Mio()["images"]), "mine/", null); } catch { return new Dictionary<string, Foto>(); } }
        static Dictionary<string, object> Mio() { return Json(LeerArchivo(Path.Combine(Dir, "mine.json"), MaxJson)); }
        // The person's wins over the theme's. null if there is none.
        public static Foto Cual(string cual, Tema t, Dictionary<string, Foto> mias) { Foto f; return mias.TryGetValue(cual, out f) || t != null && t.Fotos.TryGetValue(cual, out f) ? f : null; }

        // The file of a picture, already checked. null if it can't be used.
        public static byte[] Bytes(Foto f)
        {
            try
            {
                byte[] b;
                if (f.De == null) b = LeerArchivo(Path.Combine(Dir, f.Archivo), MaxFoto);
                else using (var s = Abrir(f.De.Id)) { var z = new Zip(s); Leer(z); b = z.Leer(f.Archivo, MaxFoto); }
                return Medida(b, MaxLado) != null && Entera(b) ? b : null;
            }
            catch { return null; }
        }
        // Windows opens a PNG or WebP cut in half and leaves the rest blank.
        static bool Entera(byte[] b)
        {
            if (b[0] == 'R') return 8 + BitConverter.ToUInt32(b, 4) <= b.Length;
            if (b[0] != 0x89) return true;
            for (long i = 8; i + 12 <= b.Length; ) { int p = (int)i; if (b[p + 4] == 'I' && b[p + 5] == 'E' && b[p + 6] == 'N' && b[p + 7] == 'D') return true; i += 12 + ((long)b[p] << 24 | (long)b[p + 1] << 16 | (long)b[p + 2] << 8 | b[p + 3]); }
            return false;
        }
        public static int[] Medida(Foto f) { var b = Bytes(f); return b == null ? null : Medida(b, MaxLado); }
        // Changes when the picture is another one, even with the same name.
        public static string Marca(Foto f)
        {
            string a = f.De == null ? f.Archivo : f.De.Id + Ext; var i = new FileInfo(Path.Combine(Dir, a));
            return a + "|" + f.Archivo + "|" + (i.Exists ? i.Length + "." + i.LastWriteTimeUtc.Ticks : "");
        }
        // The one that the person picked, before making it smaller. It is only read.
        public static byte[] Elegida(string ruta) { var b = LeerArchivo(ruta, 2 * MaxArchivo); if (Medida(b, MaxLadoElegida) == null) throw new TemaMalo("invalido"); return b; }

        // Saves the copy with a new name, so nobody reads half of it, and returns that name for mine.json.
        public static string Guardar(string cual, byte[] b, string ext)
        {
            if (b.Length > MaxFoto || Medida(b, MaxLado) == null) throw new TemaMalo("invalido");
            string n = "mine/" + cual + "-" + (long)(DateTime.UtcNow - new DateTime(1970, 1, 1)).TotalMilliseconds + ext;
            Escribir(n, b); return n;
        }
        // Changes one picture in mine.json, or takes it off with null. The rest stays as it is, even what OpenClips doesn't know.
        public static void Poner(string cual, Foto f)
        {
            var viejas = Mias(); Dictionary<string, object> j = null, im = null, x = null; object v;
            if (viejas.Count > 0) { j = Mio(); im = Grupo(j["images"]); } // damaged or missing: starts over
            if (im == null) { j = new Dictionary<string, object> { { "format", 1 } }; im = new Dictionary<string, object>(); j["images"] = im; }
            if (f == null) im.Remove(cual);
            else
            {
                x = im.TryGetValue(cual, out v) && v != null ? Grupo(v) : new Dictionary<string, object>(); x["file"] = f.Archivo; im[cual] = x;
                if (cual == "background") { x["dim"] = Math.Round(f.Cubrir, 2); x["blur"] = Math.Round(f.Borroso); }
                if (cual == "character") { x["side"] = f.Izquierda ? "left" : "right"; x["size"] = Math.Round(f.Alto, 2); x["opacity"] = Math.Round(f.Opacidad, 2); }
            }
            Escribir("mine.json", Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(j)));
            // The copy that is no longer used. The file that the person picked is somewhere else.
            Foto antes; if (!viejas.TryGetValue(cual, out antes)) return;
            foreach (var k in Mias().Values) if (k.Archivo == antes.Archivo) return;
            try { File.Delete(Path.Combine(Dir, antes.Archivo)); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }

        // Width and height from the header of a real PNG, JPEG or WebP. null if it is something else or too large.
        public static int[] Medida(byte[] b, int max)
        {
            int w = 0, h = 0; Func<int, string> t = delegate(int i) { return i + 4 <= b.Length ? Encoding.ASCII.GetString(b, i, 4) : ""; };
            if (b.Length > 24 && b[0] == 0x89 && t(1).StartsWith("PNG") && b[4] == 13 && b[5] == 10 && b[6] == 26 && b[7] == 10 && t(12) == "IHDR") { w = b[16] << 24 | b[17] << 16 | b[18] << 8 | b[19]; h = b[20] << 24 | b[21] << 16 | b[22] << 8 | b[23]; }
            else if (b.Length > 30 && t(0) == "RIFF" && t(8) == "WEBP")
            {
                if (t(12) == "VP8X") { w = 1 + (b[24] | b[25] << 8 | b[26] << 16); h = 1 + (b[27] | b[28] << 8 | b[29] << 16); }
                else if (t(12) == "VP8L" && b[20] == 0x2F) { w = 1 + (b[21] | (b[22] & 0x3F) << 8); h = 1 + (b[22] >> 6 | b[23] << 2 | (b[24] & 0x0F) << 10); }
                else if (t(12) == "VP8 " && b[23] == 0x9D && b[24] == 1 && b[25] == 0x2A) { w = (b[26] | b[27] << 8) & 0x3FFF; h = (b[28] | b[29] << 8) & 0x3FFF; }
            }
            else if (b.Length > 4 && b[0] == 0xFF && b[1] == 0xD8 && b[2] == 0xFF)
                for (int i = 2; i + 9 < b.Length && b[i] == 0xFF; )
                {
                    int m = b[i + 1]; if (m == 0xFF) { i++; continue; }
                    if (m >= 0xC0 && m <= 0xCF && m != 0xC4 && m != 0xC8 && m != 0xCC) { h = b[i + 5] << 8 | b[i + 6]; w = b[i + 7] << 8 | b[i + 8]; break; }
                    if (m == 0xDA || m == 0xD9) break;
                    i += 2 + (b[i + 2] << 8 | b[i + 3]);
                }
            return w >= 1 && h >= 1 && w <= max && h <= max ? new[] { w, h } : null;
        }

        // ---- Files ----
        static byte[] LeerArchivo(string f, int max)
        {
            using (var s = Compartida(f)) { if (s.Length > max) throw new TemaMalo("invalido"); return Zip.Hasta(s, max); }
        }
        // Written aside and renamed: another app may be reading.
        static void Escribir(string nombre, byte[] b)
        {
            string f = Path.Combine(Dir, nombre), tmp = f + "." + System.Diagnostics.Process.GetCurrentProcess().Id + ".tmp";
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(f));
                File.WriteAllBytes(tmp, b);
                for (int i = 0; ; i++)
                    try { if (File.Exists(f)) File.Replace(tmp, f, null); else File.Move(tmp, f); return; }
                    catch (IOException) { if (i == 5) throw; System.Threading.Thread.Sleep(40); }
            }
            catch (Exception e) { Registro.Log(nombre + ": " + e.Message); throw new TemaMalo("disco"); }
            finally { try { File.Delete(tmp); } catch { } }
        }

        // The zip of a theme. .NET's own reader hides what has to be checked: the exact names, encryption and links.
        class Zip
        {
            class Entrada { public int Metodo; public uint Suma; public int Junto, Tam; public long Donde; }
            readonly Stream s; readonly Dictionary<string, Entrada> todo = new Dictionary<string, Entrada>();
            public IEnumerable<string> Nombres { get { return todo.Keys; } }
            public bool Hay(string n) { return todo.ContainsKey(n); }

            public Zip(Stream x)
            {
                s = x; if (s.Length > MaxArchivo) throw new TemaMalo("invalido");
                var c = Trozo(Math.Max(0, s.Length - 65557), (int)Math.Min(s.Length, 65557)); int i = c.Length - 22; // the end of the zip, before a comment
                while (i >= 0 && !(N4(c, i) == 0x06054B50 && i + 22 + N2(c, i + 20) <= c.Length)) i--;
                if (i < 0) throw new TemaMalo("invalido");
                int cuantas = N2(c, i + 10); long largo = N4(c, i + 12), inicio = s.Length - c.Length + i - largo, corre = inicio - N4(c, i + 16);
                if (cuantas > 32 || N2(c, i + 8) != cuantas || inicio < 0 || corre < 0) throw new TemaMalo("invalido");
                var d = Trozo(inicio, (int)largo); int p = 0;
                for (int n = 0; n < cuantas; n++)
                {
                    if (N4(d, p) != 0x02014B50) throw new TemaMalo("invalido");
                    int l = N2(d, p + 28); uint junto = N4(d, p + 20), tam = N4(d, p + 24);
                    var e = new Entrada { Metodo = N2(d, p + 10), Suma = N4(d, p + 16), Junto = (int)Math.Min(junto, int.MaxValue), Tam = (int)Math.Min(tam, int.MaxValue), Donde = corre + N4(d, p + 42) };
                    bool cifrada = (N2(d, p + 8) & 0x2041) != 0, liga = (N4(d, p + 38) >> 16 & 0xF000) == 0xA000;
                    if (cifrada || liga || e.Metodo != 0 && e.Metodo != 8 || e.Tam > MaxFoto || e.Junto > MaxArchivo) throw new TemaMalo("invalido");
                    todo[Encoding.GetEncoding(28591).GetString(d, p + 46, l)] = e; // one character per byte, just as it is stored
                    p += 46 + l + N2(d, p + 30) + N2(d, p + 32);
                }
            }
            public byte[] Leer(string n, int max)
            {
                Entrada e; if (!todo.TryGetValue(n, out e)) throw new TemaMalo("invalido");
                var c = Trozo(e.Donde, 30); if (N4(c, 0) != 0x04034B50) throw new TemaMalo("invalido");
                Stream m = new MemoryStream(Trozo(e.Donde + 30 + N2(c, 26) + N2(c, 28), e.Junto)); if (e.Metodo == 8) m = new DeflateStream(m, CompressionMode.Decompress);
                byte[] b; using (m) b = Hasta(m, max);
                if (b.Length != e.Tam || Crc(b) != e.Suma) throw new TemaMalo("invalido"); return b;
            }
            // Stops at the limit, whatever size the file says it has.
            public static byte[] Hasta(Stream m, int max)
            {
                using (var r = new MemoryStream())
                {
                    var b = new byte[81920]; int n;
                    while ((n = m.Read(b, 0, b.Length)) > 0) { if (r.Length + n > max) throw new TemaMalo("invalido"); r.Write(b, 0, n); }
                    return r.ToArray();
                }
            }
            byte[] Trozo(long donde, int n)
            {
                if (donde < 0 || n < 0 || donde + n > s.Length) throw new TemaMalo("invalido");
                var b = new byte[n]; s.Position = donde; for (int i = 0, k; i < n; i += k) if ((k = s.Read(b, i, n - i)) <= 0) throw new TemaMalo("invalido"); return b;
            }
            static int N2(byte[] b, int i) { return b[i] | b[i + 1] << 8; }
            static uint N4(byte[] b, int i) { return (uint)(b[i] | b[i + 1] << 8 | b[i + 2] << 16 | b[i + 3] << 24); }
            static uint Crc(byte[] b)
            {
                var t = new uint[256]; for (uint i = 0; i < 256; i++) { uint k = i; for (int j = 0; j < 8; j++) k = (k & 1) != 0 ? 0xEDB88320 ^ k >> 1 : k >> 1; t[i] = k; }
                uint c = 0xFFFFFFFF; foreach (byte x in b) c = t[(c ^ x) & 255] ^ c >> 8; return ~c;
            }
        }
    }
}
