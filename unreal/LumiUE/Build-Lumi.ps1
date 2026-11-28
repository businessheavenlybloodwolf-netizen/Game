<#
  Lumi – komplette Unreal-Fassung auf einem Windows-PC bauen.
  Aufruf (PowerShell im Ordner unreal\LumiUE):
      powershell -ExecutionPolicy Bypass -File .\Build-Lumi.ps1
  Optionen:
      -Engine "D:\Epic\UE_5.5"   Pfad zur Unreal Engine (Standard: neueste unter "C:\Program Files\Epic Games\UE_5.*")
      -Only "W0_Reich,W0_0"      nur diese Level importieren (schneller Test)
      -SkipExport                Export aus dem Web-Spiel überspringen (Import\ ist schon da)
      -SkipImport                Import in Unreal überspringen
      -NoPackage                 nur kompilieren + importieren, keine .exe packen
      -Nanite                    Nanite für die Szenerie
  Ergebnis: Packaged\Windows\Lumi.exe  (DirectX 12; mit "-vulkan" startet sie unter Vulkan)
#>
param(
  [string]$Engine = "",
  [string]$Only = "",
  [switch]$SkipExport,
  [switch]$SkipImport,
  [switch]$NoPackage,
  [switch]$Nanite
)
$ErrorActionPreference = "Stop"
$Project = Join-Path $PSScriptRoot "LumiUE.uproject"
$Repo = Resolve-Path (Join-Path $PSScriptRoot "..\..")

function Step($t) { Write-Host ""; Write-Host "=== $t ===" -ForegroundColor Cyan }

# --- Engine finden ---
if (-not $Engine) {
  $cands = Get-ChildItem "C:\Program Files\Epic Games" -Directory -Filter "UE_5.*" -ErrorAction SilentlyContinue | Sort-Object Name -Descending
  if ($cands) { $Engine = $cands[0].FullName }
}
if (-not $Engine -or -not (Test-Path "$Engine\Engine\Binaries\Win64\UnrealEditor-Cmd.exe")) {
  throw "Unreal Engine 5.4/5.5 nicht gefunden. Bitte mit -Engine 'Pfad\zu\UE_5.5' angeben."
}
$Ver = Split-Path $Engine -Leaf
Write-Host "Engine: $Engine"
$EditorCmd = "$Engine\Engine\Binaries\Win64\UnrealEditor-Cmd.exe"
$BuildBat = "$Engine\Engine\Build\BatchFiles\Build.bat"
$RunUAT = "$Engine\Engine\Build\BatchFiles\RunUAT.bat"

# EngineAssociation an die gefundene Version anpassen (5.4 / 5.5 / …)
$num = $Ver -replace "UE_", ""
(Get-Content $Project -Raw) -replace '"EngineAssociation": "[^"]*"', "`"EngineAssociation`": `"$num`"" | Set-Content $Project -Encoding UTF8

# --- 1. Export aus dem Web-Spiel ---
if (-not $SkipExport) {
  Step "1/4  Level aus dem Web-Spiel exportieren (Node.js)"
  Push-Location $Repo
  if (-not (Test-Path "node_modules")) { npm install }
  npx playwright install chromium
  npm run export:unreal
  if ($LASTEXITCODE -ne 0) { throw "Export fehlgeschlagen" }
  Pop-Location
}

# --- 2. C++ kompilieren ---
Step "2/4  C++-Code kompilieren (Visual Studio 2022)"
& $BuildBat LumiUEEditor Win64 Development "-Project=$Project" -WaitMutex -NoHotReload
if ($LASTEXITCODE -ne 0) { throw "Kompilieren fehlgeschlagen – Visual Studio 2022 mit 'Spieleentwicklung mit C++' installiert?" }

# --- 3. Import in Unreal ---
if (-not $SkipImport) {
  Step "3/4  glTF-Szenerie und Modelle importieren (dauert beim ersten Mal lange)"
  $env:LUMI_ONLY = $Only
  $env:LUMI_NANITE = $(if ($Nanite) { "1" } else { "0" })
  $script = Join-Path $PSScriptRoot "Content\Python\import_lumi.py"
  & $EditorCmd $Project -run=pythonscript -script="$script" -unattended -nop4 -nosplash -stdout -FullStdOutLogOutput
  if ($LASTEXITCODE -ne 0) { throw "Import fehlgeschlagen (Log: Saved\Logs\LumiUE.log)" }
}

# --- 4. Packen ---
if (-not $NoPackage) {
  Step "4/4  Spiel packen (Shipping, DirectX 12 + Vulkan)"
  $out = Join-Path $PSScriptRoot "Packaged"
  & $RunUAT BuildCookRun "-project=$Project" -noP4 -platform=Win64 -clientconfig=Shipping -build -cook -stage -pak -iostore -archive "-archivedirectory=$out" -prereqs -utf8output
  if ($LASTEXITCODE -ne 0) { throw "Packen fehlgeschlagen" }
  Write-Host ""
  Write-Host "Fertig:  $out\Windows\LumiUE.exe" -ForegroundColor Green
  Write-Host "Vulkan:  $out\Windows\LumiUE.exe -vulkan"
} else {
  Write-Host ""
  Write-Host "Fertig. Projekt öffnen: $Project  (Alt+P = Spielen)" -ForegroundColor Green
}
