using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;

namespace OpenClips
{
    [ComImport, Guid("1CB9AD4C-DBFA-4c32-B178-C2F568A703B2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioClient
    {
        [PreserveSig] int Initialize(int modo, uint flags, long dur, long per, ref WAVEFORMATEX f, IntPtr ses);
        [PreserveSig] int GetBufferSize(out uint n);
        [PreserveSig] int GetStreamLatency(out long l);
        [PreserveSig] int GetCurrentPadding(out uint n);
        [PreserveSig] int IsFormatSupported(int m, IntPtr f, IntPtr r);
        [PreserveSig] int GetMixFormat(out IntPtr f);
        [PreserveSig] int GetDevicePeriod(out long a, out long b);
        [PreserveSig] int Start();
        [PreserveSig] int Stop();
        [PreserveSig] int Reset();
        [PreserveSig] int SetEventHandle(IntPtr h);
        [PreserveSig] int GetService(ref Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object o);
    }
    [ComImport, Guid("C8ADBD64-E71E-48a0-A4DE-185C395CD317"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioCaptureClient
    {
        [PreserveSig] int GetBuffer(out IntPtr d, out uint n, out uint fl, out ulong pos, out ulong qpc);
        [PreserveSig] int ReleaseBuffer(uint n);
        [PreserveSig] int GetNextPacketSize(out uint n);
    }
    [StructLayout(LayoutKind.Sequential, Pack = 2)]
    struct WAVEFORMATEX { public ushort Tag, Ch; public uint Hz, Bps; public ushort Align, Bits, Cb; }

    [ComImport, Guid("72A22D78-CDE4-431D-B8CC-843A71199B6D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IActivateOp { void GetActivateResult(out int hr, [MarshalAs(UnmanagedType.IUnknown)] out object o); }
    [ComImport, Guid("41D949AB-9862-444A-80F6-C261334DA5EB"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IActivateHandler { void ActivateCompleted(IActivateOp op); }
    [ComImport, Guid("94ea2b94-e9cc-49e0-c0ff-ee64ca8f5b90"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAgileObject { }
    class Manejador : IActivateHandler, IAgileObject
    {
        public ManualResetEvent Listo = new ManualResetEvent(false);
        public void ActivateCompleted(IActivateOp op) { Listo.Set(); }
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDevice
    {
        [PreserveSig] int Activate(ref Guid iid, uint ctx, IntPtr p, [MarshalAs(UnmanagedType.IUnknown)] out object o);
        [PreserveSig] int OpenPropertyStore(uint a, out IPropertyStore s);
        [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
        [PreserveSig] int GetState(out uint s);
    }
    [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceCollection { [PreserveSig] int GetCount(out uint n); [PreserveSig] int Item(uint i, out IMMDevice d); }
    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceEnumerator
    {
        [PreserveSig] int EnumAudioEndpoints(int flujo, uint mask, out IMMDeviceCollection c);
        [PreserveSig] int GetDefaultAudioEndpoint(int flujo, int rol, out IMMDevice d);
        [PreserveSig] int GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id, out IMMDevice d);
    }
    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class MMDeviceEnumerator { }
    [StructLayout(LayoutKind.Sequential)] struct PROPERTYKEY { public Guid g; public uint id; }
    [StructLayout(LayoutKind.Sequential)] struct PROPVARIANT { public ushort vt, a, b, c; public IntPtr p, q; }
    [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IPropertyStore
    {
        [PreserveSig] int GetCount(out uint n);
        [PreserveSig] int GetAt(uint i, out PROPERTYKEY k);
        [PreserveSig] int GetValue(ref PROPERTYKEY k, out PROPVARIANT v);
    }

    public static class Microfonos
    {
        static IMMDeviceEnumerator Enum() { return (IMMDeviceEnumerator)new MMDeviceEnumerator(); }

        public static List<KeyValuePair<string, string>> Lista()
        {
            var r = new List<KeyValuePair<string, string>>();
            try
            {
                IMMDeviceCollection c; uint n;
                Enum().EnumAudioEndpoints(1, 1, out c); c.GetCount(out n);
                for (uint i = 0; i < n; i++)
                {
                    IMMDevice d; string id; IPropertyStore s; PROPVARIANT v;
                    c.Item(i, out d); d.GetId(out id); d.OpenPropertyStore(0, out s);
                    var k = new PROPERTYKEY { g = new Guid("A45C254E-DF1C-4EFD-8020-67D146A850E0"), id = 14 };
                    s.GetValue(ref k, out v);
                    r.Add(new KeyValuePair<string, string>(id, v.vt == 31 ? Marshal.PtrToStringUni(v.p) : id));
                }
            }
            catch (Exception e) { Registro.Log("Lista de microfonos: " + e.Message); }
            return r;
        }

        // El elegido si esta conectado; si no, el predeterminado de Windows.
        internal static IMMDevice Abrir(string pref, out string id)
        {
            IMMDevice d = null; uint est; id = "";
            var e = Enum();
            if (!string.IsNullOrEmpty(pref) && (e.GetDevice(pref, out d) != 0 || d.GetState(out est) != 0 || est != 1)) d = null;
            if (d == null && e.GetDefaultAudioEndpoint(1, 0, out d) != 0) return null;
            d.GetId(out id);
            return d;
        }
    }

    // Captura una fuente en su propio hilo y la reintenta sola si se desconecta.
    public class FuenteAudio
    {
        [DllImport("Mmdevapi.dll", ExactSpelling = true)]
        static extern int ActivateAudioInterfaceAsync([MarshalAs(UnmanagedType.LPWStr)] string dev, ref Guid iid, IntPtr p, IActivateHandler h, out IActivateOp op);

        public readonly PistaAudio Pista = new PistaAudio();
        public volatile bool Silencio;
        public volatile bool Excluir; // graba todo menos ese proceso
        public volatile string Estado = "";
        readonly string nombre;
        readonly Func<uint> pid;      // proceso a escuchar
        readonly Func<string> mic;    // o microfono a usar
        volatile bool vivo;
        Thread hilo;

        public FuenteAudio(string nombre, Func<uint> pid, Func<string> mic) { this.nombre = nombre; this.pid = pid; this.mic = mic; }

        // Algunos antivirus (Kaspersky) dejan en silencio o detenida la primera escucha de un programa nuevo hasta dar permiso.
        // Se pide al abrir la app, sin guardar nada, para que no toque a media partida.
        public static void Calentar()
        {
            uint yo = (uint)System.Diagnostics.Process.GetCurrentProcess().Id;
            var f = new FuenteAudio("preparacion", delegate { return yo; }, null) { Excluir = true };
            new Thread(delegate() { f.Iniciar(1); Thread.Sleep(12000); f.Parar(); }) { IsBackground = true }.Start();
        }

        public void Iniciar(double segundos)
        {
            Parar();
            Pista.Preparar(segundos);
            vivo = true;
            hilo = new Thread(Bucle) { IsBackground = true, Priority = ThreadPriority.AboveNormal, Name = nombre };
            hilo.SetApartmentState(ApartmentState.MTA);
            hilo.Start();
        }
        public void Parar()
        {
            vivo = false;
            if (hilo != null) { hilo.Join(3000); hilo = null; }
            Pista.Liberar();
        }

        void Bucle()
        {
            string ultimo = null;
            while (vivo)
            {
                try { Capturar(); }
                catch (Exception e) { if (e.Message != ultimo) { ultimo = e.Message; Registro.Log("Audio " + nombre + ": " + e.Message); } }
                Estado = "";
                for (int i = 0; i < 10 && vivo; i++) Thread.Sleep(100);
            }
        }

        static void Ok(int hr, string que) { if (hr < 0) throw new Exception(que + " 0x" + hr.ToString("X8")); }

        static IAudioClient DeProceso(uint p, bool excluir)
        {
            IntPtr par = Marshal.AllocHGlobal(12), pv = Marshal.AllocHGlobal(24);
            try
            {
                Marshal.WriteInt32(par, 0, 1); Marshal.WriteInt32(par, 4, (int)p); Marshal.WriteInt32(par, 8, excluir ? 1 : 0);
                for (int i = 0; i < 24; i += 8) Marshal.WriteInt64(pv, i, 0);
                Marshal.WriteInt16(pv, 0, 65); Marshal.WriteInt32(pv, 8, 12); Marshal.WriteIntPtr(pv, 16, par);
                var iid = typeof(IAudioClient).GUID; var h = new Manejador(); IActivateOp op;
                Ok(ActivateAudioInterfaceAsync("VAD\\Process_Loopback", ref iid, pv, h, out op), "Activar");
                if (!h.Listo.WaitOne(5000)) throw new Exception("Activar: sin respuesta");
                int hr; object o; op.GetActivateResult(out hr, out o); Ok(hr, "Activar");
                return (IAudioClient)o;
            }
            finally { Marshal.FreeHGlobal(par); Marshal.FreeHGlobal(pv); }
        }

        void Capturar()
        {
            uint p = 0; string id = ""; IAudioClient cli; uint flags;
            if (pid != null)
            {
                p = pid(); if (p == 0) return;
                cli = DeProceso(p, Excluir);
                flags = 0x00020000 | 0x00040000;                 // loopback, por eventos
            }
            else
            {
                var d = Microfonos.Abrir(mic(), out id);
                if (d == null) throw new Exception("no hay microfono");
                var iid = typeof(IAudioClient).GUID; object o;
                Ok(d.Activate(ref iid, 23, IntPtr.Zero, out o), "Activar");
                cli = (IAudioClient)o;
                flags = 0x00040000 | 0x80000000 | 0x08000000;    // eventos, conversion automatica
            }
            var f = new WAVEFORMATEX { Tag = 1, Ch = 2, Hz = 48000, Bits = 16, Align = 4, Bps = 192000 };
            Ok(cli.Initialize(0, flags, 2000000, 0, ref f, IntPtr.Zero), "Iniciar");
            using (var ev = new AutoResetEvent(false))
            {
                Ok(cli.SetEventHandle(ev.SafeWaitHandle.DangerousGetHandle()), "Evento");
                var iid = typeof(IAudioCaptureClient).GUID; object o;
                Ok(cli.GetService(ref iid, out o), "Servicio");
                var cap = (IAudioCaptureClient)o;
                double dif = Nativo.QpcASegundos();
                Ok(cli.Start(), "Arrancar");
                Estado = "ok";
                Registro.Log("Audio " + nombre + ": capturando" + (p != 0 ? (Excluir ? " todo menos el proceso " : " proceso ") + p : ""));
                var m = new short[9600];
                int rev = Environment.TickCount, ult = rev;
                try
                {
                    while (vivo)
                    {
                        ev.WaitOne(200);
                        uint n;
                        while (true)
                        {
                            Ok(cap.GetNextPacketSize(out n), "Paquete");
                            if (n == 0) break;
                            IntPtr dat; uint fl; ulong pos, qpc;
                            Ok(cap.GetBuffer(out dat, out n, out fl, out pos, out qpc), "Leer");
                            if (n > 0)
                            {
                                ult = Environment.TickCount;
                                if (m.Length < n * 2) m = new short[n * 2];
                                if ((fl & 2) != 0 || Silencio) Array.Clear(m, 0, (int)n * 2); else Marshal.Copy(dat, m, 0, (int)n * 2);
                                double t = (qpc != 0 && (fl & 4) == 0) ? qpc / 1e7 + dif : Nativo.Ahora() - n / 48000.0;
                                Pista.Agregar(m, (int)n, t);
                            }
                            Ok(cap.ReleaseBuffer(n), "Soltar");
                        }
                        if (Environment.TickCount - rev > 3000)
                        {
                            rev = Environment.TickCount;
                            if (pid == null && rev - ult > 5000) throw new Exception("dejo de mandar audio; se vuelve a abrir");
                            dif = Nativo.QpcASegundos();
                            if (pid != null) { if (pid() != p) return; }
                            else { string otro; if (Microfonos.Abrir(mic(), out otro) != null && otro != id) return; }
                        }
                    }
                }
                finally { cli.Stop(); Marshal.ReleaseComObject(cap); Marshal.ReleaseComObject(cli); }
            }
        }
    }
}
