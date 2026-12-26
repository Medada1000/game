param(
    [string]$GameDir = "D:\SteamLibrary\steamapps\common\My Winter Car",
    [switch]$Install
)

$ErrorActionPreference = "Stop"
$root = $PSScriptRoot

$src = Join-Path $root "src\PhonePrankMod.cs"
if (-not (Test-Path $src)) { $src = Join-Path $root "PhonePrankMod.cs" }
if (-not (Test-Path $src)) { throw "Нет файла: $root\src\PhonePrankMod.cs" }

$managed = Join-Path $GameDir "mywintercar_Data\Managed"
if (-not (Test-Path $managed)) {
    $managed = Join-Path $GameDir "mysummercar_Data\Managed"
}
if (-not (Test-Path $managed)) { throw "Не найдена папка Managed. Укажи -GameDir" }

$outDir = Join-Path $root "dist"
if (-not (Test-Path $outDir)) { New-Item -ItemType Directory -Path $outDir | Out-Null }
$dll = Join-Path $outDir "PhonePrank.dll"

$csc = @(
    "C:\Program Files\Microsoft Visual Studio\2022\Community\MSBuild\Current\Bin\Roslyn\csc.exe",
    "C:\Program Files\Microsoft Visual Studio\2022\Professional\MSBuild\Current\Bin\Roslyn\csc.exe"
) | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $csc) { throw "csc.exe не найден" }

$refs = @("mscorlib.dll","System.dll","System.Core.dll","UnityEngine.dll","UnityEngine.UI.dll","PlayMaker.dll","MSCLoader.dll","Assembly-CSharp.dll")
$a = New-Object System.Collections.Generic.List[string]
$a.AddRange([string[]]@("/nologo","/noconfig","/target:library","/nostdlib+","/langversion:6","/optimize+","/platform:anycpu","/out:$dll"))
foreach ($r in $refs) {
    $p = Join-Path $managed $r
    if (Test-Path $p) { $a.Add("/reference:$p") }
}
$a.Add("/lib:$managed")
$a.Add($src)

Write-Host "Source: $src"
Write-Host "Compiling..."
& $csc $a.ToArray()
if ($LASTEXITCODE -ne 0) { throw "Compilation failed" }
Write-Host "OK: $dll" -ForegroundColor Green

if ($Install) {
    $mods = Join-Path $GameDir "Mods"
    Copy-Item $dll (Join-Path $mods "PhonePrank.dll") -Force
    $assets = Join-Path $mods "Assets\PhonePrank"
    if (-not (Test-Path $assets)) { New-Item -ItemType Directory -Path $assets | Out-Null }
    Write-Host "Installed -> $mods\PhonePrank.dll" -ForegroundColor Green
    Write-Host "Звуки клади в: $assets" -ForegroundColor Yellow
}
