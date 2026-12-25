using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;

namespace OpenClips
{
    // How the settings window looks: the colors of the theme, the pictures, and the section to choose them.
    public partial class Ajustes
    {
        const double Lateral = 196, Minimo = 600; // side bar, and the least that the settings need next to a character
        Tema tema; Dictionary<string, Foto> mias = new Dictionary<string, Foto>(); string sello = "", huella = "", mensaje = "";
        Grid todo; Border fondo, velo, lado, papel; Image personaje, logo; TextBlock sinLugar; Action compartible;
        string claveFondo = "", claveFigura = ""; BitmapSource foto, figura, difusa; double difusaDe = -1; bool conFondo;

        // ---- Colors ----
        // The window takes them from the resources, and what is made in code from these brushes. Both change with the window open.
        static readonly Dictionary<string, SolidColorBrush> brochas = new Dictionary<string, SolidColorBrush>();
        static SolidColorBrush Tinta(string n) { SolidColorBrush b; if (!brochas.TryGetValue(n, out b)) brochas[n] = b = new SolidColorBrush(); return b; }
        static Color De(uint c) { return Color.FromArgb((byte)(c >> 24), (byte)(c >> 16), (byte)(c >> 8), (byte)c); }
        void Pintar()
        {
            var p = Tema.Paleta(tema);
            if (conFondo) foreach (string n in new[] { "Gris", "Nav" }) p[n] = Tema.Sobre(p["Texto"], Tema.Sobre(p[n], p["Fondo"]), 0.5); // over a picture, the soft text needs more strength
            foreach (var k in p) { Tinta(k.Key).Color = De(k.Value); var b = new SolidColorBrush(De(k.Value)); b.Freeze(); Application.Current.Resources["c" + k.Key] = b; }
            if (logo != null) logo.Source = Logo(); BarraDeTitulo();
        }
        BitmapSource Logo() { var c = Tinta("Texto").Color; return Imagen(72, false, System.Drawing.Color.FromArgb(c.A, c.R, c.G, c.B)); }
        void BarraDeTitulo() // title bar, dark or light
        {
            var h = new System.Windows.Interop.WindowInteropHelper(w).Handle; int si = tema == null || tema.Oscuro ? 1 : 0;
            if (h != IntPtr.Zero) Nativo.DwmSetWindowAttribute(h, 20, ref si, 4);
        }

