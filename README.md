# OpenClips

Grabador de clips automático para juegos en Windows. Vive junto al reloj, detecta el juego, guarda en RAM los últimos segundos y con una tecla escribe un MP4 en la carpeta de ese juego.

- Código: esta carpeta. Programa instalado: `C:\Users\<usuario>\OpenClips` (exe, ffmpeg, `config.json`, `openclips.log`, `pruebas.txt`).
- Instalar: tener FFmpeg (`winget install Gyan.FFmpeg`) y ejecutar `powershell -ExecutionPolicy Bypass -File instalar.ps1`. Compila, copia a la carpeta del usuario, crea el acceso directo y el inicio con Windows.
- Compilar sin instalar: `powershell -ExecutionPolicy Bypass -File construir.ps1`. Usa el compilador de .NET Framework 4.8 incluido en Windows (C# 5); no hay que instalar nada.
- Necesita `ffmpeg.exe` 8.1 o posterior junto al exe, o en el PATH (filtro `gfxcapture`).

## Partes
- `comun/`: ajustes, nombres de juegos, búfer y escritura del clip. No depende de la captura.
- `windows/`: detección, captura (FFmpeg + Windows Graphics Capture), audio por proceso (WASAPI), bandeja y ajustes. En Linux esta parte se sustituye.

## Pistas de audio
1 mezcla, 2 micrófono, 3 juego, 4 Discord. En Ajustes se puede apagar cada fuente y elegir solo mezcla, solo separadas o ambas.

## Notas
- El búfer se corta en cada segundo: un clip puede durar hasta un segundo más de lo elegido.
- Al minimizar, el búfer se pausa; al volver continúa pegado (se reescriben las marcas de tiempo del video y se atrasa el reloj del audio).
- Con NVIDIA el color se convierte dentro de la gráfica y sale etiquetado BT.601; con Intel sale BT.709.
- Si la captura falla, prueba sola: monitor completo, otra gráfica, y ambas.
