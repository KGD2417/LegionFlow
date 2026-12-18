# Builds LegionFlow with the C# compiler that ships with Windows (.NET Framework 4.x).
# No SDK install required.  Usage:  powershell -ExecutionPolicy Bypass -File build.ps1 [-SkipTests]
param([switch]$SkipTests)

$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$csc  = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) { $csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe' }
if (-not (Test-Path $csc)) { throw 'csc.exe (.NET Framework 4.x) not found.' }

$bin = Join-Path $root 'bin'
New-Item -ItemType Directory -Force $bin | Out-Null

$core = Get-ChildItem (Join-Path $root 'src\Core') -Filter *.cs | ForEach-Object FullName
$app  = Get-ChildItem (Join-Path $root 'src\App')  -Filter *.cs | ForEach-Object FullName
$refs = @('/r:System.dll', '/r:System.Core.dll', '/r:System.Management.dll', '/r:System.Drawing.dll', '/r:System.Windows.Forms.dll')
$common = @('/nologo', '/noconfig', '/optimize+', '/warn:4', '/warnaserror+', '/platform:anycpu', '/langversion:5', '/codepage:65001') + $refs

if (-not $SkipTests) {
    Write-Host 'Building tests...'
    $testExe = Join-Path $bin 'CoreTests.exe'
    & $csc @common /target:exe "/out:$testExe" @core (Join-Path $root 'tests\CoreTests.cs')
    if ($LASTEXITCODE -ne 0) { throw 'Test build failed.' }
    Write-Host 'Running tests...'
    & $testExe
    if ($LASTEXITCODE -ne 0) { throw 'Tests failed.' }
}

Write-Host 'Building app...'
$exe = Join-Path $bin 'LegionFlow.exe'
$icon = Join-Path $root 'assets\LegionFlow.ico'
$appArgs = @('/target:winexe', "/win32manifest:$(Join-Path $root 'app.manifest')", "/out:$exe")
if (Test-Path $icon) { $appArgs += "/win32icon:$icon" }
& $csc @common @appArgs @core @app
if ($LASTEXITCODE -ne 0) { throw 'App build failed.' }
Write-Host "Built $exe"
