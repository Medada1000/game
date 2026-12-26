# build_msc.ps1 - сборка всех модов проекта под My Summer Car и установка в Mods.
# Использование: powershell -File build_msc.ps1 [-Install]

param(
    [string]$GameDir = "D:\SteamLibrary\steamapps\common\My Summer Car",
    [switch]$Install
)

$ErrorActionPreference = "Stop"

$managed = Join-Path $GameDir "mysummercar_Data\Managed"
if (-not (Test-Path $managed)) { throw "Managed folder not found: $managed" }

$csc = "C:\Program Files\Microsoft Visual Studio\2022\Community\MSBuild\Current\Bin\Roslyn\csc.exe"
if (-not (Test-Path $csc)) { throw "csc.exe not found: $csc" }

$refs = @(
    "mscorlib.dll", "System.dll", "System.Core.dll",
    "UnityEngine.dll", "UnityEngine.UI.dll",
    "PlayMaker.dll", "MSCLoader.dll", "Assembly-CSharp.dll"
)

# имя сборки -> путь к исходнику
$targets = @(
    @{ Name = "HudMover";       Src = "src\HudMoverMod.cs" },
    @{ Name = "SecondHandMod";  Src = "SecondHandMod\src\SecondHandMod.cs" },
    @{ Name = "RadioReplacer";  Src = "RadioReplacer\src\RadioMod.cs" }
)

$dist = Join-Path $PSScriptRoot "dist"
if (-not (Test-Path $dist)) { New-Item -ItemType Directory -Path $dist | Out-Null }

foreach ($t in $targets) {
    $src = Join-Path $PSScriptRoot $t.Src
    if (-not (Test-Path $src)) { Write-Host "  MISSING: $src" -ForegroundColor Red; continue }

    $dll = Join-Path $dist ($t.Name + ".dll")
    $args = New-Object System.Collections.Generic.List[string]
    $args.Add("/nologo"); $args.Add("/noconfig"); $args.Add("/target:library")
    $args.Add("/nostdlib+"); $args.Add("/langversion:6"); $args.Add("/optimize+")
    $args.Add("/out:$dll")
    foreach ($r in $refs) {
        $p = Join-Path $managed $r
        if (Test-Path $p) { $args.Add("/reference:$p") }
    }
    $args.Add($src)

    Write-Host "Building $($t.Name)..." -ForegroundColor Cyan
    & $csc $args.ToArray()
    if ($LASTEXITCODE -ne 0) { throw "Compilation failed: $($t.Name)" }
    Write-Host "  OK: $dll" -ForegroundColor Green
}

if ($Install) {
    $mods = Join-Path $GameDir "Mods"
    foreach ($t in $targets) {
        $dll = Join-Path $dist ($t.Name + ".dll")
        if (Test-Path $dll) {
            Copy-Item -LiteralPath $dll -Destination (Join-Path $mods ($t.Name + ".dll")) -Force
            Write-Host "  Installed: $($t.Name).dll" -ForegroundColor Green
        }
    }
}
