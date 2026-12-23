using System;
using System.IO;

namespace OpenClips
{
    public class Hallazgo { public IntPtr Ventana; public uint Pid; public string Exe, Nombre, Linea; public bool Nuevo, Escritorio, Consola; }

    // Decide si la ventana que esta al frente es un juego.
    public class Detector
    {
        IntPtr candidata; int veces; Nativo.UsoGpu uso;
        public string UltimoExe, UltimoTitulo; public IntPtr UltimaVentana; // para "Agregar" desde la bandeja
        uint pidRuta; string ruta;

        public Hallazgo Revisar(Config c, bool tic)
        {
            IntPtr h = Nativo.GetAncestor(Nativo.GetForegroundWindow(), 2);
            if (h == IntPtr.Zero || !Nativo.IsWindowVisible(h) || Nativo.IsIconic(h)) return Nada();
            uint pid; Nativo.GetWindowThreadProcessId(h, out pid);
            if (pid != pidRuta || ruta == null) { pidRuta = pid; ruta = Nativo.RutaDe(pid); }
            string exe = ruta;
            if (string.IsNullOrEmpty(exe)) return Nada();
            if (Consola.Es(exe))
            {
                var o = Consola.Leer(h);
                if (o != null)
                {
                    Nada(); var k = c.Buscar(o.Clave);
                    if (!o.ConSenal || k != null && k.Ignorar) return null;
                    var z = Hacer(h, o.Pid, o.Clave, k != null ? k.Nombre : o.Nombre, k == null); z.Consola = true; z.Linea = o.Audio; return z;
                }
            }
            Nativo.RECT r; Nativo.GetClientRect(h, out r);
            if (r.R < 640 || r.B < 360) return Nada();
            var j = c.Buscar(exe);
            if (j != null && !j.Ignorar) { Nada(); return Hacer(h, pid, exe, j.Nombre, false); } // ya lo conoce: de inmediato
            bool descartado = Nombres.Descartado(exe);
            if (!descartado) { UltimoExe = exe; UltimoTitulo = Nativo.Titulo(h); UltimaVentana = h; }
            if (descartado || j != null || !Nativo.CubreMonitor(h)) return Nada();

            if (h != candidata) { Nada(); candidata = h; uso = new Nativo.UsoGpu(pid); return null; }
            if (!tic) return null;
            string tienda = Nombres.DeTienda(exe);
            veces++;
            if (tienda != null) { if (veces < 2) return null; Nada(); return Hacer(h, pid, exe, tienda, true); }
            double g = uso.Leer();
            if (g < 8) { veces = 0; return null; }
            if (veces < 3) return null;
            Registro.Log("Juego por uso de grafica (" + g.ToString("0") + "%): " + exe);
            Nada();
            return Hacer(h, pid, exe, Nombres.DePrograma(exe, Nativo.Titulo(h)), true);
        }

        Hallazgo Nada() { candidata = IntPtr.Zero; veces = 0; if (uso != null) { uso.Dispose(); uso = null; } return null; }
        static Hallazgo Hacer(IntPtr h, uint pid, string exe, string n, bool nuevo)
        { return new Hallazgo { Ventana = h, Pid = pid, Exe = exe, Nombre = n, Nuevo = nuevo }; }
    }
}
