using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO.MemoryMappedFiles;
using System.Text;
using System.Threading;

namespace OpenClips
{
    // Level of each channel, for the settings window. The tray, which is the one recording, writes it in shared memory
    // only while the window asks for it (the "Medidor" event exists).
    public static class Medidor
    {
        const int Tam = 2048;
        static string Evento { get { return Actualizador.Prefijo + "Medidor"; } }
        static string Memoria { get { return Actualizador.Prefijo + "Niveles"; } }

        // ---- Settings side ----
        public class Lector : IDisposable
        {
            readonly EventWaitHandle pide = new EventWaitHandle(false, EventResetMode.ManualReset, Evento);
            readonly MemoryMappedFile m = MemoryMappedFile.CreateOrOpen(Memoria, Tam); readonly MemoryMappedViewAccessor v;
            int vuelta; DateTime llego;
            public Lector() { v = m.CreateViewAccessor(); vuelta = v.ReadInt32(0); }

            // Peak of each channel, 0 to 1, since the last write. Null if the tray isn't recording.
            public Dictionary<string, double> Leer()
            {
                int n = v.ReadInt32(0); if (n != vuelta) { vuelta = n; llego = DateTime.UtcNow; }
                if ((DateTime.UtcNow - llego).TotalSeconds > 1.5) return null;
                var b = new byte[Tam - 8]; int k = Math.Min(b.Length, Math.Max(0, v.ReadInt32(4))); v.ReadArray(8, b, 0, k);
                var r = new Dictionary<string, double>();
                foreach (string s in Encoding.UTF8.GetString(b, 0, k).Split(';'))
                {
                    int i = s.LastIndexOf('='); double d;
                    if (i > 0 && double.TryParse(s.Substring(i + 1), NumberStyles.Float, CultureInfo.InvariantCulture, out d)) r[s.Substring(0, i)] = d;
                }
                return r;
            }
            public void Dispose() { pide.Dispose(); v.Dispose(); m.Dispose(); }
        }

        // Whether there is a game open or a recording going, so the window doesn't draw more than it needs. The buffer of the desktop and the consoles in OpenCapture don't count.
        public static bool Ocupada { get { EventWaitHandle e; if (!EventWaitHandle.TryOpenExisting(Actualizador.Prefijo + "Ocupada", out e)) return false; e.Dispose(); return true; } }

        // ---- Tray side ----
        static EventWaitHandle ocupada;
        public static void Ocupar(bool si)
        {
            if (si == (ocupada != null)) return;
            if (si) ocupada = new EventWaitHandle(false, EventResetMode.ManualReset, Actualizador.Prefijo + "Ocupada"); else { ocupada.Dispose(); ocupada = null; }
        }
        public static bool Pedido { get { EventWaitHandle e; if (!EventWaitHandle.TryOpenExisting(Evento, out e)) return false; e.Dispose(); return true; } }
        static int cuenta = Environment.TickCount;
        public static void Escribir(IEnumerable<KeyValuePair<string, double>> niveles)
        {
            var s = new StringBuilder(); foreach (var k in niveles) s.Append(k.Key + "=" + k.Value.ToString("0.00000", CultureInfo.InvariantCulture) + ";");
            var b = Encoding.UTF8.GetBytes(s.ToString()); if (b.Length > Tam - 8) return;
            using (var m = MemoryMappedFile.CreateOrOpen(Memoria, Tam)) using (var v = m.CreateViewAccessor()) { v.WriteArray(8, b, 0, b.Length); v.Write(4, b.Length); v.Write(0, ++cuenta); }
        }
    }
}
