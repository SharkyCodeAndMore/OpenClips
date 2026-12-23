using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace OpenClips
{
    // Ventana de ajustes. Cada cambio se guarda al momento y la bandeja lo toma en un segundo.
    public class Ajustes
    {
        Window w; StackPanel raiz; Config c = Config.Cargar(); TextBlock peso, pistas;
        const string Arranque = @"Software\Microsoft\Windows\CurrentVersion\Run";

        public static void Abrir()
        {
            var a = new Ajustes();
            using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("Ajustes.xaml")) a.w = (Window)XamlReader.Load(s);
            a.raiz = (StackPanel)a.w.FindName("Raiz");
            a.w.Icon = Imagen(64, true);
            a.Construir();
            a.w.SourceInitialized += delegate { int si = 1; Nativo.DwmSetWindowAttribute(new System.Windows.Interop.WindowInteropHelper(a.w).Handle, 20, ref si, 4); };
            new Application().Run(a.w);
        }
        static BitmapSource Imagen(int n, bool fondo)
        {
            using (var b = Icono.Dibujar(n, System.Drawing.Color.White, fondo ? System.Drawing.Color.Black : (System.Drawing.Color?)null, true, false))
            using (var m = new MemoryStream())
            { b.Save(m, System.Drawing.Imaging.ImageFormat.Png); m.Position = 0; return BitmapFrame.Create(m, BitmapCreateOptions.None, BitmapCacheOption.OnLoad); }
        }
        void Poner(Action<Config> f) { c = Config.Editar(f); Peso(); Orden(); }

        void Orden()
        {
            if (pistas == null) return;
            var l = new List<string>();
            if (c.Pistas != "separadas") l.Add("mezcla");
            if (c.Pistas != "mezcla") { if (c.GrabarMic) l.Add("micrófono"); if (c.GrabarJuego) l.Add("juego"); if (c.GrabarVoz) l.Add("Discord"); }
            if (!c.GrabarMic && !c.GrabarJuego && !c.GrabarVoz) { pistas.Text = "Los clips saldrán sin audio."; return; }
            string s = ""; for (int i = 0; i < l.Count; i++) s += (i > 0 ? ", " : "") + (i + 1) + " " + l[i];
            pistas.Text = "Orden en el clip: " + s + "." + (c.Pistas == "separadas" && l.Count > 1 ? " Casi todos los reproductores solo tocan la primera." : "");
        }

        void Construir()
        {
            var cab = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 6) };
            cab.Children.Add(new Image { Source = Imagen(72, false), Width = 30, Height = 30, Margin = new Thickness(0, 0, 12, 0) });
            cab.Children.Add(new TextBlock { Text = "OpenClips", FontSize = 24, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center });
            raiz.Children.Add(cab);

            Titulo("Clips");
            var carpeta = new Button { Content = Corta(c.Carpeta), ToolTip = c.Carpeta, HorizontalAlignment = HorizontalAlignment.Right };
            carpeta.Click += delegate
            {
                using (var d = new System.Windows.Forms.FolderBrowserDialog { SelectedPath = c.Carpeta, Description = "Carpeta donde se guardan los clips" })
                    if (d.ShowDialog() == System.Windows.Forms.DialogResult.OK) { Poner(delegate(Config x) { x.Carpeta = d.SelectedPath; }); carpeta.Content = Corta(c.Carpeta); carpeta.ToolTip = c.Carpeta; }
            };
            Fila("Carpeta", "Cada juego tiene su propia subcarpeta", carpeta);
            Segmentos("Duración", "Cuánto hacia atrás guarda cada clip", c.Segundos, new object[] { 15, "15 s", 30, "30 s", 60, "1 min", 90, "1 min 30 s", 120, "2 min" }, delegate(Config x, object v) { x.Segundos = (int)v; });
            Atajo("Guardar clip", c.TeclaClip, delegate(Config x, string s) { x.TeclaClip = s; });

            Titulo("Video");
            Segmentos("Resolución", null, c.Alto, new object[] { 1080, "1080p", 1440, "2K", 0, "La del juego" }, delegate(Config x, object v) { x.Alto = (int)v; });
            Segmentos("Cuadros por segundo", "120 sirve para cámara lenta; pesa más y exige más", c.Fps, new object[] { 30, "30", 60, "60", 120, "120" }, delegate(Config x, object v) { x.Fps = (int)v; });
            Segmentos("Formato", "HEVC pesa menos; H.264 se abre en todos lados", c.Formato, new object[] { "h264", "H.264", "hevc", "HEVC" }, delegate(Config x, object v) { x.Formato = (string)v; });
            Segmentos("Calidad", null, c.Calidad, new object[] { "ligera", "Ligera", "normal", "Normal", "alta", "Alta" }, delegate(Config x, object v) { x.Calidad = (string)v; });
            var op = new List<object> { "auto", "Automático" };
            foreach (string g in Captura.Disponibles()) { op.Add(g); op.Add(Bandeja.Nom(g)); }
            Segmentos("Gráfica que graba", c.GraficaMedida != "" ? "Automático usa " + Bandeja.Nom(c.GraficaMedida) + ", según la última prueba" : "Compáralas desde el icono junto al reloj, con el juego abierto", c.Grafica, op.ToArray(), delegate(Config x, object v) { x.Grafica = (string)v; });
            Interruptor("Mostrar toda la pantalla al jugar", "Apagado, el clip solo muestra el juego. Enciéndelo si un juego sale en negro", c.Fuente == "monitor", delegate(bool v) { Poner(delegate(Config x) { x.Fuente = v ? "monitor" : "juego"; }); });
            Interruptor("Clips del escritorio", "Graba tu pantalla también cuando no hay un juego abierto. Usa la gráfica todo el tiempo", c.Escritorio, delegate(bool v) { Poner(delegate(Config x) { x.Escritorio = v; }); });
            peso = new TextBlock { Foreground = Gris(), Margin = new Thickness(0, 10, 0, 0) }; raiz.Children.Add(peso); Peso();

            Titulo("Audio");
            var mic = new ComboBox { Width = 330, HorizontalAlignment = HorizontalAlignment.Right };
            mic.Items.Add(new ComboBoxItem { Content = "El predeterminado de Windows", Tag = "" });
            foreach (var m in Microfonos.Lista()) mic.Items.Add(new ComboBoxItem { Content = m.Value, Tag = m.Key });
            mic.SelectedIndex = 0;
            foreach (ComboBoxItem i in mic.Items) if ((string)i.Tag == c.Microfono) mic.SelectedItem = i;
            mic.SelectionChanged += delegate { string id = (string)((ComboBoxItem)mic.SelectedItem).Tag; Poner(delegate(Config x) { x.Microfono = id; }); };
            Fila("Micrófono", null, mic);
            Atajo("Silenciar micrófono", c.TeclaMic, delegate(Config x, string s) { x.TeclaMic = s; });
            Interruptor("Grabar micrófono", c.GrabarMic, delegate(bool v) { Poner(delegate(Config x) { x.GrabarMic = v; }); });
            Interruptor("Grabar juego", c.GrabarJuego, delegate(bool v) { Poner(delegate(Config x) { x.GrabarJuego = v; }); });
            Interruptor("Grabar Discord", c.GrabarVoz, delegate(bool v) { Poner(delegate(Config x) { x.GrabarVoz = v; }); });
            Volumen("Volumen del micrófono", "Súbelo si tu voz se oye baja en los clips", c.VolMic, delegate(Config x, int v) { x.VolMic = v; });
            Volumen("Volumen del juego", null, c.VolJuego, delegate(Config x, int v) { x.VolJuego = v; });
            Volumen("Volumen de Discord", null, c.VolVoz, delegate(Config x, int v) { x.VolVoz = v; });
            Segmentos("Pistas del clip", "Mezcla: todo junto, para compartir. Separadas: para editar", c.Pistas, new object[] { "ambas", "Las dos", "mezcla", "Mezcla", "separadas", "Separadas" }, delegate(Config x, object v) { x.Pistas = (string)v; });
            pistas = new TextBlock { Foreground = Gris(), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 10, 0, 0) }; raiz.Children.Add(pistas); Orden();

            Titulo("Sistema");
            bool auto; using (var k = Registry.CurrentUser.OpenSubKey(Arranque)) auto = k != null && k.GetValue("OpenClips") != null;
            Interruptor("Iniciar con Windows", auto, delegate(bool v)
            {
                using (var k = Registry.CurrentUser.CreateSubKey(Arranque))
                    if (v) k.SetValue("OpenClips", "\"" + Assembly.GetExecutingAssembly().Location + "\""); else k.DeleteValue("OpenClips", false);
            });
            Interruptor("Avisos en pantalla", c.Avisos, delegate(bool v) { Poner(delegate(Config x) { x.Avisos = v; }); });
            Segmentos("Sonido al guardar", "Tócalos para escucharlos", c.Sonido ? c.Tono : "", new object[] { "suave", "Suave", "gota", "Gota", "clic", "Clic", "", "Ninguno" }, delegate(Config x, object v) { x.Sonido = (string)v != ""; if (x.Sonido) { x.Tono = (string)v; Aviso.Sonar(x.Tono); } });

            Titulo("Juegos");
            raiz.Children.Add(new TextBlock { Text = "Los juegos se activan solos: al abrirlos a pantalla completa o en ventana sin bordes, OpenClips los reconoce por su tienda o por cuánto usan la gráfica. Si alguno no aparece, agrégalo aquí y se activará cada vez que lo abras, aunque esté en ventana.", Foreground = Gris(), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 6) });
            var lista = new StackPanel();
            var abiertos = new Button { Content = "Elegir uno abierto" };
            abiertos.Click += delegate
            {
                var m = new ContextMenu { PlacementTarget = abiertos, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom };
                foreach (var k in Abiertos())
                {
                    string exe = k.Key, n = k.Value; var i = new MenuItem { Header = n.Replace("_", "__"), ToolTip = exe };
                    i.Click += delegate { Agregar(exe, n); Juegos(lista); }; m.Items.Add(i);
                }
                if (m.Items.Count == 0) m.Items.Add(new MenuItem { Header = "Abre el juego primero", IsEnabled = false });
                m.IsOpen = true;
            };
            var buscar = new Button { Content = "Buscar el .exe", Margin = new Thickness(8, 0, 0, 0) };
            buscar.Click += delegate
            {
                var d = new OpenFileDialog { Filter = "Programas (*.exe)|*.exe", Title = "Elige el .exe del juego, no el de su launcher" };
                if (d.ShowDialog(w) == true) { Agregar(d.FileName, Nombres.DeTienda(d.FileName) ?? Nombres.DePrograma(d.FileName, "")); Juegos(lista); }
            };
            var botones = new StackPanel { Orientation = Orientation.Horizontal }; botones.Children.Add(abiertos); botones.Children.Add(buscar);
            Fila("Agregar un juego", "Lo más seguro es abrirlo y elegirlo de la lista", botones);
            raiz.Children.Add(lista); Juegos(lista);
        }

        void Agregar(string exe, string nombre)
        {
            Poner(delegate(Config x)
            {
                var j = x.Buscar(exe); string a;
                if (x.Alias.TryGetValue(nombre, out a) && !string.IsNullOrWhiteSpace(a)) nombre = a;
                if (j == null) x.Juegos.Add(new Juego { Exe = exe, Nombre = nombre }); else j.Ignorar = false;
            });
        }

        // Programas con ventana que podrian ser un juego: exe -> nombre.
        static SortedDictionary<string, string> Abiertos()
        {
            var r = new SortedDictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var p in System.Diagnostics.Process.GetProcesses())
                using (p)
                {
                    if (p.MainWindowHandle == IntPtr.Zero) continue;
                    string e = Nativo.RutaDe((uint)p.Id);
                    if (e != null && !Nombres.Descartado(e)) r[e] = Nombres.DeTienda(e) ?? Nombres.DePrograma(e, p.MainWindowTitle);
                }
            return r;
        }

        void Juegos(StackPanel p)
        {
            p.Children.Clear();
            if (c.Juegos.Count == 0) { p.Children.Add(new TextBlock { Text = "Aparecerán aquí la primera vez que los abras.", Foreground = Gris(), Margin = new Thickness(0, 8, 0, 0) }); return; }
            foreach (var j0 in c.Juegos)
            {
                var j = j0;
                var g = new Grid { Margin = new Thickness(0, 8, 0, 0), ToolTip = j.Exe };
                g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                var t = new TextBox { Text = j.Nombre, Opacity = j.Ignorar ? 0.45 : 1 };
                t.LostFocus += delegate
                {
                    string n = Nombres.Limpio(t.Text); if (n.Length == 0) n = j.Nombre; t.Text = n;
                    if (n != j.Nombre) { j.Nombre = n; Poner(delegate(Config x) { var y = x.Buscar(j.Exe); if (y != null) y.Nombre = n; }); }
                };
                t.KeyDown += delegate(object s, KeyEventArgs e) { if (e.Key == Key.Enter) Keyboard.ClearFocus(); };
                var a = new Button { Content = j.Ignorar ? "Ignorado" : "Se graba", Width = 100, Margin = new Thickness(8, 0, 0, 0) };
                a.Click += delegate { Poner(delegate(Config x) { var y = x.Buscar(j.Exe); if (y != null) y.Ignorar = !j.Ignorar; }); Juegos(p); };
                var q = new Button { Content = "Olvidar", Margin = new Thickness(8, 0, 0, 0) };
                q.Click += delegate { Poner(delegate(Config x) { x.Juegos.RemoveAll(delegate(Juego y) { return y.Exe == j.Exe; }); }); Juegos(p); };
                Grid.SetColumn(a, 1); Grid.SetColumn(q, 2);
                g.Children.Add(t); g.Children.Add(a); g.Children.Add(q); p.Children.Add(g);
            }
            p.Children.Add(new TextBlock { Text = "El nombre es el de su carpeta. Los clips ya guardados no se mueven.", Foreground = Gris(), Margin = new Thickness(0, 10, 0, 0) });
        }

        void Peso()
        {
            if (peso == null) return;
            int a = c.Alto == 0 ? (int)SystemParameters.PrimaryScreenHeight : c.Alto; int k = c.Kbps(a * 16 / 9, a);
            peso.Text = "Un clip de " + c.Segundos + " s pesa hasta " + (k + 768) / 8 * c.Segundos / 1000 + " MB aproximadamente.";
        }
        static Brush Gris() { return new SolidColorBrush(Color.FromRgb(140, 140, 140)); }
        static string Corta(string s) { return s.Length > 44 ? s.Substring(0, 12) + "..." + s.Substring(s.Length - 29) : s; }
        void Titulo(string s) { raiz.Children.Add(new TextBlock { Text = s, FontSize = 17, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 28, 0, 4) }); }

        void Fila(string t, string d, FrameworkElement e)
        {
            var g = new Grid { MinHeight = 52 };
            g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var s = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 16, 0) };
            s.Children.Add(new TextBlock { Text = t, TextWrapping = TextWrapping.Wrap });
            if (d != null) s.Children.Add(new TextBlock { Text = d, FontSize = 12, Foreground = Gris(), TextWrapping = TextWrapping.Wrap });
            e.VerticalAlignment = VerticalAlignment.Center; Grid.SetColumn(e, 1);
            g.Children.Add(s); g.Children.Add(e);
            raiz.Children.Add(new Border { Child = g, BorderBrush = new SolidColorBrush(Color.FromRgb(28, 28, 28)), BorderThickness = new Thickness(0, 0, 0, 1) });
        }
        void Segmentos(string t, string d, object valor, object[] op, Action<Config, object> f)
        {
            var p = new StackPanel { Orientation = Orientation.Horizontal };
            for (int i = 0; i < op.Length; i += 2)
            {
                object v = op[i];
                var r = new RadioButton { Content = op[i + 1], GroupName = t, Style = (Style)w.FindResource("Seg"), IsChecked = v.Equals(valor) };
                r.Checked += delegate { Poner(delegate(Config x) { f(x, v); }); };
                p.Children.Add(r);
            }
            Fila(t, d, new Border { Child = p, Style = (Style)w.FindResource("Marco") });
        }
        void Volumen(string t, string d, int valor, Action<Config, int> f)
        {
            var s = new Slider { Minimum = 0, Maximum = 400, Value = valor, Width = 230, TickFrequency = 5, IsSnapToTickEnabled = true, SmallChange = 5, LargeChange = 25, VerticalAlignment = VerticalAlignment.Center };
            System.Windows.Automation.AutomationProperties.SetName(s, t);
            var n = new TextBlock { Text = valor + "%", Width = 48, TextAlignment = TextAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
            var espera = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
            Action guardar = delegate { espera.Stop(); int v = (int)s.Value; Poner(delegate(Config x) { f(x, v); }); };
            espera.Tick += delegate { guardar(); };
            s.ValueChanged += delegate { n.Text = (int)s.Value + "%"; espera.Stop(); espera.Start(); };
            w.Closing += delegate { if (espera.IsEnabled) guardar(); };
            var normal = new Button { Content = "Original", ToolTip = "Volver al volumen original", Padding = new Thickness(0), Margin = new Thickness(10, 0, 0, 0) };
            normal.Click += delegate { s.Value = 100; };
            var p = new StackPanel { Orientation = Orientation.Horizontal }; p.Children.Add(s); p.Children.Add(n); p.Children.Add(normal);
            Fila(t, d, p);
        }
        void Interruptor(string t, bool v, Action<bool> f) { Interruptor(t, null, v, f); }
        void Interruptor(string t, string d, bool v, Action<bool> f)
        {
            var k = new CheckBox { IsChecked = v };
            k.Checked += delegate { f(true); }; k.Unchecked += delegate { f(false); };
            Fila(t, d, k);
        }
        void Atajo(string t, string valor, Action<Config, string> f)
        {
            var b = new Button { Content = valor, MinWidth = 120, HorizontalAlignment = HorizontalAlignment.Right }; bool espera = false;
            b.Click += delegate { espera = true; b.Content = "Presiona la tecla..."; };
            b.LostKeyboardFocus += delegate { if (espera) { espera = false; b.Content = valor; } };
            b.PreviewKeyDown += delegate(object s, KeyEventArgs e)
            {
                if (!espera) return;
                e.Handled = true;
                Key k = e.Key == Key.System ? e.SystemKey : e.Key;
                if (k == Key.Escape) { espera = false; b.Content = valor; return; }
                if (k == Key.LeftAlt || k == Key.RightAlt || k == Key.LeftCtrl || k == Key.RightCtrl || k == Key.LeftShift || k == Key.RightShift || k == Key.LWin || k == Key.RWin) return;
                var m = Keyboard.Modifiers;
                bool f1 = k >= Key.F1 && k <= Key.F24;
                if (m == ModifierKeys.None && !f1) { b.Content = "Agrega Alt, Ctrl o Shift"; return; }
                string n = ((m & ModifierKeys.Control) != 0 ? "Ctrl+" : "") + ((m & ModifierKeys.Alt) != 0 ? "Alt+" : "") + ((m & ModifierKeys.Shift) != 0 ? "Shift+" : "")
                    + (System.Windows.Forms.Keys)KeyInterop.VirtualKeyFromKey(k);
                espera = false; valor = n; b.Content = n; Poner(delegate(Config x) { f(x, n); });
            };
            Fila(t, null, b);
        }
    }
}
