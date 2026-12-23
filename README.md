# OpenClips

Save your best plays on Windows without setting up a recording. Open your game, something great happens, press a key, and the clip of what just happened is already in that game's folder.

- **Automatic:** recognizes games from Steam, Epic, Xbox, Riot and others, in fullscreen or borderless window. You can also add them by hand.
- **Separate audio:** your voice, the game and Discord each get their own track for editing, plus everything mixed together for sharing. Each one has its own volume.
- **Your way:** from 15 s to 2 min, in 1080p, 2K or the game's resolution, at 30, 60 or 120 fps, in H.264 or HEVC.
- **One-button updates:** when a new version comes out, it tells you, downloads it and reopens. Never in the middle of a game.
- **In your language:** English, Spanish and French.
- **Light:** it records with the part of your graphics card made for video (NVIDIA, Intel or AMD) and doesn't modify the game.

## Download

1. Get `OpenClips.zip` from [Releases](https://github.com/SharkyCodeAndMore/OpenClips/releases).
2. Extract everything into a folder of your own, such as Documents. Don't use Program Files: OpenClips can't save its settings there.
3. Open `OpenClips.exe`. The first time it shows the settings; after that it stays next to the clock.

Windows may warn you that it doesn't recognize the app, because it isn't digitally signed. To open it: **More info > Run anyway**.

Requires 64-bit Windows 11. This is a test version: it has been used with NVIDIA and Intel; AMD hasn't been tested.

## How to use it

| Key | Action |
|---|---|
| Alt+F6 | Save a clip |
| Alt+F8 | Start or stop a continuous recording |
| Alt+F7 | Mute or unmute the microphone |

You can change all of them in Settings (double-click the icon). By default, clips go to `Videos\OpenClips`.

- If you can, play in a **borderless window**: when you Alt+Tab, it keeps recording the game. In fullscreen, the game minimizes and recording pauses until you come back.
- "Record without a game too" lets you save clips of your desktop. It's off by default.
- Nothing is written to disk until you press the key.
- Do you play on a console? With [OpenCapture](https://github.com/SharkyCodeAndMore/OpenCapture) you can see it on your PC, and OpenClips saves the clips, with a folder for each preset.
- `OpenClips.exe --guardar` saves a clip from another program, if OpenClips is open.
- If your antivirus asks whether OpenClips can record audio, allow it: until you answer, your clips may have no sound. It may ask again after each update.
- If a game doesn't start recording on its own, add it in Settings > Games.

## Build

It uses the .NET Framework 4.8 compiler that comes with Windows (C# 5). It needs FFmpeg 8.1 or later (`winget install Gyan.FFmpeg`).

```powershell
powershell -ExecutionPolicy Bypass -File construir.ps1    # build only, into dist
powershell -ExecutionPolicy Bypass -File instalar.ps1     # build, install and start with Windows
powershell -ExecutionPolicy Bypass -File empaquetar.ps1   # create dist\OpenClips.zip
```

Names in the code are in Spanish; comments are in English.

- `comun/`: settings, game names, buffer and clip writing.
- `windows/`: detection, capture (FFmpeg and Windows Graphics Capture), per-process audio (WASAPI), tray icon and settings.

## Technical notes

- The buffer is cut at every second: a clip can be up to one second longer than the length you chose.
- With NVIDIA, color is tagged as BT.601; with Intel, as BT.709.
- If capture fails, it tries the whole monitor, another graphics card, and both, on its own.

## License

OpenClips uses the [MIT](LICENSE) license. The ZIP includes [FFmpeg](https://ffmpeg.org), a separate program under GPL v3; its license and the link to its source code are in the `licencias` folder.