        void Vestir()
        {
            todo = (Grid)w.FindName("Todo"); fondo = (Border)w.FindName("Fondo"); velo = (Border)w.FindName("Velo"); lado = (Border)w.FindName("Lado"); papel = (Border)w.FindName("Papel"); personaje = (Image)w.FindName("Personaje");
            tema = Temas.Actual(c); mias = Temas.Mias(); sello = Temas.Sello(); Pintar(); Ensanchar(tema);
            todo.SizeChanged += delegate { Quitar(previa); Escena(); }; w.StateChanged += delegate { Quitar(previa); Escena(); };
            guarda.Tick += delegate { Guardar(); };
            var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1500) };
            t.Tick += delegate { if (!guarda.IsEnabled && Temas.Sello() != sello) Releer(); }; t.Start();
        }
        // Something changed in the shared folder, from here or from another app.
        void Releer()
        {
            sello = Temas.Sello(); var t = Temas.Actual(c);
            Action cambio = delegate { tema = t; mias = Temas.Mias(); Pintar(); Escena(); if (seccion == "apariencia" && Huella() != huella) Ver(); };
            if (Cara(t) != Cara(tema)) Mudar(cambio, delegate { return new Point(todo.ActualWidth / 2, todo.ActualHeight / 2); }); // from the middle: nothing was clicked here
            else cambio();
        }
        static string Cara(Tema t)
        {
            if (t == null) return ""; string s = t.Id; foreach (var k in t.Colores.Values) s += "|" + k; foreach (var f in t.Fotos.Values) s += "|" + f.Archivo; return s;
        }
        string Huella()
        {
            string s = Temas.Compartido + "|" + (tema == null ? "" : tema.Id) + "|" + c.Tema;
            foreach (var t in Temas.Lista()) { s += "|" + t.Id + t.Titulo(); foreach (var k in t.Colores.Values) s += k; }
            foreach (var k in mias) s += "|" + k.Key + k.Value.Archivo + k.Value.Cubrir + " " + k.Value.Borroso + k.Value.Izquierda + k.Value.Alto + " " + k.Value.Opacidad;
            return s;
        }

        // ---- Pictures ----
        // Places the background and the character. They are read only while they can be seen, no larger than they look.
        void Escena()
        {
            double W = todo.ActualWidth, H = todo.ActualHeight; if (W < 1 || H < 1) return;
            bool ver = w.WindowState != WindowState.Minimized; var ps = PresentationSource.FromVisual(w); double dpi = ps == null ? 1 : ps.CompositionTarget.TransformToDevice.M11;

            var f = ver ? Temas.Cual("background", tema, mias) : null;
            if (Otra(f, ref claveFondo, foto, delegate(int a, int h) { return Math.Max(W / a, H / h) * dpi; })) { foto = f == null ? null : Leer(f, delegate(int a, int h) { return Math.Max(W / a, H / h) * dpi; }); difusa = null; difusaDe = -1; }
            bool hay = f != null && foto != null; fondo.Visibility = velo.Visibility = papel.Visibility = hay ? Visibility.Visible : Visibility.Collapsed;
            if (!hay) { fondo.Background = null; difusa = null; lado.Opacity = 1; }
            else
            {
                double radio = f.Borroso / Math.Max(W / foto.PixelWidth, H / foto.PixelHeight);
                if (difusaDe != radio) { difusa = radio > 0 ? Difuminar(foto, radio) : foto; difusaDe = radio; fondo.Background = new ImageBrush(difusa) { Stretch = Stretch.UniformToFill }; }
                velo.Opacity = f.Cubrir;
                // However little the person covers it, only a little of the picture stays behind the text.
                papel.Opacity = f.Cubrir < 0.88 ? 1 - 0.12 / (1 - f.Cubrir) : 0; lado.Opacity = Math.Max(0.6, papel.Opacity);
            }
            if (hay != conFondo) { conFondo = hay; Pintar(); }

            f = Temas.Cual("character", tema, mias); bool cabe = false; double an = 0, al = 0;
            if (f != null)
            {
                int[] m = figura != null && claveFigura == Temas.Marca(f) ? new[] { figura.PixelWidth, figura.PixelHeight } : Temas.Medida(f);
                if (m != null) { al = H * f.Alto; an = al * m[0] / m[1]; double libre = W - Lateral - Minimo; cabe = an > 0 && libre >= an / 2; if (an > libre) { al *= libre / an; an = libre; } }
                else f = null;
            }
            var g = ver && cabe ? f : null; Func<int, int, double> talla = delegate(int a, int h) { return al / h * dpi; };
            if (Otra(g, ref claveFigura, figura, talla)) personaje.Source = figura = g == null ? null : Leer(g, talla);
            personaje.Visibility = figura != null ? Visibility.Visible : Visibility.Collapsed;
            if (figura != null) { personaje.Width = an; personaje.Height = al; personaje.Opacity = g.Opacidad; Grid.SetColumn(personaje, g.Izquierda ? 1 : 3); }
            if (sinLugar != null) sinLugar.Visibility = f != null && !cabe ? Visibility.Visible : Visibility.Collapsed;
        }
        // Whether it has to be read: it is another picture, or the window grew and this one is too small now.
        static bool Otra(Foto f, ref string clave, BitmapSource tengo, Func<int, int, double> escala)
        {
            string k = f == null ? "" : Temas.Marca(f); if (k != clave) { clave = k; return true; }
            if (f == null || tengo == null || escala(tengo.PixelWidth, tengo.PixelHeight) < 1.15) return false;
            var m = Temas.Medida(f); return m != null && m[0] > tengo.PixelWidth * 1.15;
        }
        static BitmapSource Leer(Foto f, Func<int, int, double> escala)
        {
            var b = Temas.Bytes(f); if (b == null) return null;
            try { return Abrir(b, escala); } catch (Exception e) { Registro.Log("Imagen " + f.Archivo + ": " + e.Message); return null; }
        }
        static BitmapSource Abrir(byte[] b, Func<int, int, double> escala)
        {
            var m = Temas.Medida(b, int.MaxValue); double k = escala(m[0], m[1]); var i = new BitmapImage();
            i.BeginInit(); i.CacheOption = BitmapCacheOption.OnLoad; i.CreateOptions = BitmapCreateOptions.IgnoreColorProfile; if (k < 1) i.DecodePixelWidth = Math.Max(1, (int)Math.Ceiling(m[0] * k));
            i.StreamSource = new MemoryStream(b); i.EndInit(); i.StreamSource = null; i.Freeze(); return i;
        }
        // Blurred once, instead of on every change in the window. Large blurs are done small: they look the same and cost less.
        static BitmapSource Difuminar(BitmapSource b, double radio)
        {
            double k = Math.Min(1, 6 / radio), r = radio * k; int a = Math.Max(1, (int)(b.PixelWidth * k)), h = Math.Max(1, (int)(b.PixelHeight * k));
            var v = new DrawingVisual { Effect = new BlurEffect { Radius = r * 3, KernelType = KernelType.Gaussian, RenderingBias = RenderingBias.Quality } };
            using (var x = v.RenderOpen()) x.DrawImage(b, new Rect(-2 * r, -2 * r, a + 4 * r, h + 4 * r)); // past the edges, so they don't fade
            var t = new RenderTargetBitmap(a, h, 96, 96, PixelFormats.Pbgra32); t.Render(v); t.Freeze(); return t;
        }
        // A character needs more width than the window has: opens it wider, if the screen allows it.
        void Ensanchar(Tema t)
        {
            var f = Temas.Cual("character", t, mias); var m = f == null || w.WindowState != WindowState.Normal ? null : Temas.Medida(f); if (m == null) return;
            double al = todo.ActualHeight > 0 ? todo.ActualHeight : w.Height - 39, a = Math.Min(SystemParameters.WorkArea.Width - 40, Lateral + Minimo + 20 + Math.Min(460, al * f.Alto * m[0] / m[1]));
            if (a <= w.Width) return;
            if (w.IsLoaded) w.Left = Math.Max(SystemParameters.VirtualScreenLeft, w.Left - (a - w.Width) / 2); w.Width = a; if (w.IsLoaded) w.UpdateLayout();
        }

        // ---- Section ----
        void Apariencia()
        {
            var p = new WrapPanel { Margin = new Thickness(0, 6, 0, 4) }; raiz.Children.Add(p);
            bool junto = Temas.Compartido; huella = Huella();
            p.Children.Add(Carta(null, !junto)); foreach (var t in Temas.Lista()) p.Children.Add(Carta(t, true));

            var ins = new Button { Content = Txt.T("Instalar tema") }; ins.Click += delegate { Instalar(); };
            var abre = new Button { Content = Txt.T("Abrir carpeta"), Margin = new Thickness(8, 0, 0, 0) };
            abre.Click += delegate { try { Directory.CreateDirectory(Temas.Dir); System.Diagnostics.Process.Start(Temas.Dir); } catch (Exception e) { Registro.Log(e.ToString()); } };
            var bs = new StackPanel { Orientation = Orientation.Horizontal }; bs.Children.Add(ins); bs.Children.Add(abre);
            Fila(Txt.T("Más temas"), mensaje != "" ? mensaje : Txt.T("Un archivo .opentheme sirve para OpenRack, OpenCapture y OpenClips"), bs);

            var k = new CheckBox { IsChecked = junto }; TextBlock det = null;
            det = Fila(Txt.T("Usar el mismo tema en mis apps"), " ", k);
            compartible = delegate // the usual look of OpenClips isn't a theme, so the other apps couldn't use it
            {
                bool si = Temas.Compartido || tema != null; k.IsEnabled = si; k.Opacity = si ? 1 : 0.45;
                det.Text = si ? Txt.T("OpenRack, OpenCapture y OpenClips cambian juntas") : Txt.T("Elige antes otro tema. El de OpenClips no está en las otras apps");
            }; compartible();
            k.Click += delegate
            {
                bool si = k.IsChecked == true; string id = tema == null ? null : tema.Id;
                Intenta(delegate { Temas.Compartir(si ? id : null); }); Releer();
            };

            Ranura("background", Txt.T("Tu fondo"), Txt.T("Una imagen detrás de los ajustes"));
            Ranura("character", Txt.T("Tu personaje"), Txt.T("Un PNG sin fondo, a un lado de los ajustes"));
            sinLugar = new TextBlock { Text = Txt.T("No cabe a este ancho. Agranda la ventana para verlo"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 8), Visibility = Visibility.Collapsed }; raiz.Children.Add(sinLugar);
            Ranura("notice", Txt.T("Tu imagen para los avisos"), Txt.T("Una chica y cuadrada, en lugar del logo"));
            Escena();
        }
        RadioButton Carta(Tema t, bool si)
        {
            var c = Tema.Paleta(t); Func<string, Brush> b = delegate(string n) { return new SolidColorBrush(De(c[n])); };
            var m = new Grid { Width = 130, Height = 60 }; m.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(30) }); m.ColumnDefinitions.Add(new ColumnDefinition());
            m.Children.Add(new Border { Background = b("Lado"), CornerRadius = new CornerRadius(6, 0, 0, 6) });
            var s = new StackPanel { Margin = new Thickness(12, 12, 12, 0) }; Grid.SetColumn(s, 1); m.Children.Add(s);
            foreach (var x in new[] { new { n = "Texto", w = 56.0, h = 6.0, a = 0.0 }, new { n = "Gris", w = 38.0, h = 5.0, a = 6.0 }, new { n = "Fuerte", w = 26.0, h = 11.0, a = 9.0 } })
                s.Children.Add(new Border { Background = b(x.n), Width = x.w, Height = x.h, CornerRadius = new CornerRadius(x.h / 2), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, x.a, 0, 0) });
            var todo = new StackPanel(); todo.Children.Add(new Border { Child = m, Background = b("Fondo"), CornerRadius = new CornerRadius(6) });
            string nombre = t == null ? "OpenClips" : t.Titulo();
            todo.Children.Add(new TextBlock { Text = nombre, FontSize = 12.5, Margin = new Thickness(4, 6, 4, 0), MaxWidth = 122, HorizontalAlignment = HorizontalAlignment.Left, TextTrimming = TextTrimming.CharacterEllipsis });
            var r = new RadioButton { Content = todo, GroupName = "tema", Style = (Style)w.FindResource("Carta"), IsChecked = (tema == null ? null : tema.Id) == (t == null ? null : t.Id), IsEnabled = si };
            if (!si) { r.ToolTip = Txt.T("Tus apps usan el mismo tema, y este solo está en OpenClips"); ToolTipService.SetShowOnDisabled(r, true); }
            System.Windows.Automation.AutomationProperties.SetName(r, nombre);
            r.Checked += delegate
            {
                string id = t == null ? "" : t.Id;
                Intenta(delegate { if (Temas.Compartido && id != "") Temas.Compartir(id); else Poner(delegate(Config x) { x.Tema = id; }); });
                var nuevo = Temas.Actual(this.c); Ensanchar(nuevo); // first, so the picture has the final size
                // From the click or, with the keyboard, from the middle of the button.
                bool raton = System.Windows.Input.InputManager.Current.MostRecentInputDevice is System.Windows.Input.MouseDevice && r.IsMouseOver;
                Point p = raton ? System.Windows.Input.Mouse.GetPosition(this.todo) : r.TranslatePoint(new Point(r.ActualWidth / 2, r.ActualHeight / 2), this.todo);
                Mudar(delegate { tema = nuevo; Pintar(); Escena(); compartible(); huella = Huella(); }, delegate { return p; });
            };
            return r;
        }
        void Intenta(Action f) { try { f(); } catch (TemaMalo) { mensaje = Txt.T("No se pudo guardar. Revisa el espacio en tu disco"); Ver(); } }
        void Instalar()
        {
            var d = new OpenFileDialog { Filter = Txt.T("Temas") + " (*.opentheme)|*.opentheme", Title = Txt.T("Instalar tema") };
            if (d.ShowDialog(w) == true) { mensaje = Instalar(d.FileName); Releer(); Ver(); }
        }
        static string Instalar(string ruta)
        {
            try { return Txt.T("Se instaló {0}", Temas.Instalar(ruta).Titulo()); }
            catch (TemaMalo e)
            {
                return e.Message == "nuevo" ? Txt.T("Ese tema necesita una versión más nueva de OpenClips") : e.Message == "oficial" ? Txt.T("Ese tema ya viene incluido")
                    : e.Message == "disco" ? Txt.T("No se pudo guardar. Revisa el espacio en tu disco") : Txt.T("Ese archivo no es un tema válido");
            }
        }

        // One of the person's pictures, and its controls once there is one.
        void Ranura(string cual, string t, string d)
        {
            Foto f; bool hay = mias.TryGetValue(cual, out f); TextBlock det = null;
            var bs = new StackPanel { Orientation = Orientation.Horizontal };
            var elige = new Button { Content = hay ? Txt.T("Cambiar") : Txt.T("Elegir") }; System.Windows.Automation.AutomationProperties.SetName(elige, (string)elige.Content + ": " + t); bs.Children.Add(elige);
            elige.Click += delegate
            {
                var o = new OpenFileDialog { Filter = Txt.T("Imágenes") + " (*.png, *.jpg, *.webp)|*.png;*.jpg;*.jpeg;*.webp", Title = t };
                if (o.ShowDialog(w) == true && !Elegir(cual, o.FileName)) det.Text = Txt.T("No se pudo usar esa imagen. Prueba con un PNG o un JPG");
            };
            if (hay)
            {
                var q = new Button { Content = Txt.T("Quitar"), Margin = new Thickness(8, 0, 0, 0) }; System.Windows.Automation.AutomationProperties.SetName(q, (string)q.Content + ": " + t); bs.Children.Add(q);
                q.Click += delegate { Vaciar(); Intenta(delegate { Temas.Poner(cual, null); }); Releer(); Ver(); };
            }
            det = Fila(t, d, bs); if (!hay || cual == "notice") return;
            Func<double, string> cien = delegate(double v) { return Math.Round(v * 100) + "%"; };
            if (cual == "background")
            {
                Regla(Txt.T("Cubrir con el color del tema"), 0, 1, 0.05, f.Cubrir, cien, delegate(double v) { Cambia(cual, delegate(Foto x) { x.Cubrir = v; }); });
                Regla(Txt.T("Desenfoque"), 0, 40, 1, f.Borroso, delegate(double v) { return v.ToString("0"); }, delegate(double v) { Cambia(cual, delegate(Foto x) { x.Borroso = v; }); });
                return;
            }
            Regla(Txt.T("Tamaño"), 0.3, 1, 0.05, f.Alto, cien, delegate(double v) { Cambia(cual, delegate(Foto x) { x.Alto = v; }); });
            Regla(Txt.T("Opacidad"), 0.1, 1, 0.05, f.Opacidad, cien, delegate(double v) { Cambia(cual, delegate(Foto x) { x.Opacidad = v; }); });
            Opciones(Txt.T("Lado"), null, f.Izquierda, new object[] { true, Txt.T("Izquierda"), false, Txt.T("Derecha") }, delegate(object v) { Cambia(cual, delegate(Foto x) { x.Izquierda = (bool)v; }); });
        }
        void Regla(string t, double min, double max, double paso, double valor, Func<double, string> texto, Action<double> f)
        {
            var s = new Slider { Minimum = min, Maximum = max, Value = valor, Width = 220, TickFrequency = paso, IsSnapToTickEnabled = true, SmallChange = paso, LargeChange = paso * 4, VerticalAlignment = VerticalAlignment.Center };
            System.Windows.Automation.AutomationProperties.SetName(s, t);
            var n = new TextBlock { Text = texto(valor), Width = 52, TextAlignment = TextAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
            s.ValueChanged += delegate { n.Text = texto(s.Value); f(s.Value); };
            var p = new StackPanel { Orientation = Orientation.Horizontal }; p.Children.Add(s); p.Children.Add(n); Fila(t, null, p);
        }
        // It is seen right away and saved when the slider rests.
        readonly DispatcherTimer guarda = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) }; string porGuardar;
        void Cambia(string cual, Action<Foto> f)
        {
            if (guarda.IsEnabled && porGuardar != cual) Guardar();
            Foto x; if (!mias.TryGetValue(cual, out x)) return;
            f(x); Escena(); porGuardar = cual; guarda.Stop(); guarda.Start();
        }
        void Guardar()
        {
            if (!guarda.IsEnabled) return; guarda.Stop(); Foto x;
            if (mias.TryGetValue(porGuardar, out x)) try { Temas.Poner(porGuardar, x); huella = Huella(); } catch (TemaMalo) { }
        }

        // Saves a smaller copy and uses it. The original is only read.
        bool Elegir(string cual, string ruta)
        {
            Vaciar();
            try
            {
                string ext; var b = Achicar(Temas.Elegida(ruta), cual == "background" ? 2560 : cual == "character" ? 1600 : 256, cual == "notice", out ext);
                Foto f, antes; f = mias.TryGetValue(cual, out antes) ? antes : new Foto(); f.Archivo = Temas.Guardar(cual, b, ext);
                Temas.Poner(cual, f);
            }
            catch (Exception e) { Registro.Log("Elegir imagen: " + e.Message); mias = Temas.Mias(); return false; }
            Releer(); if (cual == "character") Ensanchar(tema); Ver(); return true;
        }
        // JPEG when nothing is transparent, PNG otherwise: Windows can open WebP but not write it.
        static byte[] Achicar(byte[] b, int max, bool png, out string ext)
        {
            for (; ; max = max * 3 / 4)
            {
                BitmapSource s = Abrir(b, delegate(int w, int h) { return (double)max / Math.Max(w, h); }); var giro = Giro(b); if (giro != null) s = new TransformedBitmap(s, giro);
                s = new FormatConvertedBitmap(s, PixelFormats.Bgra32, null, 0); bool clara = false;
                var fila = new byte[s.PixelWidth * 4]; for (int y = 0; y < s.PixelHeight && !clara; y++) { s.CopyPixels(new Int32Rect(0, y, s.PixelWidth, 1), fila, fila.Length, 0); for (int x = 3; x < fila.Length; x += 4) if (fila[x] != 255) { clara = true; break; } }
                BitmapEncoder e; if (clara || png) { e = new PngBitmapEncoder(); ext = ".png"; } else { e = new JpegBitmapEncoder { QualityLevel = 90 }; ext = ".jpg"; }
                e.Frames.Add(BitmapFrame.Create(s, null, null, null)); // without the data of the original, such as where it was taken
                using (var m = new MemoryStream()) { e.Save(m); if (m.Length <= 16 << 20) return m.ToArray(); }
            }
        }
        // Phone photos are stored lying down, with a note of how to turn them.
        static Transform Giro(byte[] b)
        {
            int n = 1;
            try { var m = BitmapDecoder.Create(new MemoryStream(b), BitmapCreateOptions.DelayCreation | BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.None).Frames[0].Metadata as BitmapMetadata; object o = m == null ? null : m.GetQuery("System.Photo.Orientation"); if (o is ushort) n = (ushort)o; }
            catch (Exception) { } // not every format has it
            if (n < 2 || n > 8) return null;
            var g = new TransformGroup(); if (n == 2 || n == 4 || n == 5 || n == 7) g.Children.Add(new ScaleTransform(-1, 1));
            g.Children.Add(new RotateTransform(n == 3 || n == 4 ? 180 : n == 6 || n == 7 ? 90 : n == 5 || n == 8 ? 270 : 0)); return g;
        }
    }
}
