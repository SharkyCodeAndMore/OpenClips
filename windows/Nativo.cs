using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

namespace OpenClips
{
    public static class Nativo
    {
        [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
        [StructLayout(LayoutKind.Sequential)] public struct MONITORINFO { public int cb; public RECT Mon, Work; public int F; }
        public delegate void WinEventProc(IntPtr h, uint ev, IntPtr hwnd, int obj, int child, uint th, uint t);

        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] public static extern IntPtr GetDesktopWindow();
        [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport("user32.dll")] public static extern bool GetClientRect(IntPtr h, out RECT r);
        [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr h);
        [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] public static extern IntPtr GetAncestor(IntPtr h, uint f);
        [DllImport("user32.dll")] public static extern IntPtr MonitorFromWindow(IntPtr h, uint f);
        [DllImport("user32.dll")] public static extern bool GetMonitorInfo(IntPtr m, ref MONITORINFO i);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] public static extern IntPtr GetWindowLongPtr(IntPtr h, int i);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
        [DllImport("user32.dll")] public static extern IntPtr SetWinEventHook(uint a, uint b, IntPtr m, WinEventProc p, uint pid, uint th, uint f);
        [DllImport("user32.dll", SetLastError = true)] public static extern bool RegisterHotKey(IntPtr h, int id, uint mod, uint vk);
        [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr h, int id);
        [DllImport("user32.dll")] public static extern short GetAsyncKeyState(int vk);
        [DllImport("user32.dll")] public static extern bool SetWindowDisplayAffinity(IntPtr h, uint a);
        [DllImport("user32.dll")] public static extern bool SetProcessDpiAwarenessContext(IntPtr v);
        [DllImport("dwmapi.dll")] public static extern int DwmSetWindowAttribute(IntPtr h, int a, ref int v, int n);
        [DllImport("user32.dll")] public static extern bool DestroyIcon(IntPtr h);
        [DllImport("kernel32.dll")] public static extern IntPtr OpenProcess(uint a, bool i, uint pid);
        [DllImport("kernel32.dll")] public static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool QueryFullProcessImageName(IntPtr h, uint f, StringBuilder s, ref int n);
        [DllImport("kernel32.dll")] static extern uint WaitForSingleObject(IntPtr h, uint ms);
        [DllImport("kernel32.dll")] static extern void GetSystemTimePreciseAsFileTime(out long t);
        [DllImport("kernel32.dll")] static extern bool QueryPerformanceCounter(out long t);
        [DllImport("kernel32.dll")] static extern bool QueryPerformanceFrequency(out long f);

