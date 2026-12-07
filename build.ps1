# Builds NifsOceanViewer.exe with the C# compiler that ships with Windows (.NET Framework 4.x).
# No SDK or extra install needed.
#   .\build.ps1            build dist\NifsOceanViewer.exe
#   .\build.ps1 -Test      also build and run the API/parsing tests
#   .\build.ps1 -Test -Live  tests include one real call to the NIFS server (with an invalid key)
param([switch]$Test, [switch]$Live)
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) { $csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe' }
if (-not (Test-Path $csc)) { throw "csc.exe (.NET Framework 4.x) not found" }

$ico = Join-Path $root 'assets\app.ico'
if (-not (Test-Path $ico)) { & (Join-Path $root 'tools\make-icon.ps1') -OutFile $ico }

$refs = 'System.dll', 'System.Core.dll', 'System.Data.dll', 'System.Drawing.dll', 'System.Windows.Forms.dll',
        'System.Web.Extensions.dll', 'System.Security.dll', 'System.Xml.dll' | ForEach-Object { "/r:$_" }
$common = @('/nologo', '/codepage:65001', '/optimize+', '/warn:4') + $refs

$dist = Join-Path $root 'dist'
New-Item -ItemType Directory -Force $dist | Out-Null
$exe = Join-Path $dist 'NifsOceanViewer.exe'
$src = Get-ChildItem (Join-Path $root 'src') -Filter *.cs | ForEach-Object { $_.FullName }
# Long Arm Monkey logo for the inquiry dialog (regenerate with tools\make-logo.ps1)
$logo = "/resource:$(Join-Path $root 'assets\longarmmonkey.png'),NifsOceanViewer.LongArmMonkey.png"
& $csc @common /target:winexe "/out:$exe" "/win32icon:$ico" "/win32manifest:$(Join-Path $root 'app.manifest')" $logo @src
if ($LASTEXITCODE -ne 0) { throw "Build failed" }
Write-Host "Built: $exe"

if ($Test) {
    $buildDir = Join-Path $root 'build'
    New-Item -ItemType Directory -Force $buildDir | Out-Null
    $testExe = Join-Path $buildDir 'ApiTests.exe'
    & $csc @common /target:exe "/out:$testExe" (Join-Path $root 'src\NifsApi.cs') (Join-Path $root 'tests\ApiTests.cs')
    if ($LASTEXITCODE -ne 0) { throw "Test build failed" }
    $testArgs = @((Join-Path $root 'samples'))
    if ($Live) { $testArgs += '--live' }
    & $testExe @testArgs
    if ($LASTEXITCODE -ne 0) { throw "Tests failed" }
}
