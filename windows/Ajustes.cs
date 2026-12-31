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
    // Settings window. Each change is saved right away and the tray picks it up within a second.
    public partial class Ajustes
    {
        Window w; StackPanel raiz, donde, nav; ScrollViewer rollo; Action vaciar; Config c = Config.Cargar(); TextBlock peso, pistas; Nueva nueva; string estado = "", enVersion = ""; Border banda; TextBlock version; Button revisa;
        const string Arranque = @"Software\Microsoft\Windows\CurrentVersion\Run";

        public static void Abrir()
        {
            var a = new Ajustes(); var app = new Application();
            using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("Ajustes.xaml")) a.w = (Window)XamlReader.Load(s);
            a.raiz = (StackPanel)a.w.FindName("Raiz");
            a.nav = (StackPanel)a.w.FindName("Nav"); a.rollo = (ScrollViewer)a.w.FindName("Rollo"); a.banda = (Border)a.w.FindName("Banda");
            a.w.Closing += delegate { Keyboard.ClearFocus(); a.Vaciar(); a.Medir(false); };
            a.w.Icon = Imagen(64, true);
            System.Threading.ThreadPool.QueueUserWorkItem(delegate { try { Captura.Codecs(); } catch (Exception e) { Registro.Log(e.ToString()); } }); // ready by the time Video is opened
            a.Vestir(); a.Construir(); a.Vigilar(); if (a.c.BuscarNuevas) a.BuscarNueva(false);
            a.w.SourceInitialized += delegate { a.BarraDeTitulo(); };
            app.Run(a.w);
        }
        static BitmapSource Imagen(int n, bool fondo, System.Drawing.Color? tinta = null)
        {
            using (var b = Icono.Dibujar(n, tinta ?? System.Drawing.Color.White, fondo ? System.Drawing.Color.Black : (System.Drawing.Color?)null, true, false))
            using (var m = new MemoryStream())
            { b.Save(m, System.Drawing.Imaging.ImageFormat.Png); m.Position = 0; return BitmapFrame.Create(m, BitmapCreateOptions.None, BitmapCacheOption.OnLoad); }
        }
        ContextMenu Menu(Button b)
        {
            return new ContextMenu { PlacementTarget = b, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom, MaxHeight = 460, Style = (Style)w.FindResource(typeof(ContextMenu)), ItemContainerStyle = (Style)w.FindResource(typeof(MenuItem)) };
        }
        // Saves right now the volumes that were still moving.
        void Vaciar() { Guardar(); var v = vaciar; vaciar = null; if (v != null) v(); }
        void Poner(Action<Config> f) { c = Config.Editar(f); Peso(); Orden(); }

        void Orden()
        {
            if (pistas == null) return;
            var l = new List<string>();
            if (c.Pistas != "separadas") l.Add(Txt.T("todo junto"));
            var act = c.Canales.FindAll(delegate(Canal k) { return k.Activo; }); bool junto = act.Exists(delegate(Canal k) { return k.Mezcla; });
            if (c.Pistas != "mezcla") foreach (var k in act) l.Add(k.Titulo());
            if (act.Count == 0) { pistas.Text = Txt.T("Apagaste todos los canales: tus clips van a salir mudos."); return; }
            if (!junto && c.Pistas == "mezcla") { pistas.Text = Txt.T("Ningún sonido entra en la mezcla: tus clips van a salir mudos."); return; }
            if (!junto && c.Pistas == "ambas") l.RemoveAt(0);
            if (l.Count == 1) { pistas.Text = c.Pistas == "separadas" ? Txt.T("El clip trae un solo audio: {0}.", l[0]) : Txt.T("El clip trae un solo audio, con todo junto."); return; }
            string s = ""; for (int i = 0; i < l.Count; i++) s += (i > 0 ? ", " : "") + (i + 1) + ". " + l[i];
            pistas.Text = Txt.T("En tu editor vas a ver estas pistas: {0}.", s) + " " + (c.Pistas == "separadas" ? Txt.T("Si solo abres el clip para verlo, normalmente se oye nada más la primera.") : Txt.T("Si solo abres el clip para verlo, se oye todo junto."));
        }

        void Version() { if (version == null) return; version.Text = enVersion; version.Visibility = enVersion == "" ? Visibility.Collapsed : Visibility.Visible; }

        void BuscarNueva(bool decir)
        {
            if (revisa != null) revisa.IsEnabled = false; if (decir) { enVersion = Txt.T("Buscando..."); Version(); }
            System.Threading.ThreadPool.QueueUserWorkItem(delegate
            {
                Nueva n = null; bool bien = true;
                try { n = Actualizador.Buscar(); } catch (Exception e) { bien = false; Registro.Log("Buscar version: " + e.Message); }
                w.Dispatcher.BeginInvoke((Action)delegate
                {
                    if (revisa != null) revisa.IsEnabled = true; if (bien) nueva = n;
                    enVersion = !bien ? (decir ? Txt.T("No se pudo revisar. Checa tu internet") : "") : n != null ? Txt.T("Ya salió la {0}", n.Version) : Txt.T("Tienes la más nueva");
                    Version(); Banda(); 
                });
            });
        }

        // Top strip with the button. The tray does the work and reports its status.
        void Banda()
        {
            banda.Visibility = nueva == null ? Visibility.Collapsed : Visibility.Visible; if (nueva == null) return;
            bool va = estado == "pedida" || estado == "descargando" || estado == "juego";
            var g = new Grid(); g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var s = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 16, 0) };
            s.Children.Add(new TextBlock { Text = Txt.T("Hay una versión nueva de OpenClips"), TextWrapping = TextWrapping.Wrap });
            s.Children.Add(new TextBlock { FontSize = 12, Foreground = Gris(), TextWrapping = TextWrapping.Wrap, Text =
                estado == "juego" ? Txt.T("Se actualiza cuando cierres el juego") : va ? Txt.T("Se va a cerrar y abrir solo") : estado == "firma" ? Txt.T("Actualización bloqueada") + ". " + Txt.T("No trae la firma de OpenClips. No se instaló nada") : estado == "error" ? Txt.T("No se pudo actualizar") + ". " + Txt.T("Sigues con la versión que ya tenías")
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

        void Rehacer() { Construir(); }

        // ---- Sections: only one is on screen at a time ----
        string seccion = "clips", abierto = ""; // open channel
        void Construir()
        {
            nav.Children.Clear();
            var cab = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(8, 0, 0, 20) };
            cab.Children.Add(logo = new Image { Source = Logo(), Width = 26, Height = 26, Margin = new Thickness(0, 0, 10, 0) });
            var tit = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            tit.Children.Add(new TextBlock { Text = "OpenClips", FontSize = 18, FontWeight = FontWeights.SemiBold });
            tit.Children.Add(new TextBlock { Text = Txt.T("Versión {0}", Actualizador.Numero), FontSize = 12, Foreground = Gris() });
            cab.Children.Add(tit);
            nav.Children.Add(cab);
            var s = new[] { "clips", "Clips", "video", Txt.T("Video"), "audio", "Audio", "juegos", Txt.T("Juegos"), "apariencia", Txt.T("Apariencia"), "general", Txt.T("General") };
            for (int i = 0; i < s.Length; i += 2)
            {
                string id = s[i];
                var r = new RadioButton { Content = s[i + 1], GroupName = "nav", Style = (Style)w.FindResource("Nav"), IsChecked = id == seccion };
                r.Checked += delegate { Keyboard.ClearFocus(); seccion = id; abierto = mensaje = ""; Ver(); rollo.ScrollToTop(); }; nav.Children.Add(r);
            }
            Banda(); Ver();
        }
        void Ver()
        {
            Vaciar(); Medir(seccion == "audio"); raiz.Children.Clear(); donde = raiz; peso = pistas = version = sinLugar = null; revisa = null;
            if (seccion == "clips") { Titulo("Clips"); Clips(); }
            else if (seccion == "video") { Titulo(Txt.T("Video")); Video(); }
            else if (seccion == "audio") { Titulo("Audio"); Audio(); }
            else if (seccion == "juegos") { Titulo(Txt.T("Juegos")); Juegos(); }
            else if (seccion == "apariencia") { Titulo(Txt.T("Apariencia")); Apariencia(); }
            else { Titulo(Txt.T("General")); General(); }
        }

        void Clips()
        {
            TextBlock espacio = null;
            Action libre = delegate
            {
                long l = Disco.Libre(c.Carpeta); bool mal = l < Disco.Reserva; espacio.Foreground = mal ? Tinta("Texto") : Gris();
                espacio.Text = l < 0 ? Txt.T("Ese disco no está conectado. Mientras, tus clips se guardan en {0}", new Config().Carpeta) : Txt.T("Adentro se crea una carpeta para cada juego") + ". " + Txt.T(mal ? "Solo quedan {0} GB libres" : "Quedan {0} GB libres", Disco.Gb(l));
            };
            var carpeta = new Button { Content = Corta(c.Carpeta), ToolTip = c.Carpeta, HorizontalAlignment = HorizontalAlignment.Right };
            carpeta.Click += delegate
            {
                using (var d = new System.Windows.Forms.FolderBrowserDialog { SelectedPath = c.Carpeta, Description = Txt.T("¿Dónde quieres guardar tus clips?") })
                    if (d.ShowDialog() == System.Windows.Forms.DialogResult.OK) { Poner(delegate(Config x) { x.Carpeta = d.SelectedPath; }); carpeta.Content = Corta(c.Carpeta); carpeta.ToolTip = c.Carpeta; libre(); }
            };
            espacio = Fila(Txt.T("Dónde se guardan"), " ", carpeta); libre();
            var hoy = DateTime.Now; string dia = Clip.Dia(hoy) + "\\" + Clip.Hora(hoy) + " clip";
            Interruptor(Txt.T("Separar por día"), Txt.T("Dentro de cada juego, una carpeta por día: {0}", dia), c.PorDia, delegate(bool v) { Poner(delegate(Config x) { x.PorDia = v; }); });
            Segmentos(Txt.T("Duración del búfer"), Txt.T("Cuánto se guarda de lo que acaba de pasar"), c.Segundos, new object[] { 15, "15 s", 30, "30 s", 60, "1 min", 90, "1 min 30 s", 120, "2 min" }, delegate(Config x, object v) { x.Segundos = (int)v; });
            Atajo(Txt.T("Tecla para guardar un clip"), c.TeclaClip, delegate(Config x, string s) { x.TeclaClip = s; });
            Atajo(Txt.T("Tecla para tomar una foto"), c.TeclaFoto, delegate(Config x, string s) { x.TeclaFoto = s; }, Txt.T("Una imagen del juego, junto a sus clips"));
            Atajo(Txt.T("Tecla para grabar de corrido"), c.TeclaGrabar, delegate(Config x, string s) { x.TeclaGrabar = s; }, Txt.T("Una vez para empezar y otra para detener"));
            Interruptor(Txt.T("Grabar también sin juego"), Txt.T("Para sacar clips de tu escritorio cuando no estás jugando. La gráfica trabaja todo el tiempo"), c.Escritorio, delegate(bool v) { Poner(delegate(Config x) { x.Escritorio = v; }); });
        }

        void Video()
        {
            Segmentos(Txt.T("Resolución"), null, c.Alto, new object[] { 1080, "1080p", 1440, "2K", 0, Txt.T("Igual que el juego") }, delegate(Config x, object v) { x.Alto = (int)v; });
            Segmentos(Txt.T("Cuadros por segundo (FPS)"), Txt.T("60 se ve fluido. 120 es para hacer cámara lenta, pero el clip pesa más"), c.Fps, new object[] { 30, "30", 60, "60", 120, "120" }, delegate(Config x, object v) { x.Fps = (int)v; });
            Codificador();
            Bitrate();
            Interruptor(Txt.T("Grabar toda la pantalla mientras juegas"), Txt.T("Si te sales con Alt+Tab, también graba el escritorio. Úsalo si un juego te sale en negro"), c.Fuente == "monitor", delegate(bool v) { Poner(delegate(Config x) { x.Fuente = v ? "monitor" : "juego"; }); });
            peso = new TextBlock { Foreground = Gris(), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 10, 0, 0) }; raiz.Children.Add(peso); Peso();
        }

        // Who records and in which format, in a single list. What this PC doesn't have is shown too, but can't be chosen.
        void Codificador()
        {
            var hay = Captura.Codecs(); var l = new ComboBox { Width = 330, MaxDropDownHeight = 420, HorizontalAlignment = HorizontalAlignment.Right }; TextBlock det = null;
            string auto = Captura.Elegida(new Config { GraficaMedida = c.GraficaMedida });
            var op = new[] { "auto", Txt.T("Automático"), "nvidia", "NVIDIA NVENC", "amd", "AMD AMF", "intel", "Intel Quick Sync", "cpu", Txt.T("Procesador") };
            for (int i = 0; i < op.Length; i += 2)
                foreach (string f in new[] { "h264", "hevc" })
                {
                    bool si = hay.Contains((op[i] == "auto" ? auto : op[i]) + " " + f);
                    var x = new ComboBoxItem { Tag = op[i] + " " + f, IsEnabled = si, Content = op[i + 1] + ", " + (f == "hevc" ? "HEVC (H.265)" : "H.264") + (si ? "" : " (" + Txt.T("no disponible") + ")") };
                    l.Items.Add(x); if (op[i] == c.Grafica && f == c.Formato) l.SelectedItem = x;
                }
            if (l.SelectedItem == null) l.SelectedIndex = 0;
            Action di = delegate
            {
                string a = auto == "cpu" ? Txt.T("tu procesador") : Bandeja.Nom(auto);
                string s = hay.Count == 2 ? Txt.T("No se pudo usar tu gráfica, así que graba el procesador y el juego puede ir más lento. Actualiza los controladores de tu gráfica")
                    : c.Grafica == "cpu" ? Txt.T("El procesador también corre tu juego, así que puede ir más lento. Mejor usa tu gráfica si puedes")
                    : c.Grafica == "auto" ? c.GraficaMedida != "" ? Txt.T("En tu última prueba, el juego corrió mejor grabando con {0}. Automático usa esa", a) : Txt.T("Automático usa {0}", a)
                    : Txt.T("Si el juego va más lento al grabar, prueba con otro");
                det.Text = s + ". " + (c.Formato == "hevc" ? Txt.T("HEVC pesa menos, pero algunos programas no lo abren") : Txt.T("H.264 se abre en cualquier lado"));
            };
            det = Fila(Txt.T("Codificador"), " ", l); di();
            l.SelectionChanged += delegate { var t = ((string)((ComboBoxItem)l.SelectedItem).Tag).Split(' '); Poner(delegate(Config x) { x.Grafica = t[0]; x.Formato = t[1]; }); di(); };
        }

        void Audio()
        {
            raiz.Children.Add(new TextBlock { Text = Txt.T("Cada canal es un sonido de tus clips. Puedes cambiarles el nombre, el volumen y de dónde sale su sonido."), Foreground = Gris(), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 6) });
            sinNivel = new TextBlock { Text = Txt.T("Abre un juego para ver aquí qué tan fuerte llega cada canal."), FontSize = 12, Foreground = Gris(), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 4), Visibility = Visibility.Collapsed }; raiz.Children.Add(sinNivel);
            barras.Clear(); foreach (var k in c.Canales) Canal(k);
            var agregar = new Button { Content = Txt.T("Agregar canal"), IsEnabled = c.Canales.Count < Config.MaxCanales };
            if (!agregar.IsEnabled) { agregar.Opacity = 0.45; agregar.ToolTip = Txt.T("Ya tienes los {0} que caben", Config.MaxCanales); ToolTipService.SetShowOnDisabled(agregar, true); }
            agregar.Click += delegate
            {
                Fuentes(agregar, null, delegate(Canal n)
                {
                    n.Id = Guid.NewGuid().ToString("N").Substring(0, 8); abierto = n.Id;
                    Poner(delegate(Config x) { if (x.Canales.Count < Config.MaxCanales) x.Canales.Add(n); }); Ver();
                });
            };
            var normal = new Button { Content = Txt.T("Restablecer todo"), Margin = new Thickness(8, 0, 0, 0) }; bool seguro = false;
            normal.Click += delegate
            {
                if (!seguro) { seguro = true; normal.Content = Txt.T("¿Seguro? Se quitan tus cambios"); return; }
                Vaciar(); abierto = ""; Poner(delegate(Config x) { x.Canales.Clear(); foreach (string id in OpenClips.Canal.Fijos) x.Canales.Add(new Canal { Id = id, Tipo = id }); }); Ver();
            };
            normal.LostKeyboardFocus += delegate { if (seguro) { seguro = false; normal.Content = Txt.T("Restablecer todo"); } };
            var bs = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 10, 0, 12) }; bs.Children.Add(agregar); bs.Children.Add(normal); raiz.Children.Add(bs);
            Segmentos(Txt.T("Cómo se guarda el audio"), Txt.T("Junto para compartir, separado para editar"), c.Pistas, new object[] { "mezcla", Txt.T("Junto"), "separadas", Txt.T("Separado"), "ambas", Txt.T("Los dos") }, delegate(Config x, object v) { x.Pistas = (string)v; });
            pistas = new TextBlock { Foreground = Gris(), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 10, 0, 0) }; raiz.Children.Add(pistas); Orden();
            Atajo(Txt.T("Tecla para silenciar el micrófono"), c.TeclaMic, delegate(Config x, string s) { x.TeclaMic = s; });
        }

        void General()
        {
            Segmentos(Txt.T("Idioma"), null, c.Idioma, new object[] { "auto", Txt.T("El de Windows"), "es", "Español", "en", "English", "fr", "Français" }, delegate(Config x, object v) { x.Idioma = (string)v; w.Dispatcher.BeginInvoke((Action)Rehacer); });
#if !PRUEBA // The test copy never starts with Windows, and must not touch the entry of the real app
            bool auto; using (var k = Registry.CurrentUser.OpenSubKey(Arranque)) auto = k != null && k.GetValue("OpenClips") != null;
            Interruptor(Txt.T("Abrir al prender la PC"), auto, delegate(bool v)
            {
                using (var k = Registry.CurrentUser.CreateSubKey(Arranque))
                    if (v) k.SetValue("OpenClips", "\"" + Assembly.GetExecutingAssembly().Location + "\""); else k.DeleteValue("OpenClips", false);
            });
#endif
            Interruptor(Txt.T("Avisar cuando haya una versión nueva"), Txt.T("La busca en GitHub una vez al día. No manda tus datos ni tus clips"), c.BuscarNuevas, delegate(bool v) { Poner(delegate(Config x) { x.BuscarNuevas = v; }); });
            revisa = new Button { Content = Txt.T("Buscar ahora"), HorizontalAlignment = HorizontalAlignment.Right }; revisa.Click += delegate { BuscarNueva(true); };
            version = Fila(Txt.T("Versión {0}", Actualizador.Numero), " ", revisa); Version();
            Interruptor(Txt.T("Mostrar avisos"), Txt.T("El cuadrito que sale en la esquina. No se ve en tus clips. Si no te sale en un juego, ponlo en ventana sin bordes"), c.Avisos, delegate(bool v) { Poner(delegate(Config x) { x.Avisos = v; }); });
            Interruptor(Txt.T("Mostrar el tiempo de grabación"), Txt.T("Un contador en la esquina mientras grabas de corrido. No se ve en tus videos"), c.Contador, delegate(bool v) { Poner(delegate(Config x) { x.Contador = v; }); });
            Segmentos(Txt.T("Sonido al guardar un clip"), Txt.T("Haz clic en uno para escucharlo"), c.Sonido ? c.Tono : "", new object[] { "suave", Txt.T("Suave"), "gota", Txt.T("Gota"), "clic", Txt.T("Clic"), "", Txt.T("Ninguno") }, delegate(Config x, object v) { x.Sonido = (string)v != ""; if (x.Sonido) x.Tono = (string)v; }, delegate(object v) { if ((string)v != "") Aviso.Sonar((string)v); });
        }

        void Juegos()
        {
            raiz.Children.Add(new TextBlock { Text = Txt.T("No tienes que hacer nada: abre tu juego y OpenClips empieza a grabar solo. Si con alguno no pasa, agrégalo aquí una vez y ya lo va a reconocer siempre."), Foreground = Gris(), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 6) });
            var lista = new StackPanel();
            var abiertos = new Button { Content = Txt.T("Elegir de los abiertos") };
            abiertos.Click += delegate
            {
                var m = Menu(abiertos);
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
            var consola = new Button { Content = Consola.Instalada != null ? Txt.T("Abrir OpenCapture") : Txt.T("Descargar OpenCapture"), HorizontalAlignment = HorizontalAlignment.Right };
            consola.Click += delegate { Consola.Abrir(); };
            Fila(Txt.T("¿Juegas en consola? Usa OpenCapture"), Txt.T("Ves tu consola en la PC con una capturadora y OpenClips guarda los clips"), consola);
        }

        // ---- Levels ----
        class Barra { public Border Lleno; public TextBlock Bajo, Db; public double Max; public DateTime MaxEn; public bool Voz; public double Nivel; public DateTime Suena, Fuerte = DateTime.UtcNow; public double Oido; }
        readonly Dictionary<string, Barra> barras = new Dictionary<string, Barra>(); TextBlock sinNivel; Medidor.Lector lector;
        System.Windows.Threading.DispatcherTimer pulso; DateTime desde;
        // Green up to -12 dB, yellow when loud, and red from -3 dB, where it starts to distort.
        static Brush Colores()
        {
            var g = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0) };
            Color v = Color.FromRgb(62, 190, 92), a = Color.FromRgb(240, 196, 48), r = Color.FromRgb(232, 64, 56);
            foreach (var x in new[] { new GradientStop(v, 0), new GradientStop(v, 0.8), new GradientStop(a, 0.8), new GradientStop(a, 0.95), new GradientStop(r, 0.95), new GradientStop(r, 1) }) g.GradientStops.Add(x);
            return g;
        }
        void Medir(bool si)
        {
            if (si == (lector != null)) return;
            if (!si) { pulso.Stop(); lector.Dispose(); lector = null; return; }
            lector = new Medidor.Lector(); desde = DateTime.UtcNow;
            pulso = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(60) }; pulso.Tick += delegate { Pulso(); }; pulso.Start();
        }
        void Pulso()
        {
            if (lector == null) return;
            var n = lector.Leer(); DateTime t = DateTime.UtcNow;
            if (sinNivel != null) sinNivel.Visibility = n == null && (t - desde).TotalSeconds > 2.5 ? Visibility.Visible : Visibility.Collapsed;
            foreach (var x in barras)
            {
                double p = 0; bool hay = n != null && n.TryGetValue(x.Key, out p); var b = x.Value;
                // From -60 to 0 dB. It rises at once and falls slowly, to be readable.
                double v = p > 0.001 ? Math.Min(1, 1 + 20 * Math.Log10(p) / 60) : 0;
                b.Nivel = Math.Max(v, b.Nivel - 0.03); b.Lleno.Clip = new RectangleGeometry(new Rect(0, 0, b.Lleno.ActualWidth * b.Nivel, 10));
                // The number stays at the highest of the last second; changing at every step couldn't be read.
                if (p >= b.Max || (t - b.MaxEn).TotalSeconds > 1) { b.Max = p; b.MaxEn = t; }
                b.Db.Text = b.Max > 0.001 ? Math.Min(0, Math.Round(20 * Math.Log10(b.Max))).ToString("0").Replace("-", "\u2212") + " dB" : "";
                // Low: it has had sound for ten seconds and none of it has gone over -30 dB in the last thirty.
                if (p > 0.0316) b.Fuerte = t; if (p > 0.0002) b.Oido += 0.06; if (!hay) b.Fuerte = t;
                bool bajo = !b.Voz && hay && b.Oido > 10 && (t - b.Fuerte).TotalSeconds > 30; if (!bajo && (t - b.Fuerte).TotalSeconds < 1) b.Oido = 0;
                b.Bajo.Visibility = bajo ? Visibility.Visible : Visibility.Collapsed;
            }
        }

        // ---- Channels ----
        void Cambia(string id, Action<Canal> f) { Poner(delegate(Config x) { var y = x.De(id); if (y != null) f(y); }); }

        static string Origen(Canal k)
        {
            if (k.Tipo == "mic") return k.Fuente == "" ? Txt.T("El micrófono que use Windows") : Microfonos.Nombre(k.Fuente) ?? Txt.T("No está conectado, se usa el de Windows");
            if (k.Tipo == "juego") return Txt.T("El juego que tengas abierto");
            if (k.Tipo == "voz") return Txt.T("Tus amigos en Discord");
            if (k.Tipo == "escritorio") return Txt.T("Todo lo que suena en la PC");
            if (k.Tipo == "programa") return k.Origen != "" ? k.Origen : k.Fuente;
            return k.Origen + (Microfonos.Conectado(k.Fuente, k.Origen) == "" ? ". " + Txt.T("No está conectado") : "");
        }
        // What this channel repeats from the others, if anything.
        static string Repite(Canal k)
        {
            if (k.Tipo == "escritorio") return Txt.T("Repite el juego, Discord y tus otros canales.");
            return !k.EsFijo() && k.Tipo == "dispositivo" && Microfonos.EsSalida(k.Fuente) ? Txt.T("Si por aquí también suenan el juego o Discord, se repiten.") : "";
        }

        // One line per channel; "Editar" opens the rest below it.
        void Canal(Canal k)
        {
            string id = k.Id; bool abre = abierto == id;
            var s = new StackPanel(); var caja = new Border { Child = s, CornerRadius = new CornerRadius(8), Background = Tinta("Tarjeta"), BorderThickness = new Thickness(1), BorderBrush = Tinta(abre ? "OrillaAbierta" : "OrillaTarjeta"), Padding = new Thickness(14, 10, 10, 10), Margin = new Thickness(0, 8, 0, 0) };
            var g = new Grid(); for (int i = 0; i < 4; i++) g.ColumnDefinitions.Add(new ColumnDefinition { Width = i == 1 ? new GridLength(1, GridUnitType.Star) : GridLength.Auto });
            var si = new CheckBox { IsChecked = k.Activo, ToolTip = Txt.T("Grabar este canal"), VerticalAlignment = VerticalAlignment.Center }; System.Windows.Automation.AutomationProperties.SetName(si, k.Titulo());
            var t = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(14, 0, 14, 0) };
            var nom = new TextBlock { Text = k.Titulo(), TextTrimming = TextTrimming.CharacterEllipsis };
            var de = new TextBlock { Text = Origen(k), ToolTip = Origen(k), FontSize = 12, Foreground = Gris(), TextTrimming = TextTrimming.CharacterEllipsis };
            t.Children.Add(nom); t.Children.Add(de);
            var vol = Deslizador(k.Titulo(), 130, k.Volumen, delegate(Config x, int v) { var y = x.De(id); if (y != null) y.Volumen = v; });
            var ed = new Button { Content = abre ? Txt.T("Cerrar") : Txt.T("Editar"), MinWidth = 78, Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            ed.Click += delegate { Keyboard.ClearFocus(); abierto = abre ? "" : id; Ver(); };
            Action pinta = delegate { t.Opacity = vol.Opacity = si.IsChecked == true ? 1 : 0.45; }; pinta();
            si.Checked += delegate { Cambia(id, delegate(Canal y) { y.Activo = true; }); pinta(); }; si.Unchecked += delegate { Cambia(id, delegate(Canal y) { y.Activo = false; }); pinta(); };
            Grid.SetColumn(t, 1); Grid.SetColumn(vol, 2); Grid.SetColumn(ed, 3); g.Children.Add(si); g.Children.Add(t); g.Children.Add(vol); g.Children.Add(ed); s.Children.Add(g);

            string rep = Repite(k); var aviso = new TextBlock { FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0) };
            Action<bool> avisar = delegate(bool m) { aviso.Text = rep + (m ? " " + Txt.T("Como está en la mezcla, se pueden oír doble.") : ""); aviso.Foreground = m ? Tinta("Texto") : Gris(); aviso.Visibility = rep != "" && (m || abre) ? Visibility.Visible : Visibility.Collapsed; };
            avisar(k.Mezcla);
            var lleno = new Border { Background = Colores(), CornerRadius = new CornerRadius(2), Clip = new RectangleGeometry() };
            var fila = new DockPanel { Margin = new Thickness(0, 7, 4, 0), Height = 16 }; var db = new TextBlock { Width = 50, FontSize = 12, Foreground = Gris(), TextAlignment = TextAlignment.Right, VerticalAlignment = VerticalAlignment.Center }; DockPanel.SetDock(db, Dock.Right); fila.Children.Add(db); s.Children.Add(fila);
            fila.Children.Add(new Border { Child = lleno, Height = 5, VerticalAlignment = VerticalAlignment.Center, CornerRadius = new CornerRadius(2), Background = Tinta("Medidor"), ToolTip = Txt.T("Qué tan fuerte llega el sonido") });
            var bajo = new TextBlock { Text = Txt.T("Llega muy bajo. Súbele en el programa o en el mezclador de volumen de Windows"), FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 7, 0, 0), Visibility = Visibility.Collapsed }; s.Children.Add(bajo);
            barras[id] = new Barra { Lleno = lleno, Bajo = bajo, Db = db, Voz = k.Tipo == "mic" || k.Tipo == "dispositivo" && !Microfonos.EsSalida(k.Fuente) };
            s.Children.Add(aviso); raiz.Children.Add(caja);
            if (!abre) return;

            var det = new StackPanel { Margin = new Thickness(0, 8, 4, 0) }; s.Children.Add(det); donde = det;
            var n = new TextBox { Text = k.Titulo(), Width = 250, MaxLength = 30 };
            n.LostKeyboardFocus += delegate
            {
                string v = Nombres.Limpio(n.Text), antes = k.Titulo(); if (v == antes) { n.Text = v; return; }
                k.Nombre = v; k.Nombre = v == "" && !k.EsFijo() ? antes : v; n.Text = nom.Text = k.Titulo(); v = k.Nombre;
                Cambia(id, delegate(Canal y) { y.Nombre = v; });
            };
            n.KeyDown += delegate(object o, KeyEventArgs a) { if (a.Key == Key.Enter) Keyboard.ClearFocus(); };
            Fila(Txt.T("Nombre"), Txt.T("Así se va a llamar su pista"), n);
            var f = new Button { Content = new TextBlock { Text = Origen(k), TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 220 }, Width = 250 };
            f.Click += delegate
            {
                Fuentes(f, k, delegate(Canal q)
                {
                    bool mez = k.Mezcla && (k.EsFijo() || q.Mezcla || k.Tipo == q.Tipo && k.Fuente == q.Fuente);
                    // The name follows the source unless the user wrote one.
                    Cambia(id, delegate(Canal y) { if (!y.EsFijo() && y.Nombre == Corto(y.Origen != "" ? y.Origen : Txt.T("Escritorio"))) y.Nombre = q.Nombre; y.Tipo = q.Tipo; y.Fuente = q.Fuente; y.Origen = q.Origen; y.Mezcla = mez; }); Ver();
                });
            };
            Fila(Txt.T("De dónde sale el sonido"), null, f);
            Interruptor(Txt.T("Incluir en la mezcla"), Txt.T("Apagado, solo queda en su propia pista"), k.Mezcla, delegate(bool v) { k.Mezcla = v; Cambia(id, delegate(Canal y) { y.Mezcla = v; }); avisar(v); });
            var q0 = new Button { Content = k.EsFijo() ? Txt.T("Restablecer este canal") : Txt.T("Quitar canal"), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 12, 0, 2) };
            q0.Click += delegate
            {
                Keyboard.ClearFocus(); Vaciar();
                Poner(delegate(Config x) { int i = x.Canales.FindIndex(delegate(Canal y) { return y.Id == id; }); if (i < 0) return; if (k.EsFijo()) x.Canales[i] = new Canal { Id = id, Tipo = id }; else x.Canales.RemoveAt(i); });
                if (!k.EsFijo()) abierto = ""; Ver();
            };
            det.Children.Add(q0); donde = raiz;
        }

        // Everything a channel can record: what OpenClips picks by itself, the whole desktop, programs and audio devices.
        void Fuentes(Button b, Canal de, Action<Canal> f)
        {
            var m = Menu(b);
            Action<string> grupo = delegate(string t) { m.Items.Add(new MenuItem { Header = t, IsEnabled = false, FontSize = 12, Margin = new Thickness(0, 6, 0, 0) }); };
            Action<string, Canal> op = delegate(string t, Canal k)
            {
                bool es = de != null && de.Tipo == k.Tipo && de.Fuente == k.Fuente;
                if (!es && c.Canales.Exists(delegate(Canal y) { return (de == null || y.Id != de.Id) && y.Tipo == k.Tipo && y.Fuente == k.Fuente; })) return;
                var i = new MenuItem { Header = t.Replace("_", "__"), IsChecked = es }; i.Click += delegate { if (!es) f(k); }; m.Items.Add(i);
            };
            string id = de != null ? de.Id : ""; var ent = Microfonos.Lista(1);
            if (id == "juego" || id == "voz") op(Origen(new Canal { Id = id, Tipo = id }) + " (" + Txt.T("predeterminado") + ")", new Canal { Tipo = id });
            if (id == "mic")
            {
                op(Txt.T("El micrófono que use Windows") + " (" + Txt.T("predeterminado") + ")", new Canal { Tipo = "mic" });
                foreach (var k in ent) op(k.Value, new Canal { Tipo = "mic", Fuente = k.Key, Origen = k.Value });
            }
            op(Txt.T("Escritorio, todo lo que suena"), new Canal { Tipo = "escritorio", Nombre = Txt.T("Escritorio"), Mezcla = false });
            var progs = ConSonido(id == "voz"); if (progs.Count > 0) grupo(Txt.T("Programas abiertos"));
            foreach (var k in progs) op(k.Value, new Canal { Tipo = "programa", Fuente = k.Key, Origen = k.Value, Nombre = Corto(k.Value) });
            string win = Microfonos.SalidaDeWindows(); var sal = Microfonos.Lista(0); if (sal.Count > 0) grupo(Txt.T("Salidas de sonido"));
            // The Windows output carries the game and Discord too: out of the mix, like the desktop.
            foreach (var k in sal) op(k.Value, new Canal { Tipo = "dispositivo", Fuente = k.Key, Origen = k.Value, Nombre = Corto(k.Value), Mezcla = k.Key != win });
            if (id != "mic")
            {
                if (ent.Count > 0) grupo(Txt.T("Entradas de sonido"));
                foreach (var k in ent) op(k.Value, new Canal { Tipo = "dispositivo", Fuente = k.Key, Origen = k.Value, Nombre = Corto(k.Value) });
            }
            m.IsOpen = true;
        }
        // "SteelSeries Sonar - Media (SteelSeries Sonar Virtual Audio Device)" -> without the parentheses.
        static string Corto(string s)
        {
            int i = s.IndexOf(" ("); string n = Nombres.Limpio(i > 0 ? s.Substring(0, i) : s);
            return n.Length > 30 ? n.Substring(0, 30).Trim() : n.Length > 0 ? n : "Audio";
        }
        // Programs with sound or with a window: process name -> readable name. Browsers and music players are welcome here.
        SortedDictionary<string, string> ConSonido(bool conVoz)
        {
            var ids = new HashSet<uint>(Microfonos.ConSonido()); var r = new SortedDictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var p in System.Diagnostics.Process.GetProcesses())
                using (p)
                    try
                    {
                        if (p.MainWindowHandle == IntPtr.Zero && !ids.Contains((uint)p.Id)) continue;
                        string f = Nativo.RutaDe((uint)p.Id), n = Path.GetFileNameWithoutExtension(f ?? "");
                        if (n == "" || r.ContainsKey(n) || f.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.Windows) + "\\", StringComparison.OrdinalIgnoreCase)) continue;
                        if (n.Equals("OpenClips", StringComparison.OrdinalIgnoreCase) || !conVoz && c.De("voz").Tipo == "voz" && c.ProgramasDeVoz.Exists(delegate(string x) { return x.Equals(n, StringComparison.OrdinalIgnoreCase); })) continue;
                        string d = null; try { d = System.Diagnostics.FileVersionInfo.GetVersionInfo(f).FileDescription; } catch (Exception) { }
                        r[n] = string.IsNullOrWhiteSpace(d) ? n : d.Trim();
                    }
                    catch (InvalidOperationException) { } // it closed meanwhile
            return r;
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

        // Programs with a window that could be a game: exe -> name.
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
                t.LostKeyboardFocus += delegate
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

        // Slider and number for the video bitrate. "Automatic" follows the size, FPS and encoder.
        Action verBitrate;
        int KbpsDe(Config x) { int a = x.Alto == 0 ? (int)SystemParameters.PrimaryScreenHeight : x.Alto; return x.Kbps(a * 16 / 9, a); }
        void Bitrate()
        {
            var s = new Slider { Minimum = Config.MinMbps, Maximum = Config.MaxMbps, Width = 150, TickFrequency = 1, IsSnapToTickEnabled = true, SmallChange = 1, LargeChange = 10, VerticalAlignment = VerticalAlignment.Center };
            System.Windows.Automation.AutomationProperties.SetName(s, "Bitrate");
            var n = new TextBox { Width = 48, MaxLength = 3, TextAlignment = TextAlignment.Right, Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            System.Windows.Automation.AutomationProperties.SetName(n, "Mbps");
            var u = new TextBlock { Text = "Mbps", Foreground = Gris(), Margin = new Thickness(6, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center };
            var auto = new Button { Content = Txt.T("Automático"), VerticalAlignment = VerticalAlignment.Center };
            var p = new StackPanel { Orientation = Orientation.Horizontal }; p.Children.Add(s); p.Children.Add(n); p.Children.Add(u); p.Children.Add(auto);
            var det = Fila("Bitrate", " ", p); bool mio = false;
            // Each change restarts the encoder and empties the buffer: it is saved once the slider has been still for a moment.
            var espera = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(800) };
            Action guardar = delegate { espera.Stop(); int v = (int)s.Value; if (v != c.Mbps) Poner(delegate(Config x) { x.Mbps = v; }); };
            verBitrate = delegate
            {
                mio = true; if (!espera.IsEnabled) s.Value = Math.Round(KbpsDe(c) / 1000.0); n.Text = ((int)s.Value).ToString(); mio = false;
                auto.IsEnabled = espera.IsEnabled || c.Mbps > 0 || c.Calidad != "normal";
                var r = new Config { Alto = c.Alto, Fps = c.Fps, Formato = c.Formato };
                det.Text = Txt.T("Entre más alto, mejor se ve, pero pesa más") + ". " + Txt.T("Recomendado: {0}", Math.Round(KbpsDe(r) / 1000.0));
            };
            verBitrate();
            espera.Tick += delegate { if (Mouse.LeftButton != MouseButtonState.Pressed) guardar(); };
            s.ValueChanged += delegate { if (mio) return; n.Text = ((int)s.Value).ToString(); auto.IsEnabled = true; espera.Stop(); espera.Start(); };
            Action escrito = delegate { int v; if (int.TryParse(n.Text.Trim(), out v) && v != (int)s.Value) s.Value = Math.Max(Config.MinMbps, Math.Min(Config.MaxMbps, v)); n.Text = ((int)s.Value).ToString(); if (espera.IsEnabled) guardar(); };
            n.LostKeyboardFocus += delegate { escrito(); }; n.KeyDown += delegate(object o, KeyEventArgs e) { if (e.Key == Key.Enter) { escrito(); n.SelectAll(); } };
            vaciar += delegate { if (espera.IsEnabled) guardar(); };
            auto.Click += delegate { espera.Stop(); Poner(delegate(Config x) { x.Mbps = 0; x.Calidad = "normal"; }); };
        }
        void Peso()
        {
            if (peso == null) return;
            if (verBitrate != null) verBitrate();
            int k = KbpsDe(c);
            peso.Text = Txt.T("Con estos ajustes, un clip completo pesa unos {0} MB, o menos si hay poco movimiento.", (k + 768) / 8 * c.Segundos / 1000) + " " + Txt.T("Grabando de corrido, unos {0} GB por hora.", ((k + 768) / 8 * 3600 / 1000000.0).ToString("0"));
            if ((k + 768) / 8 * c.Segundos / 1000 > 1500) peso.Text += " " + Txt.T("El búfer ocupa en la memoria RAM lo mismo que un clip.");
        }
        static Brush Gris() { return Tinta("Gris"); }
        static string Corta(string s) { return s.Length > 44 ? s.Substring(0, 12) + "..." + s.Substring(s.Length - 29) : s; }
        void Titulo(string s) { raiz.Children.Add(new TextBlock { Text = s, FontSize = 20, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 8) }); }

        TextBlock Fila(string t, string d, FrameworkElement e)
        {
            TextBlock det = null;
            var g = new Grid { MinHeight = 52 };
            g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var s = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 7, 16, 7) };
            s.Children.Add(new TextBlock { Text = t, TextWrapping = TextWrapping.Wrap });
            if (d != null) s.Children.Add(det = new TextBlock { Text = d, FontSize = 12, Foreground = Gris(), TextWrapping = TextWrapping.Wrap });
            e.VerticalAlignment = VerticalAlignment.Center; Grid.SetColumn(e, 1);
            g.Children.Add(s); g.Children.Add(e);
            (donde ?? raiz).Children.Add(new Border { Child = g, BorderBrush = Tinta("Linea"), BorderThickness = new Thickness(0, 0, 0, 1) });
            return det;
        }
        void Segmentos(string t, string d, object valor, object[] op, Action<Config, object> f, Action<object> oir = null)
        { Opciones(t, d, valor, op, delegate(object v) { Poner(delegate(Config x) { f(x, v); }); }, oir); }
        void Opciones(string t, string d, object valor, object[] op, Action<object> f, Action<object> oir = null)
        {
            var p = new StackPanel { Orientation = Orientation.Horizontal };
            for (int i = 0; i < op.Length; i += 2)
            {
                object v = op[i];
                var r = new RadioButton { Content = op[i + 1], GroupName = t, Style = (Style)w.FindResource("Seg"), IsChecked = v.Equals(valor) };
                bool recien = false;
                r.Checked += delegate { recien = true; if (oir != null) oir(v); f(v); };
                r.Click += delegate { if (!recien && oir != null) oir(v); recien = false; }; // replay the one already selected
                p.Children.Add(r);
            }
            Fila(t, d, new Border { Child = p, Style = (Style)w.FindResource("Marco") });
        }
        // Volume slider; clicking the number returns it to 100 %.
        StackPanel Deslizador(string t, double ancho, int valor, Action<Config, int> f)
        {
            var s = new Slider { Minimum = 0, Maximum = 400, Value = valor, Width = ancho, TickFrequency = 5, IsSnapToTickEnabled = true, SmallChange = 5, LargeChange = 25, VerticalAlignment = VerticalAlignment.Center, ToolTip = Txt.T("Volumen") };
            System.Windows.Automation.AutomationProperties.SetName(s, Txt.T("Volumen") + " " + t);
            var n = new Button { Content = valor + "%", Width = 72, Margin = new Thickness(6, 0, 0, 0), Padding = new Thickness(0), ToolTip = Txt.T("Dejarlo como estaba (100 %)"), VerticalAlignment = VerticalAlignment.Center };
            var espera = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
            Action guardar = delegate { espera.Stop(); int v = (int)s.Value; Poner(delegate(Config x) { f(x, v); }); };
            espera.Tick += delegate { guardar(); };
            s.ValueChanged += delegate { n.Content = (int)s.Value + "%"; espera.Stop(); espera.Start(); };
            vaciar += delegate { if (espera.IsEnabled) guardar(); };
            n.Click += delegate { s.Value = 100; };
            var p = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center }; p.Children.Add(s); p.Children.Add(n); return p;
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
