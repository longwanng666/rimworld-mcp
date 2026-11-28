<#
  Build the RimWorldMCP minimal loop.
  Reads managed assemblies from the game install; writes only dist/RimWorldMcp.
#>
param(
    [string]$RimWorldDir = 'D:\steam1\steamapps\common\RimWorld',
    [string]$Configuration = 'Release'
)

$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$managed = Join-Path $RimWorldDir 'RimWorldWin64_Data\Managed'
$versionFile = Join-Path $RimWorldDir 'Version.txt'
$harmony = Join-Path $root '_deps\harmony\lib\net472\0Harmony.dll'
$dist = Join-Path $root 'dist\RimWorldMcp'
$assemblies = Join-Path $dist 'Assemblies'
$about = Join-Path $dist 'About'

if (-not (Test-Path $versionFile)) {
    throw "RimWorld Version.txt not found: $versionFile"
}
$gameVersion = (Get-Content $versionFile -Raw).Trim()
if ($gameVersion -notmatch '^1\.6\.') {
    throw "RimWorld 1.6 required; found $gameVersion"
}
if (-not (Test-Path $harmony)) {
    throw "0Harmony.dll not found: $harmony"
}

$csc = 'C:\Program Files\dotnet\sdk\6.0.428\Roslyn\bincore\csc.dll'
if (-not (Test-Path $csc)) {
    $csc = (Get-ChildItem 'C:\Program Files\dotnet\sdk' -Recurse -Filter 'csc.dll' -ErrorAction SilentlyContinue |
        Where-Object FullName -Match 'Roslyn\\bincore\\csc.dll$' |
        Sort-Object FullName -Descending |
        Select-Object -First 1).FullName
}
if (-not $csc) {
    throw 'csc.dll not found (requires an installed .NET SDK; no new tool installation)'
}

New-Item -ItemType Directory -Force -Path $assemblies, $about | Out-Null
Remove-Item (Join-Path $assemblies '*.dll') -Force -ErrorAction SilentlyContinue
Remove-Item (Join-Path $assemblies '*.pdb') -Force -ErrorAction SilentlyContinue

$sources = Get-ChildItem (Join-Path $root 'src\RimWorldMcp') -Filter '*.cs' | Sort-Object Name
if ($sources.Count -eq 0) {
    throw 'No C# sources found'
}

$outDll = Join-Path $assemblies 'RimWorldMcp.dll'
$refs = @(
    (Join-Path $managed 'mscorlib.dll'),
    (Join-Path $managed 'System.dll'),
    (Join-Path $managed 'System.Core.dll'),
    (Join-Path $managed 'Assembly-CSharp.dll'),
    (Join-Path $managed 'netstandard.dll'),
    (Join-Path $managed 'UnityEngine.CoreModule.dll'),
    (Join-Path $managed 'UnityEngine.dll'),
    $harmony
)
foreach ($ref in $refs) {
    if (-not (Test-Path $ref)) { throw "Missing reference: $ref" }
}

$compilerArgs = @(
    $csc,
    '/nologo',
    '/target:library',
    '/langversion:latest',
    '/nostdlib+',
    '/deterministic+',
    "/out:$outDll"
)
if ($Configuration -eq 'Debug') {
    $compilerArgs += '/define:DEBUG'
    $compilerArgs += '/debug:portable'
}
foreach ($ref in $refs) {
    $compilerArgs += "/r:$ref"
}
foreach ($source in $sources) {
    $compilerArgs += $source.FullName
}

& dotnet @compilerArgs
if ($LASTEXITCODE -ne 0) {
    throw "C# build failed with exit code $LASTEXITCODE"
}

Copy-Item $harmony (Join-Path $assemblies '0Harmony.dll') -Force
Copy-Item (Join-Path $root 'mod\About\About.xml') (Join-Path $about 'About.xml') -Force
Copy-Item (Join-Path $root '_deps\harmony\LICENSE') (Join-Path $dist 'LICENSE-Harmony.txt') -Force
if (Test-Path (Join-Path $assemblies 'RimWorldMcp.pdb')) {
    Move-Item (Join-Path $assemblies 'RimWorldMcp.pdb') (Join-Path $root 'RimWorldMcp.pdb') -Force
}

Write-Host "Built: $outDll"
Write-Host "Game version: $gameVersion"
Write-Host "Package: $dist"
Write-Host 'Copy the whole RimWorldMcp folder into <RimWorld>\Mods\.'
