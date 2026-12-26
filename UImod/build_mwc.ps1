# build_mwc.ps1 - build HUD Mover against My Winter Car assemblies and install it.
# Requires MSCLoader already installed into the MWC game folder.

param(
    [string]$GameDir = "D:\SteamLibrary\steamapps\common\My Winter Car",
    [string]$OutDir  = "c:\Users\Admin\Desktop\UImod\dist",
    [switch]$Install
)

$ErrorActionPreference = "Stop"

$src     = Join-Path $PSScriptRoot "src\HudMoverMod.cs"
$managed = Join-Path $GameDir "mywintercar_Data\Managed"

if (-not (Test-Path $managed)) { throw "Managed folder not found: $managed" }
if (-not (Test-Path $src))     { throw "Source not found: $src" }

$csc = "C:\Program Files\Microsoft Visual Studio\2022\Community\MSBuild\Current\Bin\Roslyn\csc.exe"
if (-not (Test-Path $csc)) { throw "csc.exe not found: $csc" }

$refs = @(
    "mscorlib.dll", "System.dll", "System.Core.dll",
    "UnityEngine.dll", "UnityEngine.UI.dll",
    "PlayMaker.dll", "MSCLoader.dll", "Assembly-CSharp.dll"
)

if (-not (Test-Path $OutDir)) { New-Item -ItemType Directory -Path $OutDir | Out-Null }
$dll = Join-Path $OutDir "HudMover.dll"

$a = New-Object System.Collections.Generic.List[string]
$a.Add("/nologo"); $a.Add("/noconfig"); $a.Add("/target:library")
$a.Add("/nostdlib+"); $a.Add("/langversion:6"); $a.Add("/optimize+")
$a.Add("/platform:anycpu"); $a.Add("/out:$dll")
foreach ($r in $refs) {
    $p = Join-Path $managed $r
    if (Test-Path $p) { $a.Add("/reference:$p") }
    else { Write-Host "  skip missing: $r" -ForegroundColor DarkYellow }
}
$a.Add($src)

Write-Host "Compiling against My Winter Car..." -ForegroundColor Cyan
& $csc $a.ToArray()
if ($LASTEXITCODE -ne 0) { throw "Compilation failed (exit $LASTEXITCODE)" }
Write-Host "Built: $dll" -ForegroundColor Green

if ($Install) {
    $mods = Join-Path $GameDir "Mods"
    Copy-Item -LiteralPath $dll -Destination (Join-Path $mods "HudMover.dll") -Force
    Write-Host "Installed to: $mods\HudMover.dll" -ForegroundColor Green
}
