# OpenClips

Guarda tus mejores jugadas en Windows sin tener que ponerte a grabar. Abres tu juego, pasa algo bueno, presionas una tecla y ya tienes el clip de lo que acaba de pasar, en la carpeta de ese juego.

- **Automático:** reconoce juegos de Steam, Epic, Xbox, Riot y otros, en pantalla completa o en ventana sin bordes. También puedes agregarlos a mano.
- **Audio separado:** tu voz, el juego y Discord van cada uno por su lado para editarlos, y también todo junto para compartir. Cada uno tiene su volumen.
- **A tu medida:** de 15 s a 2 min, 1080p, 2K o la resolución del juego, a 30, 60 o 120 fps, en H.264 o HEVC.
- **Se actualiza solo con un botón:** cuando sale una versión nueva te avisa, la descarga y se vuelve a abrir. Nunca a media partida.
- **En tu idioma:** español, inglés y francés.
- **Ligero:** graba con la parte de la gráfica hecha para video (NVIDIA, Intel o AMD) y no modifica el juego.

## Descargar

1. Baja `OpenClips.zip` de [Releases](https://github.com/SharkyCodeAndMore/OpenClips/releases).
2. Descomprímelo en una carpeta tuya, por ejemplo Documentos. No uses Archivos de programa: ahí no puede guardar sus ajustes.
3. Abre `OpenClips.exe`. La primera vez muestra los ajustes; después queda junto al reloj.

Windows puede avisarte que no reconoce la aplicación, porque no tiene firma digital. Para abrirla: **Más información > Ejecutar de todas formas**.

Requiere Windows 11 de 64 bits. Está en versión de prueba: se ha usado con NVIDIA e Intel; AMD no se ha probado.

## Uso

| Tecla | Acción |
|---|---|
| Alt+F6 | Guardar clip |
| Alt+F8 | Empezar o detener una grabación continua |
| Alt+F7 | Silenciar o activar el micrófono |

Todas se cambian en Ajustes (doble clic en el icono). Por defecto los clips van a `Videos\OpenClips`.

- Si puedes, juega en **ventana sin bordes**: al hacer Alt+Tab sigue grabando el juego. En pantalla completa, el juego se minimiza y la grabación se pausa hasta que vuelvas.
- "Grabar también sin juego" sirve para sacar clips de tu escritorio. Viene apagado.
- Nada se guarda en el disco hasta que presionas la tecla.
- ¿Juegas en consola? Con [OpenCapture](https://github.com/SharkyCodeAndMore/OpenCapture) la ves en la PC y OpenClips guarda los clips, con una carpeta para cada preajuste.
- `OpenClips.exe --guardar` guarda un clip desde otro programa, si OpenClips está abierta.
- Si tu antivirus pregunta si OpenClips puede grabar audio, permítelo: mientras no respondas, tus clips pueden salir sin sonido. Puede volver a preguntar después de cada actualización.
- Si con un juego no empieza a grabar solo, agrégalo en Ajustes > Juegos.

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
