# Publishes the version in dist\ on GitHub. This is the only way to publish: it refuses if a signature is missing or wrong.
# The version stays as a draft, invisible to everyone, until what GitHub received has been compared with what is here.
#   .\publicar.ps1 -Notas notes.md            only checks
#   .\publicar.ps1 -Notas notes.md -Publicar  publishes
param([Parameter(Mandatory)][string]$Notas, [switch]$Publicar, [switch]$Estable)
$ErrorActionPreference = 'Stop'
if (-not (Test-Path $Notas)) { throw "Falta el archivo de notas: $Notas" }
& "$PSScriptRoot\revisar.ps1"
$version = [regex]::Match((Get-Content "$PSScriptRoot\comun\Version.cs" -Raw), 'Numero = "([\d.]+)"').Groups[1].Value; $tag = "v$version"; $repo = 'SharkyCodeAndMore/OpenClips'
if (git -C $PSScriptRoot status --porcelain) { throw 'Hay cambios sin commit' }
git -C $PSScriptRoot fetch -q origin main; if ((git -C $PSScriptRoot rev-parse HEAD) -ne (git -C $PSScriptRoot rev-parse origin/main)) { throw 'Falta subir los commits a main' }
$ya = gh release list -R $repo --limit 100 --json tagName --jq '.[].tagName'; if ($LASTEXITCODE) { throw 'No se pudo consultar GitHub' }
if ($ya -contains $tag) { throw "$tag ya existe en GitHub" }
if (-not $Publicar) { "Todo listo para publicar $tag. Agrega -Publicar para hacerlo."; return }
$archivos = 'OpenClips-Setup.exe', 'OpenClips.exe', 'OpenClips.zip' | ForEach-Object { "$PSScriptRoot\dist\$_"; "$PSScriptRoot\dist\$_.sig" }
$tipo = @(); if (-not $Estable) { $tipo = @('--prerelease') }
gh release create $tag -R $repo --draft @tipo --title "OpenClips $version" --notes-file $Notas --target main @archivos; if ($LASTEXITCODE) { throw 'No se pudo subir' }
$subido = (gh release view $tag -R $repo --json assets | ConvertFrom-Json).assets
foreach ($a in $archivos) {
  $n = Split-Path $a -Leaf; $x = $subido | Where-Object { $_.name -eq $n }
  if (-not $x -or $x.digest -ne "sha256:$((Get-FileHash $a).Hash.ToLowerInvariant())") { throw "$n no llego bien a GitHub. $tag se quedo como borrador" }
}
gh release edit $tag -R $repo --draft=false; if ($LASTEXITCODE) { throw "$tag se quedo como borrador" }
"Publicada: https://github.com/$repo/releases/tag/$tag"
