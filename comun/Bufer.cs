using System;
using System.Collections.Generic;
using System.IO;

namespace OpenClips
{
    // Un trozo de video (un segundo, empieza en cuadro clave), en segundos de reloj absoluto.
    public class Trozo
    {
        public string Firma; // mismo tamano y codificador: se pueden unir
        public double Inicio, Fin;
        public readonly List<byte[]> Bloques = new List<byte[]>();
        public int Usos; public bool Fuera; // en uso por la grabacion continua; ya salio del bufer
        public int EnUltimo; // bytes usados del ultimo bloque
    }

    // Lee el MPEG-TS que produce FFmpeg y conserva solo los ultimos segundos en RAM.
    public class BuferVideo
    {
        readonly object candado = new object();
        readonly List<Trozo> trozos = new List<Trozo>();
        readonly byte[] resto = new byte[188];
        int nResto;
        byte[] pat, pmt;
        Trozo actual;
        // El reloj del bufer solo avanza mientras se graba: al minimizar se pausa y luego sigue pegado.
        string firma = "";
        double origen, cero = -1;
        int cuenta;
        // Bloques fijos que se reutilizan: la RAM se queda en lo que pesa el video.
        const int Bloque = 188 * 2788; // 512 KB
        readonly Stack<byte[]> libres = new Stack<byte[]>();
        int leyendo; // clips que se estan escribiendo; mientras, no se reutiliza nada
        public double Segundos = 60;
        public long Cuadros;

        // Devuelve cuanto se atraso el reloj del bufer respecto al real.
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

        public void Vaciar() { lock (candado) { trozos.Clear(); libres.Clear(); actual = null; cero = -1; } }

        void Escribir(Trozo z, byte[] p)
        {
            if (z.Bloques.Count == 0 || z.EnUltimo == Bloque) { z.Bloques.Add(libres.Count > 0 ? libres.Pop() : new byte[Bloque]); z.EnUltimo = 0; }
            Buffer.BlockCopy(p, 0, z.Bloques[z.Bloques.Count - 1], z.EnUltimo, 188); z.EnUltimo += 188;
        }
        void Quitar(int i)
        {
            trozos[i].Fuera = true;
            if (leyendo == 0 && trozos[i].Usos == 0) Reciclar(trozos[i]);
            trozos.RemoveAt(i);
        }
        void Reciclar(Trozo z) { foreach (var b in z.Bloques) if (libres.Count < 64) libres.Push(b); }

        public double UltimoInicio() { lock (candado) return trozos.Count > 0 ? trozos[trozos.Count - 1].Inicio : -1; }

        // El primer trozo que empieza despues de "ultimo", o nulo. "dejar" es cuantos de los mas nuevos no se tocan. Terminar con Devolver().
        public Trozo Siguiente(double ultimo, int dejar, double cuadro, out double hasta)
        {
            hasta = 0;
            lock (candado)
            {
                int i = trozos.Count; while (i > 0 && trozos[i - 1].Inicio > ultimo + 0.0005) i--;
                if (i >= trozos.Count - dejar) return null;
                var z = trozos[i]; hasta = z.Fin + cuadro;
                if (i + 1 < trozos.Count && trozos[i + 1].Firma == z.Firma && trozos[i + 1].Inicio - z.Fin < 0.5) hasta = trozos[i + 1].Inicio;
                if (i == trozos.Count - 1) actual = null; // solo con la captura detenida: ya no debe crecer
                z.Usos++; return z;
            }
        }
        public void Devolver(Trozo z) { lock (candado) { if (--z.Usos == 0 && z.Fuera && leyendo == 0) Reciclar(z); } }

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
                if (p[4] > 6 && (p[5] & 0x10) != 0) // reloj del flujo (PCR)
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

        // Escoge el ultimo tramo continuo, sin copiarlo. Nulo si no hay video. Siempre terminar con Soltar().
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
        public void Soltar() { lock (candado) leyendo--; }
    }

    // Audio de una pista (48 kHz, estereo, 16 bits) colocado segun su hora de captura.
    public class PistaAudio
    {
        public const int Hz = 48000;
        readonly object candado = new object();
        short[] anillo = new short[2];
        long capacidad = 1, cabeza = -1, piso; // en muestras del reloj del bufer
        double atraso; bool pausada, exacto;

        public void Pausar() { lock (candado) pausada = true; }

        // Continua en el instante t0 real con el reloj atrasado; lo que hubiera despues se sobrescribe.
        public void Continuar(double t0, double nuevoAtraso, bool deCero)
        {
            lock (candado)
            {
                pausada = false; atraso = nuevoAtraso;
                if (deCero) { cabeza = -1; return; }
                exacto = true; // el primer paquete va en su lugar justo, sin pegarse a lo anterior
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
                // Si llega pegado a lo anterior se une sin saltos; solo se corrige un desfase real.
                if (cabeza >= 0 && !exacto && Math.Abs(pos - cabeza) < Hz * 30 / 1000) pos = cabeza;
                // Una hora erronea hacia el futuro no debe dejar muda la pista.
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

        public byte[] Extraer(double ini, double fin)
        {
            lock (candado)
            {
                long a = (long)Math.Round(ini * Hz), n = (long)Math.Round((fin - ini) * Hz);
                var r = new short[n * 2];
                if (cabeza >= 0)
                    for (long i = Math.Max(a, Math.Max(piso, cabeza - capacidad)); i < Math.Min(a + n, cabeza); i++)
                    {
                        long k = (i % capacidad) * 2, o = (i - a) * 2;
                        r[o] = anillo[k]; r[o + 1] = anillo[k + 1];
                    }
                var b = new byte[r.Length * 2];
                Buffer.BlockCopy(r, 0, b, 0, b.Length);
                return b;
            }
        }
    }
}
