using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace OpenClips
{
    // The change of theme, as in OpenRack: a picture of how the window was stays on top, and the new look shows through a circle that grows in it.
    public partial class Ajustes
    {
        Image previa;

        // "centro" is where the circle starts; without it, the picture just fades out.
        void Mudar(Action cambio, Func<Point> centro)
        {
            Quitar(previa); // if another change was still going, it ends at once
            Image i = null;
            if (w.IsVisible && w.WindowState != WindowState.Minimized && todo.ActualWidth >= 1 && SystemParameters.ClientAreaAnimation && !Medidor.Ocupada)
                try { i = Retrato(); } catch (Exception e) { Registro.Log("Animacion del tema: " + e.Message); }
            if (i == null) { cambio(); return; }
            previa = i; todo.Children.Add(i);
            try { cambio(); } catch { Quitar(i); throw; }
            // Once the new look is drawn below, so opening its pictures doesn't eat the start of the animation.
            w.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, (Action)delegate { if (previa == i) Animar(i, centro); });
        }
        void Animar(Image i, Func<Point> centro)
        {
            EventHandler fin = delegate { Quitar(i); };
            if (centro == null) { var f = Curva(1, 0, 0.28, new KeySpline(0.25, 0.1, 0.25, 1)); f.Completed += fin; i.BeginAnimation(UIElement.OpacityProperty, f); return; }
            Point p = centro(); double a = Math.Max(p.X, i.Width - p.X), h = Math.Max(p.Y, i.Height - p.Y), radio = Math.Sqrt(a * a + h * h) + 1; // up to the farthest corner
            var hueco = new EllipseGeometry(p, 0, 0); var g = new GeometryGroup { FillRule = FillRule.EvenOdd }; g.Children.Add(new RectangleGeometry(new Rect(0, 0, i.Width, i.Height))); g.Children.Add(hueco); i.Clip = g;
            var c = Curva(0, radio, 0.7, new KeySpline(0.6, 0, 0.2, 1)); c.Completed += fin;
            hueco.BeginAnimation(EllipseGeometry.RadiusXProperty, c); hueco.BeginAnimation(EllipseGeometry.RadiusYProperty, Curva(0, radio, 0.7, new KeySpline(0.6, 0, 0.2, 1)));
        }
        static DoubleAnimationUsingKeyFrames Curva(double de, double a, double seg, KeySpline k)
        {
            var r = new DoubleAnimationUsingKeyFrames { Duration = TimeSpan.FromSeconds(seg) };
            r.KeyFrames.Add(new DiscreteDoubleKeyFrame(de, KeyTime.FromPercent(0))); r.KeyFrames.Add(new SplineDoubleKeyFrame(a, KeyTime.FromPercent(1), k)); return r;
        }
        // The window as it looks now, pixel by pixel at the scale of Windows.
        Image Retrato()
        {
            var m = PresentationSource.FromVisual(w).CompositionTarget.TransformToDevice; double W = todo.ActualWidth, H = todo.ActualHeight;
            var r = new RenderTargetBitmap((int)Math.Round(W * m.M11), (int)Math.Round(H * m.M22), 96 * m.M11, 96 * m.M22, PixelFormats.Pbgra32);
            var f = new DrawingVisual(); using (var x = f.RenderOpen()) x.DrawRectangle(w.Background, null, new Rect(0, 0, W + 1, H + 1));
            var letras = new FrameworkElement[] { todo, raiz }; foreach (var x in letras) RenderOptions.SetClearTypeHint(x, ClearTypeHint.Enabled); // the same letters as on screen: in a picture they would be smoothed in gray
            try { r.Render(f); r.Render(todo); } finally { foreach (var x in letras) x.ClearValue(RenderOptions.ClearTypeHintProperty); } r.Freeze();
            var i = new Image { Source = r, Width = W, Height = H, Stretch = Stretch.Fill, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, IsHitTestVisible = false };
            RenderOptions.SetBitmapScalingMode(i, BitmapScalingMode.NearestNeighbor); return i;
        }
        void Quitar(Image i)
        {
            if (i == null || i != previa) return;
            previa = null; todo.Children.Remove(i); i.Clip = null; i.Source = null;
            // WPF only gives back the memory of a picture when it is collected, and here that could take minutes.
            w.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, (Action)delegate { if (previa == null) GC.Collect(); });
        }
    }
}
