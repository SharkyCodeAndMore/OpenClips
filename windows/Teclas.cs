using System;
using System.Windows.Forms;

namespace OpenClips
{
    public struct Tecla
    {
        public uint Mod; public uint Vk;
        public static Tecla Leer(string s)
        {
            var t = new Tecla();
            foreach (string x in (s ?? "").Split('+'))
            {
                string p = x.Trim();
                if (p == "Alt") t.Mod |= 1; else if (p == "Ctrl") t.Mod |= 2; else if (p == "Shift") t.Mod |= 4;
                else { Keys k; if (Enum.TryParse<Keys>(p, true, out k)) t.Vk = (uint)k; }
            }
            return t;
        }
        // Lectura directa del teclado: respaldo si el juego bloquea las teclas globales.
        public bool Presionada()
        {
            return Vk != 0 && Abajo((int)Vk) && Abajo(0x12) == ((Mod & 1) != 0) && Abajo(0x11) == ((Mod & 2) != 0) && Abajo(0x10) == ((Mod & 4) != 0);
        }
        static bool Abajo(int v) { return (Nativo.GetAsyncKeyState(v) & 0x8000) != 0; }
    }

    class VentanaTeclas : NativeWindow
    {
        public Action<int> Al;
        public VentanaTeclas() { CreateHandle(new CreateParams { Parent = new IntPtr(-3) }); }
        protected override void WndProc(ref Message m) { if (m.Msg == 0x312 && Al != null) Al(m.WParam.ToInt32()); base.WndProc(ref m); }
        public bool Poner(int id, string s)
        {
            Nativo.UnregisterHotKey(Handle, id);
            var t = Tecla.Leer(s);
            return t.Vk == 0 || Nativo.RegisterHotKey(Handle, id, t.Mod | 0x4000, t.Vk);
        }
    }
}
