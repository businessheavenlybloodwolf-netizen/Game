# Lumi in Unity 6 (HDRP) – mit DLSS, DLAA, FSR 2 und Raytracing

Diese Fassung baut Lumi mit **Unity 6** und der **High Definition Render Pipeline** als Windows-**.exe**:

- **DirectX 12** (Standard) und **Vulkan** (`Lumi.exe -force-vulkan`)
- **NVIDIA DLSS** und **DLAA**: in Unity eingebaut, kein Plugin nötig
- **AMD FSR 2** (läuft auf jeder Grafikkarte) und Unitys **STP**
- **Raytracing** für globale Beleuchtung, Reflexionen und Umgebungsverdeckung (DX12, RTX/RX 6000+)
- volumetrischer Nebel, physikalischer Himmel, weiche Schatten

**Frame Generation gibt es in Unity nicht.** Unity hat DLSS Frame Generation nicht eingebaut. Wer sie will, hat zwei Wege:
die Unreal-Fassung (`unreal/LumiUE`) oder ein Zusatzprogramm wie **Lossless Scaling** bzw. **NVIDIA Smooth Motion** im Treiber.

Die Welten kommen 1:1 aus dem Web-Spiel. Das ist derselbe Export wie für Unreal (`npm run export:unreal`): 64 Level als glTF plus Spieldaten.

## Was geprüft ist und was nicht

- **Kompiliert:** Der ganze C#-Code (Spiel und Editor-Einrichtung) wurde gegen Unitys Bibliotheken kompiliert, fehlerfrei,
  mit und ohne HDRP (`tools/unity-check`). Die HDRP-Schnittstellen (DLSS, FSR 2, Nebel, Himmel, Raytracing) sind
  Feld für Feld aus Unitys Quellcode übernommen.
- **Getestet:**
  - Der JSON-Leser liest alle 64 Level-Dateien korrekt.
  - Die Achsen-Umrechnung stimmt mit glTFast überein (glTFast spiegelt X genauso).
- **In Unity 6.0 LTS (6000.0.85f2) gebaut und gestartet** (Windows 11, RTX 5070, DirectX 12): Pakete, HDRP-Einrichtung,
  Import aller 64 Level und `Lumi.exe` laufen durch, **0 Fehler** im Build. Im Spiel geprüft (Screenshots): Himmel,
  Nebel, Anzeige, Raytracing-GI aktiv. Spielgefühl (Springen, Kamera, Levelwechsel) ist noch nicht durchgespielt.
- **Nehmen: Unity 6.0 LTS (6000.0.x).** Neuere 6.x-Reihen sind nicht geprüft.
- **glTFast liegt eingebettet** in `Packages/com.unity.cloud.gltfast` (6.21.0) mit einer Korrektur in
  `Runtime/Shader/Includes/Normal.cginc`: `tex2D()` → `SAMPLE_TEXTURE2D()`, sonst lassen sich die Raytracing-Pässe
  der glTF-Materialien nicht kompilieren („Opcode Sample not valid in shader model lib_6_3(closesthit)“).
- **Diagnose:** `Lumi.exe -lumi-diag bild.png` macht nach 8 s Screenshots (normal, Himmel, ohne Nebel), schreibt die
  wirksamen Grafikwerte (Himmel, Nebel, Belichtung, Raytracing, Sonne) ins Log und beendet sich.

## Einrichten (ein Befehl)

```powershell
git clone <dein Repo> Lumi
cd Lumi
git checkout ccr-6b1b0aff-ccetnj
cd unity\LumiUnity
powershell -ExecutionPolicy Bypass -File .\Build-LumiUnity.ps1
```

Das Skript macht Folgendes:

1. installiert den **Unity Hub** (winget) und **Unity 6**
2. fragt einmal nach der **kostenlosen Unity-Lizenz**: Hub → anmelden → Einstellungen → Lizenzen → Personal
3. exportiert die Level aus dem Web-Spiel (Node.js nötig, ca. 30–60 min)
4. installiert **HDRP** und **glTFast**
5. richtet HDRP ein (DLSS/FSR 2/STP, Raytracing, DX12 + Vulkan), importiert die Level und baut `Build\Windows\Lumi.exe`

Schneller Test mit zwei Leveln: `.\Build-LumiUnity.ps1 -Only "W0_Reich,W0_0" -NoBuild`. Danach das Projekt im Hub öffnen und auf **Play** drücken.
Alles geht auch von Hand über das Menü **Lumi** im Editor (Schritte 1–4).

