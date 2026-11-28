<#
  Lumi – Unity-Fassung auf einem Windows-PC einrichten und bauen.
  Aufruf (PowerShell im Ordner unity\LumiUnity):
      powershell -ExecutionPolicy Bypass -File .\Build-LumiUnity.ps1
  Optionen:
      -UnityVersion 6000.0.58f1   bestimmte Unity-6-Version (Standard: installierte, sonst neueste 6000.x vom Hub)
      -EditorRoot E:\Unity\Editor  Unity-Editoren auf ein anderes Laufwerk installieren (wenig Platz auf C:)
      -Only "W0_Reich,W0_0"        nur diese Level importieren (schneller Test)
      -SkipExport                  Export aus dem Web-Spiel überspringen
      -NoBuild                     nur einrichten + importieren, keine .exe
  Ergebnis: Build\Windows\Lumi.exe   (DirectX 12; Vulkan: Lumi.exe -force-vulkan)
#>
param(
  [string]$UnityVersion = "",
  [string]$EditorRoot = "C:\Program Files\Unity\Hub\Editor",
  [string]$Only = "",
  [switch]$SkipExport,
  [switch]$NoBuild
)
$ErrorActionPreference = "Stop"
$Project = $PSScriptRoot
$Repo = Resolve-Path (Join-Path $PSScriptRoot "..\..")
$Hub = "C:\Program Files\Unity Hub\Unity Hub.exe"
function Step($t) { Write-Host ""; Write-Host "=== $t ===" -ForegroundColor Cyan }

# --- 1. Unity Hub ---
Step "1/5  Unity Hub"
if (-not (Test-Path $Hub)) {
  winget install -e --id Unity.UnityHub --accept-package-agreements --accept-source-agreements
  if (-not (Test-Path $Hub)) { throw "Unity Hub konnte nicht installiert werden – bitte von unity.com/download installieren." }
}

# --- 2. Unity-Editor (Unity 6) ---
Step "2/5  Unity 6 Editor"
if ($EditorRoot -ne "C:\Program Files\Unity\Hub\Editor") {
  New-Item -ItemType Directory -Force $EditorRoot | Out-Null
  & $Hub -- --headless install-path --set $EditorRoot | Out-Null
}
if (-not $UnityVersion) {
  $installed = Get-ChildItem $EditorRoot -Directory -Filter "6000.*" -ErrorAction SilentlyContinue | Sort-Object { [version](($_.Name -replace '[a-z].*$', '')) } -Descending
  if ($installed) { $UnityVersion = $installed[0].Name }
}
if (-not $UnityVersion) {
  $list = & $Hub -- --headless editors --releases 2>$null | Out-String
  $vers = [regex]::Matches($list, '6000\.\d+\.\d+f\d+') | ForEach-Object { $_.Value } | Sort-Object -Unique { [version](($_ -replace 'f.*$', '')) } -Descending
  if (-not $vers) { throw "Keine Unity-6-Version im Hub gefunden. Bitte im Unity Hub unter 'Installs' Unity 6 installieren und das Skript neu starten." }
  $UnityVersion = $vers[0]
}
$Unity = Join-Path $EditorRoot "$UnityVersion\Editor\Unity.exe"
if (-not (Test-Path $Unity)) {
  Write-Host "Installiere Unity $UnityVersion (Windows-Build-Unterstützung ist enthalten) …"
  & $Hub -- --headless install --version $UnityVersion
  if (-not (Test-Path $Unity)) { throw "Unity $UnityVersion wurde nicht installiert. Im Unity Hub unter 'Installs' manuell installieren." }
}
Write-Host "Unity: $Unity"

# --- Lizenz ---
$licenseFiles = @("C:\ProgramData\Unity\Unity_lic.ulf") + (Get-ChildItem "$env:LOCALAPPDATA\Unity\licenses" -Filter *.xml -ErrorAction SilentlyContinue | ForEach-Object FullName)
if (-not ($licenseFiles | Where-Object { $_ -and (Test-Path $_) })) {
  Write-Host ""
  Write-Host "Unity braucht einmalig eine (kostenlose) Lizenz:" -ForegroundColor Yellow
  Write-Host "  Unity Hub öffnen -> anmelden -> Einstellungen (Zahnrad) -> Lizenzen -> 'Lizenz hinzufügen' -> 'Kostenlose Personal-Lizenz'."
  Start-Process $Hub
  Read-Host "Danach hier Enter drücken"
}

# --- 3. Export aus dem Web-Spiel ---
if (-not $SkipExport -and -not (Test-Path (Join-Path $Repo "unreal\LumiUE\Import\Models"))) {
  Step "3/5  Level aus dem Web-Spiel exportieren (Node.js)"
  Push-Location $Repo
  if (-not (Test-Path "node_modules")) { npm install }
  npx playwright install chromium
  npm run export:unreal
  if ($LASTEXITCODE -ne 0) { throw "Export fehlgeschlagen" }
  Pop-Location
} else { Step "3/5  Export vorhanden" }

# --- 4. Pakete (HDRP, glTFast) ---
Step "4/5  Pakete installieren (HDRP, glTFast) – der erste Start dauert"
$log = Join-Path $Project "Logs"; New-Item -ItemType Directory -Force $log | Out-Null
$p = Start-Process $Unity -ArgumentList @("-batchmode", "-projectPath", "`"$Project`"", "-executeMethod", "Lumi.EditorTools.LumiSetup.BatchPackages", "-logFile", "`"$log\1-pakete.log`"") -Wait -PassThru
if ($p.ExitCode -ne 0) { throw "Paket-Installation fehlgeschlagen (Log: Logs\1-pakete.log)" }

# --- 5. Grafik + Import + Build ---
Step "5/5  HDRP/DLSS einrichten, Level importieren$(if (-not $NoBuild) {', Lumi.exe bauen'})"
$env:LUMI_ONLY = $Only
$env:LUMI_NOBUILD = $(if ($NoBuild) { "1" } else { "0" })
$p = Start-Process $Unity -ArgumentList @("-batchmode", "-quit", "-projectPath", "`"$Project`"", "-executeMethod", "Lumi.EditorTools.LumiSetup.BatchAll", "-logFile", "`"$log\2-build.log`"") -Wait -PassThru
if ($p.ExitCode -ne 0) { throw "Einrichten/Build fehlgeschlagen (Log: Logs\2-build.log)" }

Write-Host ""
if ($NoBuild) { Write-Host "Fertig. Projekt im Unity Hub öffnen und auf Play drücken." -ForegroundColor Green }
else {
  Write-Host "Fertig:  $Project\Build\Windows\Lumi.exe" -ForegroundColor Green
  Write-Host "Vulkan:  Lumi.exe -force-vulkan"
}
