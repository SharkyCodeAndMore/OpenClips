using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;

namespace OpenClips
{
    // Measures the game's FPS without recording and while recording with each graphics card.
    public static class Rendimiento
    {
        public class Res { public double Fps, Bajo; }

        static Process Codificar(IntPtr h, Config c, string g)
        {
            var p = Process.Start(Ffmpeg.Info(Captura.Argumentos(h, c, g, c.Fuente == "monitor", (long)((Nativo.Ahora() + Nativo.Corrido()) * 1e6)) + " -f null -"));
            p.BeginErrorReadLine();
            try { p.PriorityClass = ProcessPriorityClass.AboveNormal; } catch { }
            return p;
        }

        // Counts the frames the game delivers to Windows.
        public static Res Medir(IntPtr h, Config c, string g, int seg)
        {
            Process cod = g == null ? null : Codificar(h, c, g);
            try
            {
                Thread.Sleep(1500);
                if (cod != null && cod.HasExited) return null;
                var i = Ffmpeg.Info("-v error -filter_complex gfxcapture=hwnd=" + (ulong)h.ToInt64() + ":max_framerate=1000:width=64:height=36 -t " + seg
                    + " -fps_mode passthrough -enc_time_base 1/100000 -c:v wrapped_avframe -f framecrc -");
                i.RedirectStandardOutput = true;
                var t = new List<double>();
                using (var p = Process.Start(i))
                {
                    p.BeginErrorReadLine();
                    var tope = new Timer(delegate { try { p.Kill(); } catch { } }, null, (seg + 8) * 1000, Timeout.Infinite);
                    string l;
                    while ((l = p.StandardOutput.ReadLine()) != null)
                    {
                        if (l.StartsWith("#")) continue;
                        var q = l.Split(','); double v;
                        if (q.Length > 2 && double.TryParse(q[2], NumberStyles.Any, CultureInfo.InvariantCulture, out v)) t.Add(v / 100000.0);
                    }
                    p.WaitForExit(); tope.Dispose();
                }
                if (t.Count < 20) return null;
                var d = new List<double>(); for (int k = 1; k < t.Count; k++) d.Add(t[k] - t[k - 1]);
                d.Sort(); d.Reverse();
                int n = Math.Max(1, d.Count / 100); double s = 0; for (int k = 0; k < n; k++) s += d[k];
                return new Res { Fps = (t.Count - 1) / (t[t.Count - 1] - t[0]), Bajo = n / s };
            }
            finally { if (cod != null) { try { if (!cod.HasExited) cod.Kill(); } catch { } cod.Dispose(); } }
        }

        public static string Comparar(IntPtr h, Config c, string juego, Action<string> aviso, out string mejor)
        {
            mejor = "";
            var orden = new List<string> { null }; orden.AddRange(Captura.Disponibles());
            var ida = new List<string>(orden); orden.Reverse(); ida.AddRange(orden); // there and back, to offset scene changes
            var r = new Dictionary<string, List<Res>>();
            for (int i = 0; i < ida.Count; i++)
            {
                aviso(Txt.T("Prueba {0} de {1}, sigue jugando", i + 1, ida.Count));
                var m = Medir(h, c, ida[i], 9);
                if (m == null) continue;
                string k = ida[i] ?? "sin grabar";
                if (!r.ContainsKey(k)) r[k] = new List<Res>();
                r[k].Add(m);
            }
            var sb = new StringBuilder(DateTime.Now.ToString("yyyy-MM-dd HH:mm") + "  " + juego + "  (" + c.Alto + "p " + c.Fps + " fps)\r\n");
            double top = -1;
            foreach (var k in r)
            {
                double f = 0, b = 0; foreach (var x in k.Value) { f += x.Fps / k.Value.Count; b += x.Bajo / k.Value.Count; }
                sb.AppendLine("  " + k.Key.PadRight(11) + f.ToString("0.0").PadLeft(7) + " FPS   1% mas lento: " + b.ToString("0.0"));
                double nota = f * 0.6 + b * 0.4;
                if (k.Key != "sin grabar" && nota > top * 1.02) { top = nota; mejor = k.Key; } // tie: the first one stays
            }
            File.AppendAllText(Path.Combine(Config.Dir, "pruebas.txt"), sb + "\r\n", Encoding.UTF8);
            Registro.Log("Prueba: " + sb.ToString().Replace("\r\n", " | "));
            return sb.ToString();
        }
    }
}
