# Fabrique dist\Bulle-Setup.exe : compile l'appli, emballe exe + web dans charge.zip,
# puis compile l'installeur avec ce zip en ressource. (messages sans accents : PowerShell 5.1 lit ce fichier en ANSI)
$ErrorActionPreference = 'Stop'
$racine = $PSScriptRoot
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$fw = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'

& (Join-Path $racine 'build.ps1') | Out-Null
if (-not (Test-Path (Join-Path $racine 'app.ico'))) { & (Join-Path $racine 'outils\icone.ps1') | Out-Null }

$dist = Join-Path $racine 'dist'
$charge = Join-Path $dist 'charge'
if (Test-Path $charge) { Remove-Item -Recurse -Force $charge }
New-Item -ItemType Directory -Force $charge | Out-Null
Copy-Item (Join-Path $racine 'bin\Bulle.exe') $charge
Copy-Item -Recurse (Join-Path $racine 'web') (Join-Path $charge 'web')
Copy-Item (Join-Path $racine 'LISEZMOI.md') $charge
$zip = Join-Path $dist 'charge.zip'
if (Test-Path $zip) { Remove-Item $zip }
Add-Type -AssemblyName System.IO.Compression.FileSystem
[IO.Compression.ZipFile]::CreateFromDirectory($charge, $zip, [IO.Compression.CompressionLevel]::Optimal, $false)

$sortie = Join-Path $dist 'Bulle-Setup.exe'
& $csc /nologo /target:winexe /optimize+ /platform:anycpu /codepage:65001 `
    "/win32icon:$(Join-Path $racine 'app.ico')" "/resource:$zip,charge.zip" `
    /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:Microsoft.CSharp.dll `
    "/r:$fw\System.IO.Compression.dll" "/r:$fw\System.IO.Compression.FileSystem.dll" `
    "/out:$sortie" (Join-Path $racine 'installeur\Installeur.cs')
if ($LASTEXITCODE -ne 0) { throw 'Echec de compilation de l installeur' }
Remove-Item -Recurse -Force $charge
Get-Item $sortie | ForEach-Object { '{0}  {1:N0} Ko' -f $_.FullName, ($_.Length / 1KB) }
