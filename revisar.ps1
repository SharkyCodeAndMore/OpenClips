# Checks that dist\ has the three files of this version, each with a valid signature, using the program's own code. Throws an error if something is missing.
$ErrorActionPreference = 'Stop'
$dist = "$PSScriptRoot\dist"; $version = [regex]::Match((Get-Content "$PSScriptRoot\comun\Version.cs" -Raw), 'Numero = "([\d.]+)"').Groups[1].Value
$exe = "$dist\OpenClips.exe"; if (-not (Test-Path $exe)) { throw 'Falta dist\OpenClips.exe: corre empaquetar.ps1' }
$as = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes($exe)); $firma = $as.GetType('OpenClips.Firma')
if ($as.GetName().Version.ToString(3) -ne $version) { throw "dist\OpenClips.exe es la $($as.GetName().Version.ToString(3)), no la $version" }
foreach ($n in 'OpenClips-Setup.exe', 'OpenClips.exe', 'OpenClips.zip') {
  $f = "$dist\$n"
  foreach ($x in $f, "$f.sig") { if (-not (Test-Path $x)) { throw "Falta $x" } }
  if (-not $firma.GetMethod('Vale').Invoke($null, @($f, $n, $version, [IO.File]::ReadAllText("$f.sig")))) { throw "La firma de $n no corresponde a la version $version" }
}
"Firmas correctas: $version"
