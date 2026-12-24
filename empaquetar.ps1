# Creates dist\OpenClips-Setup.exe (installer), dist\OpenClips.zip with the program, FFmpeg and the licenses, and dist\OpenClips.exe for the updater.
# The installer needs Inno Setup 6.7 or later: winget install JRSoftware.InnoSetup
# It also signs the three (firmar.ps1). To publish them, use publicar.ps1: it refuses if a signature is missing.
$ErrorActionPreference = 'Stop'
$iscc = @("$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe", "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe") | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not (Test-Path "$HOME\.tauri\openclips.key")) { throw 'Falta la llave para firmar: %USERPROFILE%\.tauri\openclips.key' }
if (-not $iscc) { throw 'Falta Inno Setup: winget install JRSoftware.InnoSetup' }
$version = [regex]::Match((Get-Content "$PSScriptRoot\comun\Version.cs" -Raw), 'Numero = "([\d.]+)"').Groups[1].Value
$t = Join-Path $env:TEMP ('openclips-zip-' + [guid]::NewGuid().ToString('N')); $d = Join-Path $t 'OpenClips'; $zip = "$PSScriptRoot\dist\OpenClips.zip"
$ff = (Get-Item (Get-Command ffmpeg).Source).FullName; $ffDir = Split-Path (Split-Path $ff)
New-Item -ItemType Directory -Force "$d\licencias", "$PSScriptRoot\dist" | Out-Null
try {
  & "$PSScriptRoot\construir.ps1" -Destino $d | Out-Null
  Move-Item "$d\OpenClips.ico" $t
  Copy-Item "$d\OpenClips.exe" "$PSScriptRoot\dist\OpenClips.exe"
  Copy-Item $ff "$d\ffmpeg.exe"
  Copy-Item "$PSScriptRoot\LICENSE" "$d\licencias\OpenClips - MIT.txt"
  Copy-Item "$ffDir\LICENSE" "$d\licencias\FFmpeg - GPL v3.txt"
  Copy-Item "$ffDir\README.txt" "$d\licencias\FFmpeg - version y codigo fuente.txt"
  if (Test-Path $zip) { Remove-Item $zip }
  Compress-Archive $d $zip
  Move-Item "$t\OpenClips.ico" $d
  & $iscc /Qp "/DVersion=$version" "/DOrigen=$d" "$PSScriptRoot\instalador.iss"; if ($LASTEXITCODE) { throw 'No se armo el instalador' }
  & "$PSScriptRoot\firmar.ps1" -Archivos "$PSScriptRoot\dist\OpenClips-Setup.exe", "$PSScriptRoot\dist\OpenClips.exe", $zip -Version $version
  & "$PSScriptRoot\revisar.ps1"
  Get-Item $zip | Select-Object FullName, Length
  Get-ChildItem "$PSScriptRoot\dist\*" -Include *.exe, *.zip | Get-FileHash -Algorithm SHA256 | Select-Object Hash, Path
} finally { Remove-Item $t -Recurse -Force }
