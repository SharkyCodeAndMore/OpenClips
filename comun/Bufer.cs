using System;
using System.Collections.Generic;
using System.IO;

namespace OpenClips
{
    // A piece of video (one second, starting at a keyframe), in absolute clock seconds.
    public class Trozo
    {
        public string Firma; // same size and encoder: they can be joined
        public double Inicio, Fin;
        public readonly List<byte[]> Bloques = new List<byte[]>();
        public int Usos; public bool Fuera; // in use by the continuous recording; already out of the buffer
        public int EnUltimo; // bytes used in the last block
        public long Bytes() { long n = EnUltimo; for (int i = 0; i < Bloques.Count - 1; i++) n += Bloques[i].Length; return n; }
    }

    // Reads the MPEG-TS that FFmpeg produces and keeps only the last seconds in RAM.
    public class BuferVideo
    {
        readonly object candado = new object();
        readonly List<Trozo> trozos = new List<Trozo>();
        readonly byte[] resto = new byte[188];
        int nResto;
        byte[] pat, pmt;
        Trozo actual;
        // The buffer clock only advances while recording: it pauses when minimized and then continues with no gap.
        string firma = "";
        double origen, cero = -1;
        int cuenta;
        // Fixed blocks that get reused: RAM stays at the size of the video.
        const int Bloque = 188 * 2788; // 512 KB
        readonly Stack<byte[]> libres = new Stack<byte[]>();
        int leyendo; // clips being written; meanwhile, nothing is reused
        readonly List<Trozo> esperan = new List<Trozo>(); // out of the buffer, but maybe in a clip being written
        long tirado; // memory dropped since the last cleanup
        public double Segundos = 60;
        public long Cuadros;

        // Returns how far the buffer clock fell behind the real one.
        public double NuevaSesion(double t0, string firmaNueva, double cuadro)
        {
            lock (candado)
            {
                origen = trozos.Count > 0 ? trozos[trozos.Count - 1].Fin + cuadro : t0;
                if (cero < 0) cero = origen;
                firma = firmaNueva; actual = null; nResto = 0; pat = pmt = null; Cuadros = 0;
                return t0 - origen;
            }
        }

        static void Marca(byte[] p, int o, long v)
        {
            p[o] = (byte)((p[o] & 0xF1) | (int)((v >> 29) & 0x0E)); p[o + 1] = (byte)(v >> 22);
            p[o + 2] = (byte)(((v >> 14) & 0xFE) | 1); p[o + 3] = (byte)(v >> 7); p[o + 4] = (byte)(((v << 1) & 0xFE) | 1);
        }
        static long Marca(byte[] p, int o)
        {
            return ((long)(p[o] & 0x0E) << 29) | ((long)p[o + 1] << 22) | ((long)(p[o + 2] & 0xFE) << 14) | ((long)p[o + 3] << 7) | ((long)p[o + 4] >> 1);
        }

        public void Vaciar()
        {
            lock (candado)
            {
                int n = libres.Count; foreach (var z in trozos) n += z.Bloques.Count;
                trozos.Clear(); libres.Clear(); actual = null; cero = -1; Tirar(n); // the cleanup goes last: before, everything would still be in use
            }
        }

        void Escribir(Trozo z, byte[] p)
        {
            if (z.Bloques.Count == 0 || z.EnUltimo == Bloque) { z.Bloques.Add(libres.Count > 0 ? libres.Pop() : new byte[Bloque]); z.EnUltimo = 0; }
            Buffer.BlockCopy(p, 0, z.Bloques[z.Bloques.Count - 1], z.EnUltimo, 188); z.EnUltimo += 188;
        }
        void Quitar(int i)
        {
            trozos[i].Fuera = true;
            if (trozos[i].Usos == 0) Reciclar(trozos[i]);
            trozos.RemoveAt(i);
        }
        void Reciclar(Trozo z)
        {
            if (leyendo > 0) { esperan.Add(z); return; }
            foreach (var b in z.Bloques) if (libres.Count < 64) libres.Push(b); else Tirar(1);
        }
        // When a light scene follows a heavy one, blocks are left over. .NET would take its time and use twice the RAM: it is asked to clean up.
        void Tirar(int bloques)
        {
            tirado += (long)bloques * Bloque; if (tirado < 100000000) return;
            tirado = 0; System.Threading.ThreadPool.QueueUserWorkItem(delegate { GC.Collect(); });
        }

        public double UltimoFin() { lock (candado) return trozos.Count > 0 ? trozos[trozos.Count - 1].Fin : -1; }
        public double UltimoInicio() { lock (candado) return trozos.Count > 0 ? trozos[trozos.Count - 1].Inicio : -1; }

