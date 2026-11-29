# Compiler-Prüfung der Unity-Fassung ohne Unity-Editor

Kompiliert `unity/LumiUnity/Assets/Lumi/**/*.cs` gegen Unitys Bibliotheken – Spiel und Editor-Einrichtung,
jeweils **mit und ohne HDRP**. `HdrpApi.cs` bildet genau die HDRP-/Core-Schnittstellen nach, die Lumi benutzt
(Namen und Typen aus dem HDRP-17-Quellcode). Ohne HDRP gibt es die Nachbildung bewusst nicht: so fällt auf,
wenn Code HDRP-/Core-Typen außerhalb von `#if LUMI_HDRP` benutzt (beim ersten Unity-Start ist HDRP noch nicht da).

**Mit installiertem Unity 6 (empfohlen)** – Windows, PowerShell:

```powershell
cd tools\unity-check
$ref = "E:\6000.0.85f2\Editor\Data\Managed"   # Ordner mit UnityEngine.dll / UnityEditor.dll der Unity-6-Installation
dotnet restore Runtime.csproj --source https://api.nuget.org/v3/index.json
dotnet restore Editor.csproj  --source https://api.nuget.org/v3/index.json
foreach ($p in "Runtime", "Editor") { foreach ($d in "X", "LUMI_HDRP") { dotnet build "$p.csproj" --no-restore -p:UnityRef=$ref -p:LumiDefines=$d } }
```

**Ohne Unity** (z. B. Linux/CI) über das NuGet-Paket `Unity3D.SDK` (Unity 2021 – neuere APIs wie
`Light.lightUnit` fehlen dort, dann gibt es Fehler, die in Unity 6 keine sind):

```bash
mkdir -p /tmp/unityref && cd /tmp/unityref
curl -sL -o s.nupkg https://api.nuget.org/v3-flatcontainer/unity3d.sdk/2021.1.14.1/unity3d.sdk.2021.1.14.1.nupkg && unzip -o -q s.nupkg -d s
cd -   # zurück nach tools/unity-check
dotnet build Runtime.csproj -p:UnityRef=/tmp/unityref/s/lib -p:LumiDefines=X
```
