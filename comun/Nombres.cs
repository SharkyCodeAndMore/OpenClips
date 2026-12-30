using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace OpenClips
{
    // Rules to tell whether a program is a game and what it is called.
    public static class Nombres
    {
        static readonly HashSet<string> nunca = new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
            "explorer","chrome","msedge","firefox","brave","opera","opera_gx","vivaldi","arc","zen","iexplore",
            "vlc","mpc-hc64","mpc-be64","mpv","ffplay","wmplayer","microsoft.media.player","video.ui","photos","potplayermini64","kodi","plex","stremio","netflix",
            "resolve","afterfx","adobe premiere pro","photoshop","illustrator","affinity","designer","photo","publisher","blender","unity","unrealeditor","godot",
            "code","cursor","devenv","rider64","windowsterminal","powershell","cmd","claude","notepad",
            "discord","slack","teams","ms-teams","zoom","whatsapp","whatsapp.root","telegram","spotify",
            "obs64","obs32","nvidia app","nvidia overlay","medal","opencapture","openclips","switch viewer","screenclippinghost","snippingtool",
            "steam","steamwebhelper","epicgameslauncher","galaxyclient","battle.net","riotclientux","riotclientservices","riot client","eadesktop","upc","xboxpcapp","gamebar",
            "razerappengine","msedgewebview2","nvcontainer","lghub","icue","systemsettings","wallpaper32","wallpaper64","lockapp","logonui","searchhost","startmenuexperiencehost","shellexperiencehost","applicationframehost","textinputhost","dwm","taskmgr",
            "powerpnt","winword","excel","acrobat","acrord32","rustdesk","anydesk","teamviewer","parsecd","moonlight","mstsc","vmware","virtualboxvm","crashreportclient" };

        public static bool Descartado(string exe)
        {
            return nunca.Contains(Path.GetFileNameWithoutExtension(exe))
                || exe.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.Windows) + "\\", StringComparison.OrdinalIgnoreCase);
        }

        // Name according to the store it comes from, or null if it isn't in any known library.
        public static string DeTienda(string exe)
        {
            try
            {
                Match m = Regex.Match(exe, @"^(.*\\steamapps)\\common\\([^\\]+)\\", RegexOptions.IgnoreCase);
                if (m.Success)
                {
                    string dir = m.Groups[2].Value;
                    if (Regex.IsMatch(dir, "^(OBS Studio|wallpaper_engine|SteamVR|Steamworks Shared|Blender|Aseprite|Borderless Gaming|Lossless Scaling)$", RegexOptions.IgnoreCase)) return null;
                    foreach (string f in Directory.GetFiles(m.Groups[1].Value, "appmanifest_*.acf"))
                    {
                        string t = File.ReadAllText(f, Encoding.UTF8);
                        Match d = Regex.Match(t, "\"installdir\"\\s+\"([^\"]+)\"");
                        if (d.Success && string.Equals(d.Groups[1].Value, dir, StringComparison.OrdinalIgnoreCase))
                        {
                            Match n = Regex.Match(t, "\"name\"\\s+\"([^\"]+)\"");
                            if (n.Success) return Limpio(n.Groups[1].Value);
                        }
                    }
                    return Limpio(dir);
                }
                m = Regex.Match(exe, @"\\XboxGames\\([^\\]+)\\", RegexOptions.IgnoreCase);
                if (m.Success) return Limpio(m.Groups[1].Value);
                string epic = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), @"Epic\EpicGamesLauncher\Data\Manifests");
                if (Directory.Exists(epic))
                    foreach (string f in Directory.GetFiles(epic, "*.item"))
                    {
                        var j = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(File.ReadAllText(f, Encoding.UTF8));
                        object lug, nom;
                        if (j.TryGetValue("InstallLocation", out lug) && j.TryGetValue("DisplayName", out nom)
                            && exe.StartsWith(lug.ToString().Replace('/', '\\').TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase)) return Limpio(nom.ToString());
                    }
                m = Regex.Match(exe, @"\\(Riot Games|GOG Galaxy\\Games|GOG Games|EA Games|Ubisoft Game Launcher\\games)\\([^\\]+)\\", RegexOptions.IgnoreCase);
                if (m.Success && !m.Groups[2].Value.StartsWith("Riot Client", StringComparison.OrdinalIgnoreCase)) return Limpio(m.Groups[2].Value);
            }
            catch (Exception e) { Registro.Log("Nombre de tienda: " + e.Message); }
            return null;
        }

        public static string DePrograma(string exe, string titulo)
        {
            string n = null;
            try { var v = FileVersionInfo.GetVersionInfo(exe); n = v.ProductName; if (string.IsNullOrWhiteSpace(n)) n = v.FileDescription; } catch { }
            if (string.IsNullOrWhiteSpace(n) || Regex.IsMatch(n, "unreal|unity|bootstrap|java|openjdk|electron", RegexOptions.IgnoreCase)) n = titulo;
            n = Limpio(n ?? "");
            return ConEspacios(exe, n.Length > 0 ? n : Limpio(Path.GetFileNameWithoutExtension(exe)));
        }

        // "SilverPalace" becomes "Silver Palace" when one of its folders is written that way.
        public static string ConEspacios(string exe, string n)
        {
            if (n.IndexOf(' ') >= 0) return n;
            foreach (string d in exe.Split('\\'))
                if (d.IndexOf(' ') > 0 && string.Equals(d.Replace(" ", ""), n, StringComparison.OrdinalIgnoreCase)) return Limpio(d);
            return n;
        }

        // Removes trademark symbols and characters that Windows doesn't allow in folders.
        public static string Limpio(string s)
        {
            s = Regex.Replace(s, "[\u2122\u00AE\u00A9]", "");
            s = Regex.Replace(s, "[<>:\"/\\\\|?*\\x00-\\x1F]", " ");
            s = Regex.Replace(s, "\\s+", " ").Trim().TrimEnd('.', ' ');
            if (s.Length > 80) s = s.Substring(0, 80).Trim();
            return s;
        }

        // "Micrófono" -> "Microfono".
        public static string SinAcentos(string s)
        {
            var b = new System.Text.StringBuilder();
            foreach (char x in s.Normalize(System.Text.NormalizationForm.FormD))
                if (System.Globalization.CharUnicodeInfo.GetUnicodeCategory(x) != System.Globalization.UnicodeCategory.NonSpacingMark) b.Append(x);
            return b.ToString().Normalize(System.Text.NormalizationForm.FormC);
        }
    }
}