        // The first piece that starts after "ultimo", or null. "dejar" is how many of the newest ones are left alone. Finish with Devolver().
        public Trozo Siguiente(double ultimo, int dejar, double cuadro, out double hasta)
        {
            hasta = 0;
            lock (candado)
            {
                int i = trozos.Count; while (i > 0 && trozos[i - 1].Inicio > ultimo + 0.0005) i--;
                if (i >= trozos.Count - dejar) return null;
                var z = trozos[i]; hasta = z.Fin + cuadro;
                if (i + 1 < trozos.Count && trozos[i + 1].Firma == z.Firma && trozos[i + 1].Inicio - z.Fin < 0.5) hasta = trozos[i + 1].Inicio;
                if (i == trozos.Count - 1) actual = null; // only with capture stopped: it must not grow anymore
                z.Usos++; return z;
            }
        }
        public void Devolver(Trozo z) { lock (candado) { if (--z.Usos == 0 && z.Fuera) Reciclar(z); } }

        public void Agregar(byte[] b, int n)
        {
            lock (candado)
            {
                int i = 0;
                while (i < n)
                {
                    int k = Math.Min(188 - nResto, n - i);
                    Buffer.BlockCopy(b, i, resto, nResto, k);
                    nResto += k; i += k;
                    if (nResto == 188) { Paquete(resto); nResto = 0; }
                }
            }
        }

        void Paquete(byte[] p)
        {
            if (p[0] != 0x47) return;
            int pid = ((p[1] & 0x1F) << 8) | p[2];
            if (pid == 0) { pat = (byte[])p.Clone(); return; }
            if (pid == 0x1000) { pmt = (byte[])p.Clone(); return; }
            if (pid != 0x100) return;
            bool inicio = (p[1] & 0x40) != 0, clave = false;
            int o = 4; long mas = (long)Math.Round((origen - cero) * 90000), tope = (1L << 33) - 1;
            if ((p[3] & 0x20) != 0)
            {
                if (p[4] > 0) clave = (p[5] & 0x40) != 0;
                if (p[4] > 6 && (p[5] & 0x10) != 0) // stream clock (PCR)
                {
                    long r = (((long)p[6] << 25) | ((long)p[7] << 17) | ((long)p[8] << 9) | ((long)p[9] << 1) | ((long)p[10] >> 7)) + mas & tope;
                    p[6] = (byte)(r >> 25); p[7] = (byte)(r >> 17); p[8] = (byte)(r >> 9); p[9] = (byte)(r >> 1); p[10] = (byte)((p[10] & 0x7F) | (int)((r & 1) << 7));
                }
                o = 5 + p[4];
            }
            if ((p[3] & 0x10) != 0) cuenta = (cuenta + 1) & 15;
            p[3] = (byte)((p[3] & 0xF0) | cuenta);
            if (inicio && o + 14 <= 188 && p[o] == 0 && p[o + 1] == 0 && p[o + 2] == 1 && (p[o + 7] & 0x80) != 0)
            {
                long pts = Marca(p, o + 9);
                Marca(p, o + 9, pts + mas & tope);
                if ((p[o + 7] & 0x40) != 0 && o + 19 <= 188) Marca(p, o + 14, Marca(p, o + 14) + mas & tope);
                double t = origen + pts / 90000.0;
                Cuadros++;
                if (clave && pat != null && pmt != null)
                {
                    actual = new Trozo { Firma = firma, Inicio = t, Fin = t };
                    Escribir(actual, pat); Escribir(actual, pmt);
                    trozos.Add(actual);
                    while (trozos.Count > 2 && trozos[1].Inicio < t - Segundos - 1) Quitar(0);
                }
                if (actual != null && t > actual.Fin) actual.Fin = t;
            }
            if (actual != null) Escribir(actual, p);
        }

        // Picks the last continuous stretch, without copying it. Null if there is no video. Always finish with Soltar().
        public List<ArraySegment<byte>> Tomar(double cuadro, out double ini, out double fin)
        {
            ini = fin = 0;
            var sel = new List<ArraySegment<byte>>();
            lock (candado)
            {
                int u = trozos.Count - 1;
                leyendo++;
                if (u < 0) return null;
                fin = trozos[u].Fin + cuadro;
                int i = u;
                while (i > 0 && trozos[i].Inicio > fin - Segundos && trozos[i - 1].Firma == trozos[i].Firma && trozos[i].Inicio - trozos[i - 1].Fin < 0.5) i--;
                ini = trozos[i].Inicio;
                for (; i <= u; i++) for (int k = 0; k < trozos[i].Bloques.Count; k++)
                    sel.Add(new ArraySegment<byte>(trozos[i].Bloques[k], 0, k < trozos[i].Bloques.Count - 1 ? Bloque : trozos[i].EnUltimo));
            }
            return sel;
        }
        // A copy of the last second or two, to take a picture from it, and how long it lasts. Null if there is no video.
        public byte[] Ultimo(out double dura)
        {
            dura = 0;
            lock (candado)
            {
                int u = trozos.Count - 1; if (u < 0) return null;
                int i = u > 0 && trozos[u].Fin - trozos[u].Inicio < 0.2 && trozos[u - 1].Firma == trozos[u].Firma && trozos[u].Inicio - trozos[u - 1].Fin < 0.5 ? u - 1 : u;
                dura = trozos[u].Fin - trozos[i].Inicio;
                using (var m = new System.IO.MemoryStream())
                {
                    for (; i <= u; i++) for (int k = 0; k < trozos[i].Bloques.Count; k++) m.Write(trozos[i].Bloques[k], 0, k < trozos[i].Bloques.Count - 1 ? Bloque : trozos[i].EnUltimo);
                    return m.ToArray();
                }
            }
        }
        public void Soltar()
        {
            lock (candado)
            {
                if (--leyendo > 0) return;
                foreach (var z in esperan) Reciclar(z); esperan.Clear();
            }
        }
    }

