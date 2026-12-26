# build.ps1 - build HUD Mover for My Summer Car (MSCLoader 1.2)
# Compiles src\HudMoverMod.cs into dist\HudMover.dll using Roslyn csc.exe
# and the game's own assemblies as references (incl. mscorlib, as MSC mods do).

param(
    [string]$GameDir = "D:\SteamLibrary\steamapps\common\My Summer Car",
    [string]$OutDir  = "c:\Users\Admin\Desktop\UImod\dist",
    [switch]$Install
)

$ErrorActionPreference = "Stop"

$src     = Join-Path $PSScriptRoot "src\HudMoverMod.cs"
$managed = Join-Path $GameDir "mysummercar_Data\Managed"

if (-not (Test-Path $managed)) { throw "Managed folder not found: $managed" }
if (-not (Test-Path $src))     { throw "Source not found: $src" }

# --- locate csc.exe (Roslyn) ---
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
Write-Host "csc: $csc" -ForegroundColor Cyan

# --- references from the game ---
$refs = @(
    "mscorlib.dll",
    "System.dll",
    "System.Core.dll",
    "UnityEngine.dll",
    "UnityEngine.UI.dll",
    "PlayMaker.dll",
    "MSCLoader.dll",
    "Assembly-CSharp.dll"
)

if (-not (Test-Path $OutDir)) { New-Item -ItemType Directory -Path $OutDir | Out-Null }
$dll = Join-Path $OutDir "HudMover.dll"

$compilerArgs = New-Object System.Collections.Generic.List[string]
$compilerArgs.Add("/nologo")
$compilerArgs.Add("/noconfig")
$compilerArgs.Add("/target:library")
$compilerArgs.Add("/nostdlib+")
$compilerArgs.Add("/langversion:6")
$compilerArgs.Add("/optimize+")
$compilerArgs.Add("/platform:anycpu")
$compilerArgs.Add("/out:$dll")

foreach ($r in $refs) {
    $p = Join-Path $managed $r
    if (Test-Path $p) { $compilerArgs.Add("/reference:$p") }
    else { Write-Host "  skip missing reference: $r" -ForegroundColor DarkYellow }
}

$compilerArgs.Add("/lib:$managed")
$compilerArgs.Add($src)

Write-Host "Compiling..." -ForegroundColor Cyan
& $csc $compilerArgs.ToArray()
if ($LASTEXITCODE -ne 0) { throw "Compilation failed (exit $LASTEXITCODE)" }

Write-Host "Built: $dll" -ForegroundColor Green

if ($Install) {
    $mods = Join-Path $GameDir "Mods"
    Copy-Item -LiteralPath $dll -Destination (Join-Path $mods "HudMover.dll") -Force
    Write-Host "Installed to: $mods\HudMover.dll" -ForegroundColor Green
}