Voraussetzungen: Windows 10/11, **Node.js 20+**, **Git**, ca. **30 GB** frei. Für DLSS eine **NVIDIA RTX**-Karte.

**Unity Hub 4 (Microsoft Store/winget)** hat keine Kommandozeile mehr: Unity 6.0 LTS dann im Hub per Klick installieren
(Installs → Editor installieren → Unity 6.0 LTS, Modul „Windows Build Support“). Wenig Platz auf C:? Im Hub unter
Einstellungen → Installs *beide* Orte (Installation **und** Downloads) auf ein anderes Laufwerk legen – der Installer
wird vor dem Start in den Download-Ordner kopiert. Dann z. B. `.\Build-LumiUnity.ps1 -EditorRoot E:\`.

## Steuerung

| | Tastatur/Maus | Controller |
|---|---|---|
| Laufen / Kamera | WASD / Maus | linker / rechter Stick |
| Springen, Doppelsprung | Leertaste | A |
| Drehung | linke Maustaste / J | X |
| Stampfen (in der Luft) | Umschalt / C | B, LT |
| Röhre betreten / sprechen | E | Y |
| Pause | Esc | Start |
| Upscaling wechseln | F2 | Back |
| Grafik-Info + FPS | F3 | |
| Raytracing an/aus | F4 | |
| Beenden | F10 | |

**Upscaling-Regel** (wie im Web-Spiel): Bis 1080p wird in voller Auflösung gerendert, mit **DLAA**. Darüber wird aus
1080p hochskaliert: mit **DLSS** auf RTX-Karten, sonst mit **FSR 2**. F2 schaltet weiter durch:
Auto → DLAA → DLSS Qualität / Ausgewogen / Leistung → FSR 2 → STP → Nativ.

## Aufbau

```
unity/LumiUnity/
  Build-LumiUnity.ps1          Unity installieren → Export → Pakete → Einrichten/Import → Lumi.exe
  Packages/manifest.json       glTFast, NVIDIA-Modul (HDRP wird passend zur Editor-Version nachinstalliert)
  ProjectSettings/InputManager.asset   Tastatur-, Maus- und Controller-Achsen
  Assets/Lumi/Scripts/
    LumiUtil.cs       Umrechnung Web → Unity (X gespiegelt, wie glTFast), JSON-Leser, Spielstand
    LumiGame.cs       startet von selbst, baut jedes Level aus den Daten, Regeln, Levelwechsel, Anzeige, Pause
    LumiPlayer.cs     Lumi mit der Physik aus src/player.js (feste 1/120-s-Schritte, Coyote-Zeit, Sprungpuffer, …)
    LumiCamera.cs     Verfolger-Kamera mit Wand-Ausweichen
    LumiActors.cs     Funken, Herzen, Mondsteine, Schlüssel, Ziel, Kontrollpunkte, Röhren/Tore, Plattformen
                      (bewegt, bröckelnd, blinkend, unsichtbar), Trampoline, Aufwinde, Geysire, Feuerstangen,
                      Wasser-/Lava-Senken, Gegner, Kisten, Stampf-Punkte, Figuren, Boss
    LumiGraphics.cs   DLSS / DLAA / FSR 2 / STP / TAA, Raytracing, Himmel/Nebel/GI-Volume
    LumiInput.cs      Eingabe
  Assets/Lumi/Editor/LumiSetup.cs   Menü "Lumi": Pakete, HDRP-Einrichtung, Level-Import, Build
tools/unity-check/    Compiler-Prüfung ohne Unity (dotnet build)
```

## Phase 2 (wie bei Unreal)

Boss-Angriffsmuster, Quests und Laden, Zwischensequenzen, Musik und Sounds (Export der Web-Audio als WAV nach
`Resources/Audio`), Wasser-Shader, Gras, Partikel, Lumi-Animationen, Hauptmenü und Weltkarte, 6 Sprachen.

## Mit Claude auf deinem PC weitermachen

In der Claude-Desktop-App unter **Einstellungen → Claude Code → Remote Control** den Repo-Ordner freigeben und schreiben:
**„Mein PC ist verbunden, bau die Unity-Version."** Dann führe ich das Skript aus, behebe Fehler und teste das Spiel.
