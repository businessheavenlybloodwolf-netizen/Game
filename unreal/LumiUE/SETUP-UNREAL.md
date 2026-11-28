# Lumi in Unreal Engine 5 – Einrichtung auf deinem PC

Dieses Projekt ist die Unreal-Engine-5-Fassung von Lumi: eine echte Windows-**.exe** mit **DirectX 12** (Standard) und **Vulkan**,
**Lumen** (globale Beleuchtung und Reflexionen mit Hardware-Raytracing), **Nanite** (optional), **TSR** und, mit den
NVIDIA-Plugins, **DLSS**, **DLAA**, **Frame Generation** und **Reflex**.

Die Welten werden **nicht neu gebaut**. Sie kommen 1:1 aus dem Web-Spiel: Ein Export-Skript startet das Spiel, holt jedes Level
(alle 8 Reiche, 40 Herausforderungs-Sublevel, 8 Bosse, 8 Bonus-Level) als 3D-Modell (glTF) plus Spieldaten (JSON) heraus,
und Unreal baut daraus das Level.

> **Ehrlicher Stand:** Der C++-Code wurde hier ohne Unreal Engine geschrieben, also **noch nie kompiliert oder gestartet**.
> Beim ersten Bauen auf deinem PC kann es kleine Compiler-Fehler geben. Wenn dein PC mit dieser Claude-Sitzung verbunden ist
> (Remote Control, siehe unten), kann ich sie direkt beheben und alles bis zur fertigen .exe durchziehen.

---

## 1. Was du installieren musst (einmalig)

| Programm | Wozu | Wo |
|---|---|---|
| **Epic Games Launcher → Unreal Engine 5.5** (5.4 geht auch) | die Engine | epicgames.com → Launcher → Unreal Engine → Bibliothek → „+" |
| **Visual Studio 2022 Community** mit der Arbeitslast **„Spieleentwicklung mit C++"** und dem **Windows 10/11 SDK** | C++ kompilieren | visualstudio.microsoft.com |
| **Node.js 20 oder neuer** | Export aus dem Web-Spiel | nodejs.org |
| **Git** | Projekt holen | git-scm.com |
| *(optional)* **NVIDIA DLSS-Plugin für UE 5.5** (DLSS, DLAA, Frame Generation, Reflex) | RTX-Funktionen | developer.nvidia.com/rtx/dlss/get-started → „Unreal Engine Plugin" |

Speicherplatz: ca. **4 GB** für den Export, **20–40 GB** für das Unreal-Projekt mit Cache und gepacktem Spiel.

