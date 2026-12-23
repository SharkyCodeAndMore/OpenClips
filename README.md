# OpenClips

Grabador de clips automático para juegos en Windows. Vive junto al reloj, detecta el juego que abres, mantiene en RAM los últimos segundos y, con una tecla, guarda un MP4 en la carpeta de ese juego.

- **Automático:** reconoce juegos de Steam, Epic, Xbox, Riot y otros, en pantalla completa o en ventana sin bordes. También puedes agregarlos a mano.
- **Pistas separadas:** mezcla, micrófono, juego y Discord, cada una con su volumen.
- **A tu medida:** de 15 s a 2 min, 1080p, 2K o la resolución del juego, a 30, 60 o 120 fps, en H.264 o HEVC.
- **Ligero:** comprime con el chip de video de la gráfica (NVIDIA, Intel o AMD) y no inyecta nada en el juego.

## Descargar

1. Baja `OpenClips.zip` de [Releases](https://github.com/SharkyCodeAndMore/OpenClips/releases).
2. Descomprímelo en una carpeta tuya, por ejemplo Documentos. No uses Archivos de programa: ahí no puede guardar sus ajustes.
3. Abre `OpenClips.exe`. La primera vez muestra los ajustes; después queda junto al reloj.

El programa no está firmado, así que Windows puede mostrar un aviso de SmartScreen al abrirlo.

Requiere Windows 11 de 64 bits. Está en versión de prueba: se ha usado con NVIDIA e Intel; AMD no se ha probado.

## Uso

| Tecla | Acción |
|---|---|
| Alt+F6 | Guardar clip |
| Alt+F7 | Silenciar o activar el micrófono |

Las dos se cambian en Ajustes (doble clic en el icono). Por defecto los clips van a `Videos\OpenClips`.

- Al minimizar un juego en pantalla completa, el búfer se pausa y continúa al volver. En ventana sin bordes sigue grabando.
- "Clips del escritorio" graba tu pantalla también sin juego. Viene apagado. Nada se escribe en disco hasta que presionas la tecla.
- Si un juego no se detecta, agrégalo en Ajustes > Juegos.

## Compilar

Usa el compilador de .NET Framework 4.8 que ya trae Windows (C# 5). Necesita FFmpeg 8.1 o posterior (`winget install Gyan.FFmpeg`).

```powershell
powershell -ExecutionPolicy Bypass -File construir.ps1    # solo compila, en dist
powershell -ExecutionPolicy Bypass -File instalar.ps1     # compila, instala e inicia con Windows
powershell -ExecutionPolicy Bypass -File empaquetar.ps1   # arma dist\OpenClips.zip
```

- `comun/`: ajustes, nombres de juegos, búfer y escritura del clip.
- `windows/`: detección, captura (FFmpeg y Windows Graphics Capture), audio por proceso (WASAPI), bandeja y ajustes.

## Notas técnicas

- El búfer se corta en cada segundo: un clip puede durar hasta un segundo más de lo elegido.
- Con NVIDIA el color sale etiquetado como BT.601; con Intel, como BT.709.
- Si la captura falla, prueba sola el monitor completo, otra gráfica, y ambas cosas.

## Licencia

OpenClips usa la licencia [MIT](LICENSE). El ZIP incluye [FFmpeg](https://ffmpeg.org), un programa aparte con licencia GPL v3; su licencia y el enlace a su código fuente van en la carpeta `licencias`.
