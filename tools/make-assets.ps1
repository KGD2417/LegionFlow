# Regenerates the repository's images from code (no design tools needed):
#   assets/LegionFlow.ico, assets/icon-256.png, assets/banner.png   (from the vector logo)
#   docs/screenshots/*.png                                            (the real UI, fed by a simulated laptop)
# Usage:  powershell -ExecutionPolicy Bypass -File tools/make-assets.ps1
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$csc  = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$out  = Join-Path $PSScriptRoot 'preview\bin'
New-Item -ItemType Directory -Force $out, (Join-Path $root 'assets'), (Join-Path $root 'docs\screenshots') | Out-Null

$src = @(Get-ChildItem (Join-Path $root 'src') -Recurse -Filter *.cs | ForEach-Object FullName) +
       @(Get-ChildItem (Join-Path $PSScriptRoot 'preview') -Filter *.cs | ForEach-Object FullName)
$exe = Join-Path $out 'LegionFlowPreview.exe'
& $csc /nologo /noconfig /codepage:65001 /define:PREVIEW /r:System.dll /r:System.Core.dll /r:System.Management.dll `
       /r:System.Drawing.dll /r:System.Windows.Forms.dll /target:winexe "/out:$exe" @src
if ($LASTEXITCODE -ne 0) { throw 'Preview build failed.' }

function Invoke-Preview([string[]]$arguments) {
    $p = Start-Process $exe -ArgumentList $arguments -PassThru -WindowStyle Minimized
    if (-not $p.WaitForExit(30000)) { $p.Kill(); throw "Preview timed out: $arguments" }
}

Invoke-Preview @('--assets', (Join-Path $root 'assets'))
$shots = Join-Path $root 'docs\screenshots'
Invoke-Preview @('--snapshot', (Join-Path $shots 'control.png'), '0')
Invoke-Preview @('--snapshot', (Join-Path $shots 'how-it-works.png'), '0', '--help')
Get-ChildItem (Join-Path $root 'assets'), $shots | Select-Object Name, Length | Format-Table -AutoSize