### DLSS / DLAA / Frame Generation einbauen (optional, nur RTX-Karten)
1. Das NVIDIA-Plugin-ZIP für deine Engine-Version herunterladen.
2. Die Ordner `DLSS`, `StreamlineCore`, `StreamlineDLSSG`, `StreamlineReflex` (die Namen können je nach Version leicht abweichen) nach
   `unreal\LumiUE\Plugins\` kopieren.
3. In `LumiUE.uproject` bei diesen Plugins `"Enabled": false` auf `true` setzen.

Ohne Plugin läuft alles genauso, nur mit Unreals eigenem **TSR**-Upscaler statt DLSS. Das Spiel merkt selbst, was vorhanden ist.

---

## 2. Alles auf einmal bauen

```powershell
git clone <dein Repo> Lumi
cd Lumi
git checkout ccr-6b1b0aff-ccetnj
cd unreal\LumiUE
powershell -ExecutionPolicy Bypass -File .\Build-Lumi.ps1
```

Das Skript macht vier Schritte:

1. **Export** (`npm run export:unreal`): alle 64 Level → `Import\*.glb` + `Content\Lumi\Data\*.json` (ca. 30–60 min)
2. **Kompilieren** des C++-Moduls (`LumiUEEditor`)
3. **Import** der glb-Dateien in Unreal (Python im Editor, ohne Fenster). Kollision = exakte Oberfläche. Beim ersten Mal dauert das lange (Shader!)
4. **Packen** → `Packaged\Windows\LumiUE.exe`

Schneller Test mit nur zwei Leveln:

```powershell
.\Build-Lumi.ps1 -Only "W0_Reich,W0_0" -NoPackage
```

Danach `LumiUE.uproject` doppelklicken → **Alt+P** spielt im Editor.

Starten mit **Vulkan**: `LumiUE.exe -vulkan`. Ohne Parameter wird DirectX 12 genutzt.

---

## 3. Steuerung

| | Tastatur/Maus | Controller |
|---|---|---|
| Laufen | WASD / Pfeile | linker Stick |
| Kamera | Maus | rechter Stick |
| Springen / Doppelsprung | Leertaste | A / Kreuz |
| Drehung (Angriff, bremst Fall) | linke Maustaste / J | X / Quadrat |
| Stampfen (in der Luft) | Umschalt / C | B / Kreis, LT |
| Röhre betreten / sprechen | E | Y / Dreieck |
| Pause | Esc | Start |
| Upscaling wechseln | F2 | Select |
| Frame Generation an/aus | F3 | |
| Raytracing an/aus | F4 | |
| Beenden | F10 | |

### Upscaling-Regel (wie im Web-Spiel)
- **Automatisch** (Standard): bis 1080p wird in voller Auflösung gerendert, mit **DLAA** (oder TSR). Darüber wird mit
  **DLSS** (oder TSR) aus 1080p hochskaliert. Bei 1440p sind das 75 %, bei 4K 50 %.
- Außerdem wählbar: DLAA, DLSS Qualität / Ausgewogen / Leistung, TSR, Nativ.
- **Frame Generation** braucht eine RTX-40/50-Karte und das Streamline-Plugin.
- **Raytracing**: Lumen nutzt Hardware-Raytracing, wenn die Karte es kann (RTX, RX 6000+). Sonst nutzt es Software-Tracing.

---

## 4. Wie das Projekt aufgebaut ist

```
unreal/LumiUE/
  LumiUE.uproject              Projekt (Plugins: Enhanced Input, glTF/Interchange, Python, NVIDIA optional)
  Build-Lumi.ps1               Export → Kompilieren → Import → Packen
  Config/DefaultEngine.ini     DX12 Standard + Vulkan SM6, Lumen + HW-Raytracing, Virtual Shadow Maps, TSR
  Config/DefaultGame.ini       Packen (Shipping, Pak/IoStore), JSON-Daten werden mitgeliefert
  Content/Python/import_lumi.py   Editor-Import der glTF-Dateien
  Content/Lumi/Data/*.json     Spieldaten aller Level (aus dem Web-Spiel exportiert)
  Import/                      glTF-Export (nicht im Git, wird erzeugt)
  Source/LumiUE/
    LumiTypes      Umrechnung Web (Meter, Y oben) → Unreal (cm, Z oben); Asset-Suche
    LumiCharacter  Lumi: Laufen 8,6 m/s, Sprung 14, Doppelsprung 12,5, Schwerkraft 38 m/s², Coyote-Zeit,
                   Sprungpuffer, variabler Sprung, Drehung, Stampfen (Werte aus src/player.js)
    LumiGameMode   baut das Level aus JSON: Szenerie, Himmel/Sonne/Nebel/Wolken, alle Objekte; Regeln,
                   Fortschritt, Levelwechsel über Röhren, Speichern, Grafik-Einstellungen
    LumiActors     Funken, Herzen, Mondsteine, Schlüssel, Ziel, Kontrollpunkte, Röhren/Tore, bewegte,
                   bröckelnde, blinkende und unsichtbare Plattformen, Trampoline, Aufwinde, Geysire,
                   Feuerstangen, Wasser/Lava-Senken, Gegner (Nebling, Dornling, Flatterling), Kisten,
                   Stampf-Punkte, Figuren, Boss
    LumiGraphics   DLSS/DLAA/Frame Generation/Reflex (falls Plugin da), sonst TSR; Raytracing an/aus
    LumiHUD        Anzeige, Hinweise, Pausemenü
    LumiSaveGame   Spielstand (Mondsteine, Schlüssel, Bosse, Funken, Grafik)
```

**Koordinaten:** Unreals glTF-Import tauscht Y↔Z und rechnet Meter in Zentimeter um. `Lumi::ToUE()` macht genau dasselbe, an einer einzigen
Stelle. Falls Szenerie und Spielobjekte nach dem Import gespiegelt oder verschoben wirken, muss nur diese eine Funktion angepasst werden.

---

## 5. Was schon geht (Phase 1) und was als Nächstes kommt (Phase 2)

**Phase 1 – in diesem Projekt:**
- alle 64 Level mit Original-Szenerie, Gelände und Texturen
- Lumi mit der kompletten Sprung- und Bewegungsphysik des Web-Spiels
- alle Plattform-Arten, Gefahren, Gegner, Kisten, Sammelobjekte, Kontrollpunkte
- Röhren in die Herausforderungen, Bonus-Röhre (braucht den Schlüssel), Boss-Tor (5 + Welt Mondsteine), Rückkehr zur Röhre
- Spielstand, Pausemenü, Grafik-Menü (DLSS/DLAA/TSR, Frame Generation, Raytracing)
- Bosse als vereinfachte Kämpfe (verfolgen Lumi, Treffer durch Stampfen/Drehung)

**Phase 2 – nächste Schritte (sag Bescheid, dann baue ich sie):**
1. die 8 Boss-Kämpfe mit ihren echten Angriffs-Mustern aus `src/boss.js`
2. die Quests der Reiche (8 Typen, 6 pro Reich) und der Laden
3. Zwischensequenzen und Dialoge (`src/cutscene.js`) mit Sequencer
4. Musik und Soundeffekte: Export der Web-Audio-Synthese als WAV → `/Game/Lumi/Audio/` (die Hooks `PlaySfx` sind schon da)
5. Wasser-Shader, Gras (Foliage), Partikel (Niagara), Toon-Umrisse als Post-Process
6. Lumi mit Animationen (Skelett statt starrem Modell)
7. Hauptmenü, Weltkarte mit Luftschiff, Mehrsprachigkeit (die 6 Sprachen aus `src/i18n`)

---

## 6. Mit Claude auf deinem PC weitermachen

Damit ich das Projekt auf deinem PC bauen, Fehler beheben und testen kann:

1. Die **Claude-Desktop-App** installieren und anmelden.
2. **Einstellungen → Claude Code → Remote Control** öffnen und den Ordner mit dem geklonten Repo (z. B. `C:\Users\<du>\Lumi`) freigeben.
3. In dieser Sitzung schreiben: **„Mein PC ist verbunden, bau Lumi."**

Dann führe ich `Build-Lumi.ps1` aus, behebe Compiler- und Import-Fehler und melde mich mit der fertigen `LumiUE.exe`.
