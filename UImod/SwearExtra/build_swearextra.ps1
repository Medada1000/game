param(
    [string]$GameDir = "D:\SteamLibrary\steamapps\common\My Winter Car",
    [switch]$Install
)

$ErrorActionPreference = "Stop"
$root = $PSScriptRoot

# Ищем исходник: сначала src\SwearExtraMod.cs, потом корень, потом любой .cs в src
$candidates = @(
    (Join-Path $root "src\SwearExtraMod.cs"),
    (Join-Path $root "SwearExtraMod.cs")
)
$src = $candidates | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $src) {
    $src = Get-ChildItem -Path (Join-Path $root "src") -Filter "*.cs" -ErrorAction SilentlyContinue |
           Select-Object -First 1 -ExpandProperty FullName
}
if (-not $src) { throw "Source not found in $root\src" }

$managed = Join-Path $GameDir "mywintercar_Data\Managed"
if (-not (Test-Path $managed)) {
    $managed = Join-Path $GameDir "mysummercar_Data\Managed"
}
if (-not (Test-Path $managed)) { throw "Managed folder not found. Set -GameDir" }

$outDir = Join-Path $root "dist"
if (-not (Test-Path $outDir)) { New-Item -ItemType Directory -Path $outDir | Out-Null }
$dll = Join-Path $outDir "SwearExtra.dll"

$csc = @(
    "C:\Program Files\Microsoft Visual Studio\2022\Community\MSBuild\Current\Bin\Roslyn\csc.exe",
    "C:\Program Files\Microsoft Visual Studio\2022\Professional\MSBuild\Current\Bin\Roslyn\csc.exe",
    "C:\Program Files (x86)\Microsoft Visual Studio\2022\BuildTools\MSBuild\Current\Bin\Roslyn\csc.exe"
) | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $csc) { throw "csc.exe not found" }

$refs = @("mscorlib.dll","System.dll","System.Core.dll","UnityEngine.dll","UnityEngine.UI.dll","Unity.TextMeshPro.dll","PlayMaker.dll","MSCLoader.dll","Assembly-CSharp.dll")
$argList = @("/nologo","/noconfig","/target:library","/nostdlib+","/langversion:6","/optimize+","/platform:anycpu","/out:$dll")
foreach ($r in $refs) {
    $p = Join-Path $managed $r
    if (Test-Path $p) { $argList += "/reference:$p" }
}
$argList += "/lib:$managed"
$argList += $src

Write-Host "Source: $src"
Write-Host "Compiling..."
& $csc $argList
if ($LASTEXITCODE -ne 0) { throw "Compilation failed" }
Write-Host "OK: $dll" -ForegroundColor Green

if ($Install) {
    $mods = Join-Path $GameDir "Mods"
    Copy-Item $dll (Join-Path $mods "SwearExtra.dll") -Force
    $assets = Join-Path $mods "Assets\SwearExtra"
    if (-not (Test-Path $assets)) { New-Item -ItemType Directory -Path $assets | Out-Null }
    Write-Host "Installed -> $mods\SwearExtra.dll" -ForegroundColor Green
    Write-Host "Put mp3 into: $assets" -ForegroundColor Yellow
}