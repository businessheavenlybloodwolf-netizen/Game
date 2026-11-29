# Release der Unity-Fassung: Build (optional) → Installer (Inno Setup) → GitHub-Release „unity-v<version>“.
#   .\Release-LumiUnity.ps1 -Version 1.0.1            Version setzen, bauen, Installer, hochladen
#   .\Release-LumiUnity.ps1 -SkipBuild                vorhandenen Build verpacken und hochladen
#   .\Release-LumiUnity.ps1 -NoUpload                 nur Installer bauen (Installer\Output)
# Voraussetzungen: Inno Setup 6, GitHub CLI mit Anmeldung (gh auth login).
# Die Spiele aktualisieren sich danach selbst: LumiUpdater sucht das neueste Release mit Tag „unity-v…“.
param(
    [string]$Version,
    [switch]$SkipBuild,
    [switch]$NoUpload,
    [string]$Repo = "businessheavenlybloodwolf-netizen/Game",
    [string]$EditorRoot = "E:\"
)
$ErrorActionPreference = "Stop"
$proj = $PSScriptRoot
$vf = Join-Path $proj "version.txt"
if ($Version) { Set-Content -Path $vf -Value $Version -Encoding ascii }
$Version = (Get-Content $vf -Raw).Trim()
Write-Host "LUMI $Version" -ForegroundColor Cyan

if (-not $SkipBuild) {
    & (Join-Path $proj "Build-LumiUnity.ps1") -EditorRoot $EditorRoot -SkipExport
    if ($LASTEXITCODE -and $LASTEXITCODE -ne 0) { throw "Build fehlgeschlagen" }
}
$exe = Join-Path $proj "Build\Windows\LUMI und das Morgenlicht.exe"
if (-not (Test-Path $exe)) { throw "Kein Build gefunden: $exe" }

# Installer
$iscc = @("$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe", "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe", "$env:ProgramFiles\Inno Setup 6\ISCC.exe") | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc) { throw "Inno Setup 6 nicht gefunden (winget install JRSoftware.InnoSetup)" }
$out = Join-Path $proj "Installer\Output"
Remove-Item "$out\LUMI-und-das-Morgenlicht-Setup-$Version*" -ErrorAction SilentlyContinue
Write-Host "Installer wird gebaut (dauert einige Minuten) …"
& $iscc /Q "/DAppVersion=$Version" (Join-Path $proj "Installer\Lumi.iss")
if ($LASTEXITCODE -ne 0) { throw "Inno Setup fehlgeschlagen ($LASTEXITCODE)" }
$files = Get-ChildItem $out -Filter "LUMI-und-das-Morgenlicht-Setup-$Version*" | Sort-Object Name
$files | ForEach-Object { "{0,8:N0} MB  {1}" -f ($_.Length / 1MB), $_.Name }
if ($files | Where-Object { $_.Length -ge 2GB }) { throw "Eine Datei ist größer als 2 GB – GitHub nimmt sie nicht an" }
if ($NoUpload) { Write-Host "Fertig (ohne Upload): $out" -ForegroundColor Green; return }

# GitHub-Release
$gh = (Get-Command gh -ErrorAction SilentlyContinue).Source
if (-not $gh) { $gh = "$env:ProgramFiles\GitHub CLI\gh.exe" }
& $gh auth status *> $null
if ($LASTEXITCODE -ne 0) { throw "GitHub CLI ist nicht angemeldet – einmal 'gh auth login' ausführen" }
$tag = "unity-v$Version"
$notes = @"
LUMI und das Morgenlicht – Unity-Fassung $Version (Windows 10/11, 64 Bit, DirectX 12).

**Installation:** alle Dateien ``LUMI-und-das-Morgenlicht-Setup-$Version*`` in denselben Ordner laden und ``LUMI-und-das-Morgenlicht-Setup-$Version.exe`` starten (die .bin-Teile gehören dazu).
**Update:** Das Spiel sucht beim Start selbst nach neuen Versionen (Hauptmenü → „Update installieren“, abschaltbar unter Einstellungen → Spiel).
Spielstände bleiben bei Updates erhalten.
"@
& $gh release create $tag @($files.FullName) --repo $Repo --title "LUMI und das Morgenlicht $Version" --notes $notes
if ($LASTEXITCODE -ne 0) { throw "Release konnte nicht angelegt werden" }
Write-Host "Veröffentlicht: https://github.com/$Repo/releases/tag/$tag" -ForegroundColor Green
