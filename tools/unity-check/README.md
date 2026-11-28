# Compiler-Prüfung der Unity-Fassung ohne Unity

Kompiliert `unity/LumiUnity/Assets/Lumi/**/*.cs` gegen Unitys Referenz-Bibliotheken (NuGet-Paket `Unity3D.SDK`).
`HdrpApi.cs` bildet genau die HDRP-/Core-Schnittstellen nach, die Lumi benutzt (Namen aus Unitys Graphics-Quellcode).

```bash
mkdir -p /tmp/unityref && cd /tmp/unityref
curl -sL -o s.nupkg https://api.nuget.org/v3-flatcontainer/unity3d.sdk/2021.1.14.1/unity3d.sdk.2021.1.14.1.nupkg && unzip -o -q s.nupkg -d s
cd -   # zurück nach tools/unity-check
dotnet build Runtime.csproj -p:UnityRef=/tmp/unityref/s/lib -p:LumiDefines=LUMI_HDRP   # Spiel mit HDRP
dotnet build Runtime.csproj -p:UnityRef=/tmp/unityref/s/lib -p:LumiDefines=X           # Spiel ohne HDRP
dotnet build Editor.csproj  -p:UnityRef=/tmp/unityref/s/lib -p:LumiDefines=LUMI_HDRP   # mit Editor-Einrichtung
```
