# build_secondhand.ps1 - сборка Second Hand для My Winter Car / My Summer Car
# Использование:
#   powershell -ExecutionPolicy Bypass -File build_secondhand.ps1 -Install
#   powershell -ExecutionPolicy Bypass -File build_secondhand.ps1 -GameDir "D:\SteamLibrary\steamapps\common\My Winter Car" -Install

param(
    [string]$GameDir = "D:\SteamLibrary\steamapps\common\My Winter Car",
    [string]$OutDir  = "",
    [switch]$Install,
    [switch]$MSC   # если указан - собираем против My Summer Car
)

$ErrorActionPreference = "Stop"

if ($MSC) {
    if ($GameDir -like "*My Winter Car*") {
        $GameDir = "D:\SteamLibrary\steamapps\common\My Summer Car"
    }
    $managedName = "mysummercar_Data\Managed"
} else {
    $managedName = "mywintercar_Data\Managed"
}

$src = Join-Path $PSScriptRoot "SecondHandMod\src\SecondHandMod.cs"
if (-not (Test-Path $src)) {
    # fallback: если скрипт лежит рядом с исходником
    $src = Join-Path $PSScriptRoot "SecondHandMod.cs"
}
if (-not (Test-Path $src)) { throw "Source not found: $src" }

$managed = Join-Path $GameDir $managedName
if (-not (Test-Path $managed)) { throw "Managed folder not found: $managed`nУкажи правильный -GameDir" }

if ([string]::IsNullOrEmpty($OutDir)) {
    $OutDir = Join-Path $PSScriptRoot "SecondHandMod\dist"
}
if (-not (Test-Path $OutDir)) { New-Item -ItemType Directory -Path $OutDir | Out-Null }

# --- csc ---
$csc = $null
$candidates = @(
    "C:\Program Files\Microsoft Visual Studio\2022\Community\MSBuild\Current\Bin\Roslyn\csc.exe",
    "C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Current\Bin\Roslyn\csc.exe",
    "C:\Program Files (x86)\Microsoft Visual Studio\2022\Community\MSBuild\Current\Bin\Roslyn\csc.exe"
)
foreach ($c in $candidates) { if (Test-Path $c) { $csc = $c; break } }
if (-not $csc) {
    $found = Get-ChildItem "C:\Program Files\Microsoft Visual Studio" -Recurse -Filter csc.exe -ErrorAction SilentlyContinue |
             Where-Object { $_.FullName -like "*Roslyn*" } | Select-Object -First 1
    if ($found) { $csc = $found.FullName }
}
if (-not $csc) { throw "csc.exe (Roslyn) not found. Install Visual Studio Build Tools." }

$refs = @(
    "mscorlib.dll", "System.dll", "System.Core.dll",
    "UnityEngine.dll", "UnityEngine.UI.dll",
    "PlayMaker.dll", "MSCLoader.dll", "Assembly-CSharp.dll"
)

$dll = Join-Path $OutDir "SecondHandMod.dll"

$a = New-Object System.Collections.Generic.List[string]
$a.Add("/nologo"); $a.Add("/noconfig"); $a.Add("/target:library")
$a.Add("/nostdlib+"); $a.Add("/langversion:6"); $a.Add("/optimize+")
$a.Add("/platform:anycpu"); $a.Add("/out:$dll")
foreach ($r in $refs) {
    $p = Join-Path $managed $r
    if (Test-Path $p) { $a.Add("/reference:$p") }
    else { Write-Host "  skip missing: $r" -ForegroundColor DarkYellow }
}
$a.Add("/lib:$managed")
$a.Add($src)

Write-Host "Compiling SecondHandMod against $(Split-Path $GameDir -Leaf)..." -ForegroundColor Cyan
& $csc $a.ToArray()
if ($LASTEXITCODE -ne 0) { throw "Compilation failed (exit $LASTEXITCODE)" }
Write-Host "Built: $dll" -ForegroundColor Green

if ($Install) {
    $mods = Join-Path $GameDir "Mods"
    if (-not (Test-Path $mods)) { New-Item -ItemType Directory -Path $mods | Out-Null }
    Copy-Item -LiteralPath $dll -Destination (Join-Path $mods "SecondHandMod.dll") -Force
    Write-Host "Installed to: $mods\SecondHandMod.dll" -ForegroundColor Green
}
