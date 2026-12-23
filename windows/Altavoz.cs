using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;

namespace OpenClips
{
    // Plays short sounds. The output stays open for a moment, so several in a row don't cut off or lag.
    public static class Altavoz
    {
        public const int Hz = 44100;
        const int Cuadro = Hz / 100, Bloques = 6, Fundido = Hz / 50; // 10 ms per block, 20 ms to fade out the previous one

        [StructLayout(LayoutKind.Sequential)] struct WAVEHDR { public IntPtr Datos; public int Largo, Grabado; public IntPtr Usuario; public int Banderas, Vueltas; public IntPtr Sig, Res; }
        [StructLayout(LayoutKind.Sequential, Pack = 2)] struct FORMATO { public short Tag, Ch; public int Hz, Bps; public short Align, Bits, Extra; }
        [DllImport("winmm.dll")] static extern int waveOutOpen(out IntPtr h, int id, ref FORMATO f, IntPtr ev, IntPtr x, int fl);
        [DllImport("winmm.dll")] static extern int waveOutPrepareHeader(IntPtr h, IntPtr b, int n);
        [DllImport("winmm.dll")] static extern int waveOutUnprepareHeader(IntPtr h, IntPtr b, int n);
        [DllImport("winmm.dll")] static extern int waveOutWrite(IntPtr h, IntPtr b, int n);
        [DllImport("winmm.dll")] static extern int waveOutReset(IntPtr h);
        [DllImport("winmm.dll")] static extern int waveOutClose(IntPtr h);

        class Voz { public short[] D; public int Pos, Resta = -1; }
        static readonly object candado = new object();
        static readonly List<Voz> voces = new List<Voz>();
        static bool vivo;

        public static void Tocar(short[] d)
        {
            lock (candado)
            {
                foreach (var v in voces) if (v.Resta < 0) v.Resta = Fundido;
                voces.Add(new Voz { D = d });
                if (vivo) return;
                vivo = true;
            }
            new Thread(Ciclo) { IsBackground = true, Priority = ThreadPriority.Highest, Name = "Altavoz" }.Start();
        }

        static bool Mezclar(short[] s) // returns whether something is playing
        {
            Array.Clear(s, 0, s.Length);
            lock (candado)
            {
                foreach (var v in voces)
                    for (int i = 0; i < s.Length && v.Pos < v.D.Length && v.Resta != 0; i++)
                    {
                        double y = v.D[v.Pos++]; if (v.Resta > 0) y *= v.Resta-- / (double)Fundido;
                        s[i] = (short)Math.Max(-32768, Math.Min(32767, s[i] + y));
                    }
                voces.RemoveAll(delegate(Voz v) { return v.Pos >= v.D.Length || v.Resta == 0; });
                return voces.Count > 0;
            }
        }

        static void Ciclo()
        {
            IntPtr h = IntPtr.Zero; int t = Marshal.SizeOf(typeof(WAVEHDR)), oBand = (int)Marshal.OffsetOf(typeof(WAVEHDR), "Banderas"); var b = new IntPtr[Bloques]; var m = new short[Cuadro];
            using (var ev = new AutoResetEvent(false))
                try
                {
                    var f = new FORMATO { Tag = 1, Ch = 1, Hz = Hz, Bps = Hz * 2, Align = 2, Bits = 16 };
                    int e = waveOutOpen(out h, -1, ref f, ev.SafeWaitHandle.DangerousGetHandle(), IntPtr.Zero, 0x50000);
                    if (e != 0) { h = IntPtr.Zero; throw new Exception("no abrio, codigo " + e); }
                    for (int i = 0; i < Bloques; i++)
                    {
                        b[i] = Marshal.AllocHGlobal(t + Cuadro * 2);
                        Marshal.StructureToPtr(new WAVEHDR { Datos = b[i] + t, Largo = Cuadro * 2 }, b[i], false);
                        waveOutPrepareHeader(h, b[i], t); Marshal.WriteInt32(b[i], oBand, Marshal.ReadInt32(b[i], oBand) | 1);
                    }
                    int quieto = 0;
                    while (true)
                    {
                        for (int i = 0; i < Bloques; i++)
                        {
                            if ((Marshal.ReadInt32(b[i], oBand) & 1) == 0) continue; // still in the queue
                            quieto = Mezclar(m) ? 0 : quieto + 1;
                            Marshal.Copy(m, 0, b[i] + t, Cuadro);
                            Marshal.WriteInt32(b[i], oBand, Marshal.ReadInt32(b[i], oBand) & ~1);
                            if ((e = waveOutWrite(h, b[i], t)) != 0) throw new Exception("se detuvo, codigo " + e);
                        }
                        if (quieto > 300) lock (candado) if (voces.Count == 0) { vivo = false; return; } // three seconds with nothing
                        if (!ev.WaitOne(1000)) throw new Exception("la salida dejo de responder");
                    }
                }
                catch (Exception x) { Registro.Log("Sonido: " + x.Message); lock (candado) { voces.Clear(); vivo = false; } }
                finally
                {
                    if (h != IntPtr.Zero) waveOutReset(h);
                    foreach (var p in b) if (p != IntPtr.Zero) { waveOutUnprepareHeader(h, p, t); Marshal.FreeHGlobal(p); }
                    if (h != IntPtr.Zero) waveOutClose(h);
                }
        }
    }
}
