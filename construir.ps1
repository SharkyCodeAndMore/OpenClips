# Builds OpenClips with the compiler that comes with Windows (.NET Framework 4.8).
param([string]$Destino = "$PSScriptRoot\dist", [string]$Definir = '')
$ErrorActionPreference = 'Stop'
$net = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319'
New-Item -ItemType Directory -Force $Destino | Out-Null
$exe = Join-Path $Destino 'OpenClips.exe'; $ico = Join-Path $Destino 'OpenClips.ico'
$arg = @('/nologo','/target:winexe','/platform:x64','/optimize+','/codepage:65001','/warn:3',"/out:$exe","/resource:$PSScriptRoot\windows\Ajustes.xaml,Ajustes.xaml",
  '/r:System.dll','/r:System.Core.dll','/r:System.Drawing.dll','/r:System.Windows.Forms.dll','/r:System.Web.Extensions.dll','/r:System.IO.Compression.dll','/r:System.IO.Compression.FileSystem.dll',"/r:$net\System.Xaml.dll",
  "/r:$net\WPF\PresentationCore.dll","/r:$net\WPF\PresentationFramework.dll","/r:$net\WPF\WindowsBase.dll","$PSScriptRoot\comun\*.cs","$PSScriptRoot\windows\*.cs")
$arg += Get-ChildItem "$PSScriptRoot\temas\*.opentheme" | ForEach-Object { "/resource:$($_.FullName),$($_.Name)" }
if ($Definir) { $arg += "/define:$Definir" }
& "$net\csc.exe" $arg; if ($LASTEXITCODE) { throw 'No compilo' }
Start-Process $exe "--icono `"$ico`"" -Wait
& "$net\csc.exe" $arg "/win32icon:$ico"; if ($LASTEXITCODE) { throw 'No compilo' }
Get-Item $exe | Select-Object FullName, Length
