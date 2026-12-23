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
        Window w; StackPanel raiz; Config c = Config.Cargar(); TextBlock peso, pistas; Nueva nueva; string estado = "", enVersion = ""; Border banda; TextBlock version; Button revisa;
        const string Arranque = @"Software\Microsoft\Windows\CurrentVersion\Run";

        public static void Abrir()
        {
            var a = new Ajustes();
            using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("Ajustes.xaml")) a.w = (Window)XamlReader.Load(s);
            a.raiz = (StackPanel)a.w.FindName("Raiz");
            a.w.Icon = Imagen(64, true);
            a.Construir(); a.Vigilar(); if (a.c.BuscarNuevas) a.BuscarNueva(false);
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
            if (c.Pistas != "separadas") l.Add(Txt.T("todo junto"));
            if (c.Pistas != "mezcla") { if (c.GrabarMic) l.Add(Txt.T("micrófono")); if (c.GrabarJuego) l.Add(Txt.T("juego")); if (c.GrabarVoz) l.Add("Discord"); }
            if (!c.GrabarMic && !c.GrabarJuego && !c.GrabarVoz) { pistas.Text = Txt.T("Apagaste los tres sonidos: tus clips van a salir mudos."); return; }
            if (l.Count == 1) { pistas.Text = c.Pistas == "separadas" ? Txt.T("El clip trae un solo audio: {0}.", l[0]) : Txt.T("El clip trae un solo audio, con todo junto."); return; }
            string s = ""; for (int i = 0; i < l.Count; i++) s += (i > 0 ? ", " : "") + (i + 1) + ". " + l[i];
            pistas.Text = Txt.T("En tu editor vas a ver estas pistas: {0}.", s) + " " + (c.Pistas == "separadas" ? Txt.T("Si solo abres el clip para verlo, normalmente se oye nada más la primera.") : Txt.T("Si solo abres el clip para verlo, se oye todo junto."));
        }

        void Version() { version.Text = enVersion; version.Visibility = enVersion == "" ? Visibility.Collapsed : Visibility.Visible; }

        void BuscarNueva(bool decir)
        {
            revisa.IsEnabled = false; if (decir) { enVersion = Txt.T("Buscando..."); Version(); }
            System.Threading.ThreadPool.QueueUserWorkItem(delegate
            {
                Nueva n = null; bool bien = true;
                try { n = Actualizador.Buscar(); } catch (Exception e) { bien = false; Registro.Log("Buscar version: " + e.Message); }
                w.Dispatcher.BeginInvoke((Action)delegate
                {
                    revisa.IsEnabled = true; if (bien) nueva = n;
                    enVersion = !bien ? (decir ? Txt.T("No se pudo revisar. Checa tu internet") : "") : n != null ? Txt.T("Ya salió la {0}", n.Version) : Txt.T("Tienes la más nueva");
                    Version(); Banda(); if (decir && n != null) banda.BringIntoView();
                });
            });
        }

        // Franja de arriba con el boton. La bandeja hace el trabajo y va dejando el estado.
        void Banda()
        {
            banda.Visibility = nueva == null ? Visibility.Collapsed : Visibility.Visible; if (nueva == null) return;
            bool va = estado == "pedida" || estado == "descargando" || estado == "juego";
            var g = new Grid(); g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var s = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 16, 0) };
            s.Children.Add(new TextBlock { Text = Txt.T("Hay una versión nueva de OpenClips"), TextWrapping = TextWrapping.Wrap });
            s.Children.Add(new TextBlock { FontSize = 12, Foreground = Gris(), TextWrapping = TextWrapping.Wrap, Text =
                estado == "juego" ? Txt.T("Se actualiza cuando cierres el juego") : va ? Txt.T("Se va a cerrar y abrir solo") : estado == "error" ? Txt.T("No se pudo actualizar") + ". " + Txt.T("Sigues con la versión que ya tenías")
                : Txt.T("Versión {0}. Tus ajustes y tus clips no se tocan", nueva.Version) });
            var b = new Button { Content = va ? Txt.T("Actualizando...") : Txt.T("Actualizar"), IsEnabled = !va, VerticalAlignment = VerticalAlignment.Center, Style = (Style)w.FindResource(va ? typeof(Button) : (object)"Fuerte") };
            b.Click += delegate
            {
                Actualizador.Estado = estado = "pedida"; Banda();
                System.Threading.Mutex m; if (System.Threading.Mutex.TryOpenExisting(Actualizador.Prefijo + "Bandeja", out m)) m.Dispose(); else System.Diagnostics.Process.Start(Assembly.GetExecutingAssembly().Location);
            };
            var bs = new StackPanel { Orientation = Orientation.Horizontal };
            if (!va)
            {
                var q = new Button { Content = Txt.T("Ver qué cambió"), Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center }; string pag = nueva.Pagina;
                q.Click += delegate { if (pag.StartsWith("https://github.com/")) System.Diagnostics.Process.Start(pag); };
                bs.Children.Add(q);
            }
            bs.Children.Add(b); Grid.SetColumn(bs, 1); g.Children.Add(s); g.Children.Add(bs); banda.Child = g;
        }
        void Vigilar()
        {
            var t = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
            t.Tick += delegate { string e = Actualizador.Estado; if (e != estado) { estado = e; Banda(); } }; t.Start();
        }

        void Rehacer() { raiz.Children.Clear(); peso = pistas = null; Construir(); }

        void Construir()
        {
            var cab = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 6) };
            cab.Children.Add(new Image { Source = Imagen(72, false), Width = 30, Height = 30, Margin = new Thickness(0, 0, 12, 0) });
            cab.Children.Add(new TextBlock { Text = "OpenClips", FontSize = 24, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center });
            raiz.Children.Add(cab);
            banda = new Border { CornerRadius = new CornerRadius(8), Background = new SolidColorBrush(Color.FromRgb(26, 26, 26)), Padding = new Thickness(16, 10, 10, 10), Margin = new Thickness(0, 14, 0, 0), Visibility = Visibility.Collapsed }; raiz.Children.Add(banda); Banda();

            Titulo("Clips");
            var carpeta = new Button { Content = Corta(c.Carpeta), ToolTip = c.Carpeta, HorizontalAlignment = HorizontalAlignment.Right };
            carpeta.Click += delegate
            {
                using (var d = new System.Windows.Forms.FolderBrowserDialog { SelectedPath = c.Carpeta, Description = Txt.T("¿Dónde quieres guardar tus clips?") })
                    if (d.ShowDialog() == System.Windows.Forms.DialogResult.OK) { Poner(delegate(Config x) { x.Carpeta = d.SelectedPath; }); carpeta.Content = Corta(c.Carpeta); carpeta.ToolTip = c.Carpeta; }
            };
            Fila(Txt.T("Dónde se guardan"), Txt.T("Adentro se crea una carpeta para cada juego"), carpeta);
            Segmentos(Txt.T("Duración del búfer"), Txt.T("Cuánto se guarda de lo que acaba de pasar"), c.Segundos, new object[] { 15, "15 s", 30, "30 s", 60, "1 min", 90, "1 min 30 s", 120, "2 min" }, delegate(Config x, object v) { x.Segundos = (int)v; });
            Atajo(Txt.T("Tecla para guardar un clip"), c.TeclaClip, delegate(Config x, string s) { x.TeclaClip = s; });

            Atajo(Txt.T("Tecla para grabar de corrido"), c.TeclaGrabar, delegate(Config x, string s) { x.TeclaGrabar = s; }, Txt.T("Una vez para empezar y otra para detener"));

            Titulo(Txt.T("Video"));
            Segmentos(Txt.T("Resolución"), null, c.Alto, new object[] { 1080, "1080p", 1440, "2K", 0, Txt.T("Igual que el juego") }, delegate(Config x, object v) { x.Alto = (int)v; });
            Segmentos(Txt.T("Cuadros por segundo (FPS)"), Txt.T("60 se ve fluido. 120 es para hacer cámara lenta, pero el clip pesa más"), c.Fps, new object[] { 30, "30", 60, "60", 120, "120" }, delegate(Config x, object v) { x.Fps = (int)v; });
            Segmentos(Txt.T("Formato"), Txt.T("H.264 se abre en cualquier lado. HEVC pesa menos, pero algunos programas no lo abren"), c.Formato, new object[] { "h264", "H.264", "hevc", "HEVC" }, delegate(Config x, object v) { x.Formato = (string)v; });
            Segmentos(Txt.T("Calidad"), Txt.T("Entre más alta, mejor se ve, pero pesa más"), c.Calidad, new object[] { "ligera", Txt.T("Ligera"), "normal", Txt.T("Normal"), "alta", Txt.T("Alta") }, delegate(Config x, object v) { x.Calidad = (string)v; });
            var op = new List<object> { "auto", Txt.T("Automático") };
            foreach (string g in Captura.Disponibles()) { op.Add(g); op.Add(Bandeja.Nom(g)); }
            Segmentos(Txt.T("Gráfica para grabar"), op.Count == 2 ? Txt.T("No se pudo usar tu gráfica, así que graba el procesador y el juego puede ir más lento. Actualiza los controladores de tu gráfica") : c.GraficaMedida != "" ? Txt.T("En tu última prueba, el juego corrió mejor grabando con {0}. Automático usa esa", Bandeja.Nom(c.GraficaMedida)) : Txt.T("Si el juego va más lento al grabar, prueba con otra"), c.Grafica, op.ToArray(), delegate(Config x, object v) { x.Grafica = (string)v; });
            Interruptor(Txt.T("Grabar toda la pantalla mientras juegas"), Txt.T("Actívalo solo si un juego te sale en negro en los clips"), c.Fuente == "monitor", delegate(bool v) { Poner(delegate(Config x) { x.Fuente = v ? "monitor" : "juego"; }); });
            Interruptor(Txt.T("Grabar también sin juego"), Txt.T("Para sacar clips de tu escritorio cuando no estás jugando. La gráfica trabaja todo el tiempo"), c.Escritorio, delegate(bool v) { Poner(delegate(Config x) { x.Escritorio = v; }); });
            peso = new TextBlock { Foreground = Gris(), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 10, 0, 0) }; raiz.Children.Add(peso); Peso();

            Titulo("Audio");
            var mic = new ComboBox { Width = 330, HorizontalAlignment = HorizontalAlignment.Right };
            mic.Items.Add(new ComboBoxItem { Content = Txt.T("El que use Windows"), Tag = "" });
            foreach (var m in Microfonos.Lista()) mic.Items.Add(new ComboBoxItem { Content = m.Value, Tag = m.Key });
            mic.SelectedIndex = 0;
            foreach (ComboBoxItem i in mic.Items) if ((string)i.Tag == c.Microfono) mic.SelectedItem = i;
            mic.SelectionChanged += delegate { string id = (string)((ComboBoxItem)mic.SelectedItem).Tag; Poner(delegate(Config x) { x.Microfono = id; }); };
            Fila(Txt.T("Tu micrófono"), null, mic);
            Atajo(Txt.T("Tecla para silenciar el micrófono"), c.TeclaMic, delegate(Config x, string s) { x.TeclaMic = s; });
            Interruptor(Txt.T("Grabar tu voz"), c.GrabarMic, delegate(bool v) { Poner(delegate(Config x) { x.GrabarMic = v; }); });
            Interruptor(Txt.T("Grabar el sonido del juego"), c.GrabarJuego, delegate(bool v) { Poner(delegate(Config x) { x.GrabarJuego = v; }); });
            Interruptor(Txt.T("Grabar a tus amigos en Discord"), c.GrabarVoz, delegate(bool v) { Poner(delegate(Config x) { x.GrabarVoz = v; }); });
            Volumen(Txt.T("Volumen de tu voz"), Txt.T("Súbelo si casi no se te oye en los clips"), c.VolMic, delegate(Config x, int v) { x.VolMic = v; });
            Volumen(Txt.T("Volumen del juego"), null, c.VolJuego, delegate(Config x, int v) { x.VolJuego = v; });
            Volumen(Txt.T("Volumen de Discord"), null, c.VolVoz, delegate(Config x, int v) { x.VolVoz = v; });
            Segmentos(Txt.T("Cómo se guarda el audio"), Txt.T("Junto para compartir, separado para editar"), c.Pistas, new object[] { "mezcla", Txt.T("Junto"), "separadas", Txt.T("Separado"), "ambas", Txt.T("Los dos") }, delegate(Config x, object v) { x.Pistas = (string)v; });
            pistas = new TextBlock { Foreground = Gris(), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 10, 0, 0) }; raiz.Children.Add(pistas); Orden();

            Titulo(Txt.T("General"));
            Segmentos(Txt.T("Idioma"), null, c.Idioma, new object[] { "auto", Txt.T("El de Windows"), "es", "Español", "en", "English", "fr", "Français" }, delegate(Config x, object v) { x.Idioma = (string)v; w.Dispatcher.BeginInvoke((Action)Rehacer); });
            bool auto; using (var k = Registry.CurrentUser.OpenSubKey(Arranque)) auto = k != null && k.GetValue("OpenClips") != null;
            Interruptor(Txt.T("Abrir al prender la PC"), auto, delegate(bool v)
            {
                using (var k = Registry.CurrentUser.CreateSubKey(Arranque))
                    if (v) k.SetValue("OpenClips", "\"" + Assembly.GetExecutingAssembly().Location + "\""); else k.DeleteValue("OpenClips", false);
            });
            Interruptor(Txt.T("Avisar cuando haya una versión nueva"), Txt.T("La busca en GitHub una vez al día. No manda tus datos ni tus clips"), c.BuscarNuevas, delegate(bool v) { Poner(delegate(Config x) { x.BuscarNuevas = v; }); });
            revisa = new Button { Content = Txt.T("Buscar ahora"), HorizontalAlignment = HorizontalAlignment.Right }; revisa.Click += delegate { BuscarNueva(true); };
            version = Fila(Txt.T("Versión {0}", Actualizador.Numero), " ", revisa); Version();
            Interruptor(Txt.T("Mostrar avisos"), Txt.T("El cuadrito que sale en la esquina. No se ve en tus clips"), c.Avisos, delegate(bool v) { Poner(delegate(Config x) { x.Avisos = v; }); });
            Segmentos(Txt.T("Sonido al guardar un clip"), Txt.T("Haz clic en uno para escucharlo"), c.Sonido ? c.Tono : "", new object[] { "suave", Txt.T("Suave"), "gota", Txt.T("Gota"), "clic", Txt.T("Clic"), "", Txt.T("Ninguno") }, delegate(Config x, object v) { x.Sonido = (string)v != ""; if (x.Sonido) x.Tono = (string)v; }, delegate(object v) { if ((string)v != "") Aviso.Sonar((string)v); });

            Titulo(Txt.T("Juegos"));
            raiz.Children.Add(new TextBlock { Text = Txt.T("No tienes que hacer nada: abre tu juego y OpenClips empieza a grabar solo. Si con alguno no pasa, agrégalo aquí una vez y ya lo va a reconocer siempre."), Foreground = Gris(), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 6) });
            var lista = new StackPanel();
            var abiertos = new Button { Content = Txt.T("Elegir de los abiertos") };
            abiertos.Click += delegate
            {
                var m = new ContextMenu { PlacementTarget = abiertos, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom };
                foreach (var k in Abiertos())
                {
                    string exe = k.Key, n = k.Value; var i = new MenuItem { Header = n.Replace("_", "__"), ToolTip = exe };
                    i.Click += delegate { Agregar(exe, n); Juegos(lista); }; m.Items.Add(i);
                }
                if (m.Items.Count == 0) m.Items.Add(new MenuItem { Header = Txt.T("No veo ninguno. Abre tu juego y vuelve a intentar"), IsEnabled = false });
                m.IsOpen = true;
            };
            var buscar = new Button { Content = Txt.T("Buscar en la PC"), Margin = new Thickness(8, 0, 0, 0) };
            buscar.Click += delegate
            {
                var d = new OpenFileDialog { Filter = Txt.T("Programas") + " (*.exe)|*.exe", Title = Txt.T("Elige el archivo .exe del juego (no el de Steam, Epic u otro launcher)") };
                if (d.ShowDialog(w) == true) { Agregar(d.FileName, Nombres.DeTienda(d.FileName) ?? Nombres.DePrograma(d.FileName, "")); Juegos(lista); }
            };
            var botones = new StackPanel { Orientation = Orientation.Horizontal }; botones.Children.Add(abiertos); botones.Children.Add(buscar);
            Fila(Txt.T("Agregar un juego"), Txt.T("Lo más fácil: ábrelo primero y elígelo de la lista"), botones);
            raiz.Children.Add(lista); Juegos(lista);

            Titulo(Txt.T("Consola"));
            var consola = new Button { Content = Consola.Instalada != null ? Txt.T("Abrir OpenCapture") : Txt.T("Descargar OpenCapture"), HorizontalAlignment = HorizontalAlignment.Right };
            consola.Click += delegate { Consola.Abrir(); };
            Fila(Txt.T("¿Juegas en consola? Usa OpenCapture"), Txt.T("Ves tu consola en la PC con una capturadora y OpenClips guarda los clips"), consola);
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
            if (c.Juegos.Count == 0) { p.Children.Add(new TextBlock { Text = Txt.T("Todavía no hay juegos. Van a ir apareciendo conforme los abras."), Foreground = Gris(), Margin = new Thickness(0, 8, 0, 0) }); return; }
            foreach (var j0 in c.Juegos)
            {
                var j = j0;
                var g = new Grid { Margin = new Thickness(0, 8, 0, 0), ToolTip = !Consola.EsClave(j.Exe) ? j.Exe : Consola.Preajuste(j.Exe) == "" ? Txt.T("OpenCapture, sin preajuste") : Txt.T("Preajuste de OpenCapture: {0}", Consola.Preajuste(j.Exe)) };
                g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                var t = new TextBox { Text = j.Nombre, Opacity = j.Ignorar ? 0.45 : 1 };
                t.LostFocus += delegate
                {
                    string n = Nombres.Limpio(t.Text); if (n.Length == 0) n = j.Nombre; t.Text = n;
                    if (n != j.Nombre) { j.Nombre = n; Poner(delegate(Config x) { var y = x.Buscar(j.Exe); if (y != null) y.Nombre = n; }); }
                };
                t.KeyDown += delegate(object s, KeyEventArgs e) { if (e.Key == Key.Enter) Keyboard.ClearFocus(); };
                var a = new Button { Content = j.Ignorar ? Txt.T("No se graba") : Txt.T("Se graba"), Width = 110, Margin = new Thickness(8, 0, 0, 0) };
                a.Click += delegate { Poner(delegate(Config x) { var y = x.Buscar(j.Exe); if (y != null) y.Ignorar = !j.Ignorar; }); Juegos(p); };
                var q = new Button { Content = Txt.T("Quitar"), Margin = new Thickness(8, 0, 0, 0) };
                q.Click += delegate { Poner(delegate(Config x) { x.Juegos.RemoveAll(delegate(Juego y) { return y.Exe == j.Exe; }); }); Juegos(p); };
                Grid.SetColumn(a, 1); Grid.SetColumn(q, 2);
                g.Children.Add(t); g.Children.Add(a); g.Children.Add(q); p.Children.Add(g);
            }
            p.Children.Add(new TextBlock { Text = Txt.T("Puedes cambiarles el nombre: así se va a llamar su carpeta. Los clips que ya tienes se quedan donde están."), Foreground = Gris(), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 10, 0, 0) });
        }

        void Peso()
        {
            if (peso == null) return;
            int a = c.Alto == 0 ? (int)SystemParameters.PrimaryScreenHeight : c.Alto; int k = c.Kbps(a * 16 / 9, a);
            peso.Text = Txt.T("Con estos ajustes, un clip completo pesa unos {0} MB, o menos si hay poco movimiento.", (k + 768) / 8 * c.Segundos / 1000) + " " + Txt.T("Grabando de corrido, unos {0} GB por hora.", ((k + 768) / 8 * 3600 / 1000000.0).ToString("0"));
        }
        static Brush Gris() { return new SolidColorBrush(Color.FromRgb(140, 140, 140)); }
        static string Corta(string s) { return s.Length > 44 ? s.Substring(0, 12) + "..." + s.Substring(s.Length - 29) : s; }
        void Titulo(string s) { raiz.Children.Add(new TextBlock { Text = s, FontSize = 17, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 28, 0, 4) }); }

        TextBlock Fila(string t, string d, FrameworkElement e)
        {
            TextBlock det = null;
            var g = new Grid { MinHeight = 52 };
            g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var s = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 16, 0) };
            s.Children.Add(new TextBlock { Text = t, TextWrapping = TextWrapping.Wrap });
            if (d != null) s.Children.Add(det = new TextBlock { Text = d, FontSize = 12, Foreground = Gris(), TextWrapping = TextWrapping.Wrap });
            e.VerticalAlignment = VerticalAlignment.Center; Grid.SetColumn(e, 1);
            g.Children.Add(s); g.Children.Add(e);
            raiz.Children.Add(new Border { Child = g, BorderBrush = new SolidColorBrush(Color.FromRgb(28, 28, 28)), BorderThickness = new Thickness(0, 0, 0, 1) });
            return det;
        }
        void Segmentos(string t, string d, object valor, object[] op, Action<Config, object> f, Action<object> oir = null)
        {
            var p = new StackPanel { Orientation = Orientation.Horizontal };
            for (int i = 0; i < op.Length; i += 2)
            {
                object v = op[i];
                var r = new RadioButton { Content = op[i + 1], GroupName = t, Style = (Style)w.FindResource("Seg"), IsChecked = v.Equals(valor) };
                bool recien = false;
                r.Checked += delegate { recien = true; if (oir != null) oir(v); Poner(delegate(Config x) { f(x, v); }); };
                r.Click += delegate { if (!recien && oir != null) oir(v); recien = false; }; // repetir el que ya esta elegido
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
            var normal = new Button { Content = Txt.T("Original"), ToolTip = Txt.T("Dejarlo como estaba (100 %)"), Padding = new Thickness(0), Margin = new Thickness(10, 0, 0, 0) };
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
        void Atajo(string t, string valor, Action<Config, string> f, string d = null)
        {
            var b = new Button { Content = valor, MinWidth = 120, HorizontalAlignment = HorizontalAlignment.Right }; bool espera = false;
            b.Click += delegate { espera = true; b.Content = Txt.T("Presiona la tecla..."); };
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
                if (m == ModifierKeys.None && !f1) { b.Content = Txt.T("Combínala con Alt, Ctrl o Shift"); return; }
                string n = ((m & ModifierKeys.Control) != 0 ? "Ctrl+" : "") + ((m & ModifierKeys.Alt) != 0 ? "Alt+" : "") + ((m & ModifierKeys.Shift) != 0 ? "Shift+" : "")
                    + (System.Windows.Forms.Keys)KeyInterop.VirtualKeyFromKey(k);
                espera = false; valor = n; b.Content = n; Poner(delegate(Config x) { f(x, n); });
            };
            Fila(t, d, b);
        }
    }
}