        public static string RutaDe(uint pid)
        {
            IntPtr h = OpenProcess(0x1000, false, pid);
            if (h == IntPtr.Zero) return null;
            try { var s = new StringBuilder(1024); int n = 1024; return QueryFullProcessImageName(h, 0, s, ref n) ? s.ToString() : null; }
            finally { CloseHandle(h); }
        }
        public static bool Vive(uint pid)
        {
            IntPtr h = OpenProcess(0x100000, false, pid);
            if (h == IntPtr.Zero) return RutaDe(pid) != null;
            try { return WaitForSingleObject(h, 0) == 0x102; } finally { CloseHandle(h); }
        }
        public static string Titulo(IntPtr h) { var s = new StringBuilder(300); GetWindowText(h, s, 300); return s.ToString(); }

#if PRUEBA // "20:1.55": 20 seconds after opening, the clock of the PC pretends to jump 1.55 seconds
        static readonly string[] salto = (Environment.GetEnvironmentVariable("OPENCLIPS_SALTO") ?? "0:0").Split(':'); static readonly int abrio = Environment.TickCount;
        static double Salto { get { return Environment.TickCount - abrio > int.Parse(salto[0]) * 1000 ? double.Parse(salto[1], System.Globalization.CultureInfo.InvariantCulture) : 0; } }
#else
        const double Salto = 0;
#endif
        // The clock of the PC, in seconds since 1970. Windows moves it when it syncs the time (by 1 to 4 seconds, every few days): only for FFmpeg's start.
        static double Hora() { long t; GetSystemTimePreciseAsFileTime(out t); return (t - 116444736000000000L) / 1e7 + Salto; }
        static double Contador() { long q, f; QueryPerformanceFrequency(out f); QueryPerformanceCounter(out q); return q / (double)f; }
        static readonly double cero = Hora() - Contador();
        // The time that everything is placed by. It starts at the clock of the PC but then follows the QPC counter, like the pictures and the sound,
        // so a change of the time doesn't separate them (seen in a 2.5 hour recording: the sound was left 1.55 s behind).
        public static double Ahora() { return cero + Contador(); }
        // What to add to a QPC time, in seconds, to get the above.
        public static double QpcASegundos() { return cero; }
        // How far the clock of the PC has moved away from the above.
        public static double Corrido() { return Hora() - Ahora(); }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct MONITORINFOEX
        { public int cb; public RECT Mon, Work; public int F; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Nombre; }
        [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "GetMonitorInfoW")] static extern bool GetMonitorInfoEx(IntPtr m, ref MONITORINFOEX i);
        [DllImport("gdi32.dll", CharSet = CharSet.Unicode)] static extern IntPtr CreateDC(string a, string b, string c, IntPtr d);
        [DllImport("gdi32.dll")] static extern int GetDeviceCaps(IntPtr d, int i);
        [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr d);
        public static int Hertz(IntPtr h)
        {
            var m = new MONITORINFOEX(); m.cb = Marshal.SizeOf(m);
            if (!GetMonitorInfoEx(MonitorFromWindow(h, 2), ref m)) return 60;
            IntPtr d = CreateDC(m.Nombre, null, null, IntPtr.Zero); int hz = GetDeviceCaps(d, 116); DeleteDC(d);
            return hz > 1 ? hz : 60;
        }

        public static bool CubreMonitor(IntPtr h)
        {
            RECT r; var mi = new MONITORINFO(); mi.cb = Marshal.SizeOf(mi);
            if (!GetWindowRect(h, out r) || !GetMonitorInfo(MonitorFromWindow(h, 2), ref mi)) return false;
            long estilo = GetWindowLongPtr(h, -16).ToInt64();
            if ((estilo & 0x00C00000) == 0x00C00000) return false; // has a title bar
            return r.L <= mi.Mon.L && r.T <= mi.Mon.T && r.R >= mi.Mon.R && r.B >= mi.Mon.B;
        }

        // ---- Graphics usage per process (Windows counters) ----
        [DllImport("pdh.dll", CharSet = CharSet.Unicode)] static extern uint PdhOpenQuery(string s, IntPtr u, out IntPtr q);
        [DllImport("pdh.dll", CharSet = CharSet.Unicode)] static extern uint PdhAddEnglishCounter(IntPtr q, string p, IntPtr u, out IntPtr c);
        [DllImport("pdh.dll")] static extern uint PdhCollectQueryData(IntPtr q);
        [DllImport("pdh.dll")] static extern uint PdhCloseQuery(IntPtr q);
        [DllImport("pdh.dll", CharSet = CharSet.Unicode)] static extern uint PdhGetFormattedCounterArray(IntPtr c, uint f, ref int size, out int n, IntPtr b);

        public class UsoGpu : IDisposable
        {
            IntPtr q, c;
            public readonly uint Pid;
            public UsoGpu(uint pid)
            {
                Pid = pid;
                if (PdhOpenQuery(null, IntPtr.Zero, out q) != 0) return;
                PdhAddEnglishCounter(q, "\\GPU Engine(pid_" + pid + "_*engtype_3D)\\Utilization Percentage", IntPtr.Zero, out c);
                PdhCollectQueryData(q);
            }
            public double Leer()
            {
                if (c == IntPtr.Zero || PdhCollectQueryData(q) != 0) return 0;
                int tam = 0, n;
                PdhGetFormattedCounterArray(c, 0x200, ref tam, out n, IntPtr.Zero);
                if (tam <= 0) return 0;
                IntPtr b = Marshal.AllocHGlobal(tam);
                try
                {
                    if (PdhGetFormattedCounterArray(c, 0x200, ref tam, out n, b) != 0) return 0;
                    double s = 0;
                    for (int i = 0; i < n; i++) // name(8) status(4+4) value(8)
                        if ((uint)Marshal.ReadInt32(b, i * 24 + 8) <= 1) s += BitConverter.Int64BitsToDouble(Marshal.ReadInt64(b, i * 24 + 16));
                    return s;
                }
                finally { Marshal.FreeHGlobal(b); }
            }
            public void Dispose() { if (q != IntPtr.Zero) { PdhCloseQuery(q); q = c = IntPtr.Zero; } }
        }

        // ---- Process tree ----
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct PROCESSENTRY32
        {
            public uint dwSize, cntUsage, pid; public IntPtr heap; public uint mod, th, padre; public int pri; public uint fl;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string exe;
        }
        [DllImport("kernel32.dll")] static extern IntPtr CreateToolhelp32Snapshot(uint f, uint p);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "Process32FirstW")] static extern bool Process32First(IntPtr h, ref PROCESSENTRY32 e);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "Process32NextW")] static extern bool Process32Next(IntPtr h, ref PROCESSENTRY32 e);

        // Discord's main process: the one that wasn't opened by another Discord.
        public static uint Raiz(List<string> nombres)
        {
            var hall = new Dictionary<uint, uint>();
            IntPtr s = CreateToolhelp32Snapshot(2, 0);
            try
            {
                var e = new PROCESSENTRY32(); e.dwSize = (uint)Marshal.SizeOf(typeof(PROCESSENTRY32));
                for (bool ok = Process32First(s, ref e); ok; ok = Process32Next(s, ref e))
                {
                    string n = e.exe.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? e.exe.Substring(0, e.exe.Length - 4) : e.exe;
                    if (nombres.Exists(delegate(string x) { return string.Equals(x, n, StringComparison.OrdinalIgnoreCase); })) hall[e.pid] = e.padre;
                }
            }
            finally { CloseHandle(s); }
            uint mejor = 0; int max = -1;
            foreach (var k in hall)
            {
                if (hall.ContainsKey(k.Value)) continue;
                int hijos = 0; foreach (var v in hall.Values) if (v == k.Key) hijos++;
                if (hijos > max) { max = hijos; mejor = k.Key; }
            }
            return mejor;
        }
    }
}
