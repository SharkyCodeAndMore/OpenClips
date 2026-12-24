using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace OpenClips
{
    // The look of the notices. Read when one is about to appear, so nothing is watched while playing.
    public class Vista
    {
        readonly Dictionary<string, uint> p; public Foto Chica;
        Vista(Tema t) { p = Tema.Paleta(t); Chica = Temas.Cual("notice", t, Temas.Mias()); }
        public static Vista Leer()
        {
            try { return new Vista(Temas.Actual(Config.Cargar())); }
            catch (Exception e) { Registro.Log("Tema: " + e.Message); return new Vista(null); }
        }
        // These windows can't be see-through: what is transparent goes over the color behind it.
        public Color this[string n] { get { uint f = Tema.Sobre(p["AvFondo"], p["Fondo"]); return Color.FromArgb(unchecked((int)(n == "AvFondo" ? f : Tema.Sobre(p[n], f)))); } }
    }

    // Opens a PNG, JPEG or WebP already small, with the decoders of Windows: loading WPF into the tray only for this would take more memory.
    static class Chica
    {
        public static Bitmap Abrir(byte[] b, int lado)
        {
            var usado = new List<object>(); Bitmap r = null;
            try
            {
                var f = (IFabrica)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("cacaf262-9370-4615-a13b-9f5539da4c0a"))); usado.Add(f);
                object s = SHCreateMemStream(b, b.Length); usado.Add(s);
                IDecoder d; f.CreateDecoderFromStream(s, IntPtr.Zero, 0, out d); usado.Add(d);
                IFuente c; d.GetFrame(0, out c); usado.Add(c);
                int w, h; c.GetSize(out w, out h); double k = Math.Min((double)lado / w, (double)lado / h); w = Math.Max(1, (int)Math.Round(w * k)); h = Math.Max(1, (int)Math.Round(h * k));
                IConversor v; f.CreateFormatConverter(out v); usado.Add(v); var pbgra = new Guid("6fddc324-4e03-4bfe-b185-3d77768dc910"); v.Initialize(c, ref pbgra, 0, IntPtr.Zero, 0, 0);
                IEscala e; f.CreateBitmapScaler(out e); usado.Add(e); e.Initialize((IFuente)v, w, h, 3);
                r = new Bitmap(w, h, PixelFormat.Format32bppPArgb); var t = r.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, r.PixelFormat);
                try { ((IFuente)e).CopyPixels(IntPtr.Zero, t.Stride, t.Stride * h, t.Scan0); } finally { r.UnlockBits(t); }
                return r;
            }
            catch (Exception e) { Registro.Log("Imagen de los avisos: " + e.Message); if (r != null) r.Dispose(); return null; }
            finally { for (int i = usado.Count - 1; i >= 0; i--) if (usado[i] != null) Marshal.ReleaseComObject(usado[i]); }
        }

        [DllImport("shlwapi.dll", EntryPoint = "#12")] [return: MarshalAs(UnmanagedType.IUnknown)] static extern object SHCreateMemStream(byte[] b, int n);
        // Only the methods used have their arguments; the rest keep the place.
        [ComImport, Guid("ec5ec8a9-c395-4314-9c77-54d7a935ff70"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IFabrica
        {
            void CreateDecoderFromFilename(); void CreateDecoderFromStream([MarshalAs(UnmanagedType.IUnknown)] object s, IntPtr vendor, int opciones, out IDecoder d); void CreateDecoderFromFileHandle();
            void CreateComponentInfo(); void CreateDecoder(); void CreateEncoder(); void CreatePalette(); void CreateFormatConverter(out IConversor c); void CreateBitmapScaler(out IEscala e);
        }
        [ComImport, Guid("9edde9e7-8dee-47ea-99df-e6faf2ed44bf"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IDecoder
        {
            void QueryCapability(); void Initialize(); void GetContainerFormat(); void GetDecoderInfo(); void CopyPalette(); void GetMetadataQueryReader(); void GetPreview(); void GetColorContexts(); void GetThumbnail(); void GetFrameCount();
            void GetFrame(int i, out IFuente f);
        }
        [ComImport, Guid("00000120-a8f2-4877-ba0a-fd2b6645fb94"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IFuente { void GetSize(out int w, out int h); void GetPixelFormat(); void GetResolution(); void CopyPalette(); void CopyPixels(IntPtr rect, int paso, int largo, IntPtr b); }
        [ComImport, Guid("00000301-a8f2-4877-ba0a-fd2b6645fb94"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IConversor { void GetSize(); void GetPixelFormat(); void GetResolution(); void CopyPalette(); void CopyPixels(); void Initialize(IFuente f, ref Guid formato, int dither, IntPtr paleta, double umbral, int tipo); }
        [ComImport, Guid("00000302-a8f2-4877-ba0a-fd2b6645fb94"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IEscala { void GetSize(); void GetPixelFormat(); void GetResolution(); void CopyPalette(); void CopyPixels(); void Initialize(IFuente f, int w, int h, int modo); }
    }
}
