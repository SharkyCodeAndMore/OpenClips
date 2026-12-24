using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;

namespace OpenClips
{
    // Free space and where to save when the chosen folder can't be used.
    public static class Disco
    {
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool GetDiskFreeSpaceEx(string dir, out ulong libre, out ulong total, out ulong todos);

        public const long Reserva = 1500000000L; // a recording stops here, so the video can be closed properly

        // Bytes this user can write there, network folders included. -1 if the disk isn't connected.
        public static long Libre(string dir)
        {
#if PRUEBA
            try { foreach (string l in File.ReadAllLines(Path.Combine(Config.Dir, "libre.txt"))) { var x = l.Split('|'); if (dir.StartsWith(x[0], StringComparison.OrdinalIgnoreCase)) return long.Parse(x[1]); } } catch (IOException) { }
#endif
            try
            {
                for (string d = Path.GetFullPath(dir); d != null; d = Path.GetDirectoryName(d))
                {
                    ulong a, b, c;
                    if (Directory.Exists(d)) return GetDiskFreeSpaceEx(d.EndsWith("\\") ? d : d + "\\", out a, out b, out c) ? (long)Math.Min(a, long.MaxValue) : -1;
                }
            }
            catch (Exception e) { Registro.Log("Espacio en " + dir + ": " + e.Message); }
            return -1;
        }

        // The chosen folder and, if it isn't there or has no room, the usual one in Videos. Empty if neither works.
        public static List<string> Donde(string carpeta, long falta)
        {
            var l = new List<string>(); string otra = new Config().Carpeta;
            if (Libre(carpeta) >= falta) l.Add(carpeta);
            if (!Igual(otra, carpeta) && Libre(otra) >= falta) l.Add(otra);
            return l;
        }
        static bool Igual(string a, string b) { return string.Equals(a.TrimEnd('\\'), b.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase); }
        public static bool Dentro(string archivo, string carpeta) { return archivo.StartsWith(carpeta.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase); }
        public static string Gb(long b) { return (b / 1e9).ToString(b < 10000000000L ? "0.0" : "0"); }
    }
}
