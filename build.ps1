# Compile Bulle.exe avec le compilateur C# fourni avec Windows (.NET Framework 4.8). Aucune installation requise.
# (messages sans accents : PowerShell 5.1 lit ce fichier en ANSI)
param([switch]$SansUI)
$ErrorActionPreference = 'Stop'
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$src = Join-Path $PSScriptRoot 'src'
$out = Join-Path $PSScriptRoot 'bin'
New-Item -ItemType Directory -Force $out | Out-Null
$opts = @('/nologo', '/target:winexe', '/optimize+', '/platform:anycpu', '/codepage:65001',
    '/r:System.dll', '/r:System.Core.dll', '/r:System.Drawing.dll', '/r:System.Windows.Forms.dll')
$fichiers = Get-ChildItem $src -Filter *.cs | ForEach-Object { $_.FullName }
if ($SansUI) {
    $opts += '/define:SANS_UI'
    $fichiers = $fichiers | Where-Object { (Split-Path $_ -Leaf) -in @('Json.cs', 'Modele.cs', 'Reseau.cs', 'Detection.cs', 'Autotest.cs', 'Program.cs') }
}
$icone = Join-Path $PSScriptRoot 'app.ico'
if (-not (Test-Path $icone)) { & (Join-Path $PSScriptRoot 'outils\icone.ps1') | Out-Null }
$opts += "/win32icon:$icone"
& $csc @opts "/out:$out\Bulle.exe" $fichiers
if ($LASTEXITCODE -ne 0) { throw 'Echec de compilation' }
Get-Item "$out\Bulle.exe" | ForEach-Object { '{0}  {1:N0} Ko' -f $_.Name, ($_.Length / 1KB) }
