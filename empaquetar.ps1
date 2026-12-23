# Arma dist\OpenClips.zip con el programa, FFmpeg y las licencias, y dist\OpenClips.exe para el actualizador.
# Al publicar: subir los dos archivos con la etiqueta v<numero de comun\Version.cs>.
$ErrorActionPreference = 'Stop'
$t = Join-Path $env:TEMP ('openclips-zip-' + [guid]::NewGuid().ToString('N')); $d = Join-Path $t 'OpenClips'; $zip = "$PSScriptRoot\dist\OpenClips.zip"
$ff = (Get-Item (Get-Command ffmpeg).Source).FullName; $ffDir = Split-Path (Split-Path $ff)
New-Item -ItemType Directory -Force "$d\licencias", "$PSScriptRoot\dist" | Out-Null
try {
  & "$PSScriptRoot\construir.ps1" -Destino $d | Out-Null
  Remove-Item "$d\OpenClips.ico"
  Copy-Item "$d\OpenClips.exe" "$PSScriptRoot\dist\OpenClips.exe"
  Copy-Item $ff "$d\ffmpeg.exe"
  Copy-Item "$PSScriptRoot\LICENSE" "$d\licencias\OpenClips - MIT.txt"
  Copy-Item "$ffDir\LICENSE" "$d\licencias\FFmpeg - GPL v3.txt"
  Copy-Item "$ffDir\README.txt" "$d\licencias\FFmpeg - version y codigo fuente.txt"
  if (Test-Path $zip) { Remove-Item $zip }
  Compress-Archive $d $zip
  Get-Item $zip | Select-Object FullName, Length
  (Get-FileHash $zip -Algorithm SHA256).Hash
} finally { Remove-Item $t -Recurse -Force }
