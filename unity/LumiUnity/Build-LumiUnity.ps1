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
  Ergebnis: Build\Windows\LUMI und das Morgenlicht.exe   (DirectX 12; Vulkan: "LUMI und das Morgenlicht.exe" -force-vulkan)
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
function Find-Hub {
  $classic = "C:\Program Files\Unity Hub\Unity Hub.exe"
  if (Test-Path $classic) { return $classic }
  # Unity Hub 4 aus winget/Store ist ein MSIX-Paket unter WindowsApps
  $pkg = Get-AppxPackage -Name "UnityTechnologies.UnityHub" -ErrorAction SilentlyContinue | Select-Object -First 1
  if ($pkg) { $exe = Join-Path $pkg.InstallLocation "app\Unity Hub.exe"; if (Test-Path $exe) { return $exe } }
  return $null
}
function Step($t) { Write-Host ""; Write-Host "=== $t ===" -ForegroundColor Cyan }

# --- 1. Unity Hub ---
Step "1/5  Unity Hub"
$Hub = Find-Hub
if (-not $Hub) {
  winget install -e --id Unity.UnityHub --accept-package-agreements --accept-source-agreements
  $Hub = Find-Hub
  if (-not $Hub) { throw "Unity Hub konnte nicht installiert werden – bitte von unity.com/download installieren." }
}
# Unity Hub 4 hat keine Kommandozeile (--headless) mehr: Unity 6.0 LTS dann im Hub per Klick installieren.
$HubCli = $Hub -like "C:\Program Files\Unity Hub\*"

# --- 2. Unity-Editor (Unity 6.0 LTS) ---
Step "2/5  Unity 6 Editor"
$roots = @($EditorRoot, "C:\Program Files\Unity\Hub\Editor", "E:\Unity\Editor", "D:\Unity\Editor") | Select-Object -Unique
if (-not $UnityVersion) {
  # 6000.0.x (Unity 6.0 LTS) bevorzugen: dagegen ist der HDRP-Code geschrieben
  $installed = $roots | ForEach-Object { Get-ChildItem $_ -Directory -Filter "6000.*" -ErrorAction SilentlyContinue } |
    Where-Object { Test-Path (Join-Path $_.FullName "Editor\Unity.exe") } |
    Sort-Object { $_.Name -like "6000.0.*" }, { [version](($_.Name -replace '[a-z].*$', '')) } -Descending
  if ($installed) { $UnityVersion = $installed[0].Name; $EditorRoot = $installed[0].Parent.FullName }
}
if (-not $UnityVersion -and -not $HubCli) {
  Start-Process $Hub
  throw "Kein Unity 6 gefunden. Im Unity Hub: Installs -> Editor installieren -> Unity 6.0 LTS (6000.0.x) mit 'Windows Build Support (IL2CPP)', dann das Skript neu starten."
}
if ($HubCli -and $EditorRoot -ne "C:\Program Files\Unity\Hub\Editor") {
  New-Item -ItemType Directory -Force $EditorRoot | Out-Null
  & $Hub -- --headless install-path --set $EditorRoot | Out-Null
}
if (-not $UnityVersion) {
  $list = & $Hub -- --headless editors --releases 2>$null | Out-String
  $vers = [regex]::Matches($list, '6000\.0\.\d+f\d+') | ForEach-Object { $_.Value } | Sort-Object -Unique { [version](($_ -replace 'f.*$', '')) } -Descending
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
# Texte (6 Sprachen) – schnell, darum immer aktuell halten
if (Get-Command node -ErrorAction SilentlyContinue) {
  # über cmd: in PowerShell 5.1 würde Nodes Hinweis auf stderr bei ErrorActionPreference=Stop das Skript abbrechen
  Push-Location $Repo; cmd /c "node tools/export-i18n.mjs 2>nul"; Pop-Location
}

# --- 4. Pakete (HDRP, glTFast) ---
Step "4/5  Pakete installieren (HDRP, glTFast) – der erste Start dauert"
$log = Join-Path $Project "Logs"; New-Item -ItemType Directory -Force $log | Out-Null
$p = Start-Process $Unity -ArgumentList @("-batchmode", "-projectPath", "`"$Project`"", "-executeMethod", "Lumi.EditorTools.LumiSetup.BatchPackages", "-logFile", "`"$log\1-pakete.log`"") -PassThru; $null = $p.Handle; $p.WaitForExit()
if ($p.ExitCode -ne 0) { throw "Paket-Installation fehlgeschlagen (Log: Logs\1-pakete.log)" }

# --- 5. Grafik + Import + Build ---
Step "5/5  HDRP/DLSS einrichten, Level importieren$(if (-not $NoBuild) {', Spiel bauen'})"
$env:LUMI_ONLY = $Only
$env:LUMI_NOBUILD = $(if ($NoBuild) { "1" } else { "0" })
$p = Start-Process $Unity -ArgumentList @("-batchmode", "-quit", "-projectPath", "`"$Project`"", "-executeMethod", "Lumi.EditorTools.LumiSetup.BatchAll", "-logFile", "`"$log\2-build.log`"") -PassThru; $null = $p.Handle; $p.WaitForExit()
if ($p.ExitCode -ne 0) { throw "Einrichten/Build fehlgeschlagen (Log: Logs\2-build.log)" }

Write-Host ""
if ($NoBuild) { Write-Host "Fertig. Projekt im Unity Hub öffnen und auf Play drücken." -ForegroundColor Green }
else {
  Write-Host "Fertig:  $Project\Build\Windows\LUMI und das Morgenlicht.exe" -ForegroundColor Green
  Write-Host "Vulkan:  \"LUMI und das Morgenlicht.exe\" -force-vulkan"
}