    // Audio of one track (48 kHz, stereo, 16-bit), placed by its capture time.
    public class PistaAudio
    {
        public const int Hz = 48000;
        readonly object candado = new object();
        short[] anillo = new short[2];
        long capacidad = 1, cabeza = -1, piso; // in samples of the buffer clock
        double atraso; bool pausada, exacto;

        public void Pausar() { lock (candado) pausada = true; }

        // For a track added while already recording: same clock as the others.
        public void Como(PistaAudio otra)
        {
            double a; bool p; lock (otra.candado) { a = otra.atraso; p = otra.pausada; }
            lock (candado) { atraso = a; pausada = p; exacto = true; }
        }

        // Continues at real time t0 with the clock set back; anything after that gets overwritten.
        public void Continuar(double t0, double nuevoAtraso, bool deCero)
        {
            lock (candado)
            {
                pausada = false; atraso = nuevoAtraso;
                if (deCero) { cabeza = -1; return; }
                exacto = true; // the first packet goes exactly in its place, not attached to what came before
                long p = (long)Math.Round((t0 - atraso) * Hz);
                if (cabeza > p) cabeza = p;
            }
        }

        public void Preparar(double segundos)
        {
            lock (candado) { capacidad = (long)(segundos * Hz); anillo = new short[capacidad * 2]; cabeza = -1; }
        }
        public void Liberar() { lock (candado) { anillo = new short[2]; capacidad = 1; cabeza = -1; } }

        public void Agregar(short[] m, int cuadros, double t)
        {
            lock (candado)
            {
                if (pausada || capacidad < Hz || cuadros <= 0 || cuadros > capacidad) return;
                long pos = (long)Math.Round((t - atraso) * Hz);
                // If it arrives right after the previous one, it is joined with no jumps; only a real offset is corrected.
                if (cabeza >= 0 && !exacto && Math.Abs(pos - cabeza) < Hz * 30 / 1000) pos = cabeza;
                // A wrong time in the future must not leave the track silent.
                if (cabeza - pos > Hz / 2) { cabeza = pos; piso = Math.Min(piso, pos); }
                if (cabeza < 0) cabeza = piso = pos;
                if (pos < cabeza)
                {
                    int quitar = (int)Math.Min(cuadros, cabeza - pos);
                    if (quitar == cuadros) return;
                    Array.Copy(m, quitar * 2, m, 0, (cuadros - quitar) * 2);
                    cuadros -= quitar; pos = cabeza;
                }
                long hueco = Math.Min(pos - cabeza, capacidad);
                for (long i = pos - hueco; i < pos; i++) { long k = (i % capacidad) * 2; anillo[k] = 0; anillo[k + 1] = 0; }
                long d = pos % capacidad;
                int a = (int)Math.Min(cuadros, capacidad - d);
                Array.Copy(m, 0, anillo, d * 2, a * 2);
                if (a < cuadros) Array.Copy(m, a * 2, anillo, 0, (cuadros - a) * 2);
                cabeza = pos + cuadros; exacto = false;
            }
        }

        // "n" samples from "a", with silence where there is nothing. Ask for at most Pedazo: larger arrays aren't freed right away by .NET and pile up.
        public const int Pedazo = 20000;
        public byte[] Extraer(long a, int n)
        {
            var r = new byte[n * 4];
            lock (candado)
            {
                if (cabeza < 0) return r;
                long i = Math.Max(a, Math.Max(piso, cabeza - capacidad)), f = Math.Min(a + n, cabeza);
                while (i < f)
                {
                    long k = i % capacidad; int m = (int)Math.Min(f - i, capacidad - k);
                    Buffer.BlockCopy(anillo, (int)(k * 4), r, (int)((i - a) * 4), m * 4); i += m;
                }
            }
            return r;
        }
    }
}
