# Signs the files of a version with the private key, leaving a .sig next to each one, and checks them with the public key inside the program.
# The key is in %USERPROFILE%\.tauri\openclips.key, outside the repository. Without it no update can be published: keep a backup.
param([Parameter(Mandatory)][string[]]$Archivos, [Parameter(Mandatory)][string]$Version, [string]$Llave = "$HOME\.tauri\openclips.key")
$ErrorActionPreference = 'Stop'
if (-not (Test-Path $Llave)) { throw "Falta la llave para firmar: $Llave" }
$rsa = New-Object Security.Cryptography.RSACryptoServiceProvider; $rsa.PersistKeyInCsp = $false
try {
  $rsa.FromXmlString([IO.File]::ReadAllText($Llave))
  foreach ($a in $Archivos) {
    $sha = (Get-FileHash $a -Algorithm SHA256).Hash.ToLowerInvariant()
    $texto = [Text.Encoding]::UTF8.GetBytes("OpenClips`n$Version`n$(Split-Path $a -Leaf)`n$sha") # the same as Firma.Texto
    [IO.File]::WriteAllText("$a.sig", [Convert]::ToBase64String($rsa.SignData($texto, 'SHA256')))
  }
} finally { $rsa.Dispose() }
