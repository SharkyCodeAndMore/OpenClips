# Compila, instala en la carpeta del usuario, crea el acceso directo y el inicio con Windows.
$ErrorActionPreference = 'Stop'
$d = Join-Path $HOME 'OpenClips'; $exe = Join-Path $d 'OpenClips.exe'
Get-Process OpenClips -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Milliseconds 500
& "$PSScriptRoot\construir.ps1" -Destino $d | Out-Null
if (-not (Test-Path "$d\ffmpeg.exe")) {
  if (-not (Get-Command ffmpeg -ErrorAction SilentlyContinue)) { throw "Falta FFmpeg 8.1 o posterior: winget install Gyan.FFmpeg" }
  Copy-Item (Get-Command ffmpeg).Source "$d\ffmpeg.exe" }
$l = (New-Object -ComObject WScript.Shell).CreateShortcut((Join-Path ([Environment]::GetFolderPath('Programs')) 'OpenClips.lnk'))
$l.TargetPath = $exe; $l.WorkingDirectory = $d; $l.Save()
Set-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' OpenClips "`"$exe`""
Start-Process $exe -WorkingDirectory $d
Start-Sleep 4
Get-Content "$d\openclips.log" -Tail 4 -Encoding UTF8
"Instalado: $((Get-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run').OpenClips)  acceso directo: $(Test-Path $l.FullName)"
