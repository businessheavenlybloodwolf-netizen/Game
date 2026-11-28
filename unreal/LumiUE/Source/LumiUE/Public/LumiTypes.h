// Gemeinsame Hilfen: Koordinaten-Umrechnung Web-Spiel → Unreal, JSON-Lesen, Asset-Suche.
#pragma once

#include "CoreMinimal.h"
#include "Dom/JsonObject.h"

class UStaticMesh;
class UMaterialInterface;
class UStaticMeshComponent;

namespace Lumi
{
	// Das Web-Spiel rechnet in Metern mit Y nach oben (rechtshändig).
	// Unreal: Zentimeter, Z nach oben (linkshändig). Der glTF-Import von Unreal tauscht Y und Z und skaliert ×100 –
	// genau dieselbe Umrechnung steht hier an EINER Stelle, damit Szenerie und Spielobjekte zusammenpassen.
	constexpr double Scale = 100.0;

	inline FVector ToUE(double X, double Y, double Z) { return FVector(X * Scale, Z * Scale, Y * Scale); }
	inline double ToUELen(double Meters) { return Meters * Scale; }

	// Blickrichtung: im Spiel zeigt facing f nach (sin f, cos f) in der X/Z-Ebene → Unreal-Yaw in Grad
	inline double YawToUE(double Facing) { return FMath::RadiansToDegrees(FMath::Atan2(FMath::Cos(Facing), FMath::Sin(Facing))); }

	// Modelle aus dem Web-Spiel schauen nach +Z (Spiel) = +Y (Unreal); Actor-Vorwärts ist +X → Mesh um -90° drehen
	inline FRotator ModelFix() { return FRotator(0.0, -90.0, 0.0); }

	// JSON-Helfer
	FVector Vec(const TArray<TSharedPtr<FJsonValue>>& A);                 // [x,y,z] → Unreal
	FVector VecField(const TSharedPtr<FJsonObject>& O, const FString& Key); // { key: [x,y,z] }
	FVector XYZ(const TSharedPtr<FJsonObject>& O);                         // { x, y, z }
	double Num(const TSharedPtr<FJsonObject>& O, const FString& Key, double Default = 0.0);
	FString Str(const TSharedPtr<FJsonObject>& O, const FString& Key, const FString& Default = FString());
	bool Bool(const TSharedPtr<FJsonObject>& O, const FString& Key, bool Default = false);
	FLinearColor Color(const TSharedPtr<FJsonObject>& O, const FString& Key, const FLinearColor& Default);

	// Erstes Static Mesh unter einem Content-Pfad (rekursiv), z. B. "/Game/Lumi/Models/Spark". nullptr, wenn nicht importiert.
	UStaticMesh* FindMesh(const FString& ContentPath);
	// Alle Static Meshes unter einem Pfad (Szenerie eines Levels)
	TArray<UStaticMesh*> FindMeshes(const FString& ContentPath);

	// Engine-Grundformen als Platzhalter (Durchmesser/Kante 100 cm, Pivot in der Mitte)
	UStaticMesh* Shape(const TCHAR* Name); // "Sphere", "Cube", "Cylinder", "Cone", "Plane"
	// Einfaches farbiges Material (Engine-BasicShapeMaterial mit Parameter "Color")
	UMaterialInterface* Tinted(UObject* Outer, const FLinearColor& Tint);

	// Mesh in eine Komponente setzen: importiertes Modell, sonst Grundform mit Farbe
	void SetModelOrShape(UStaticMeshComponent* C, const FString& ModelPath, const TCHAR* Fallback, const FVector& FallbackSizeCm, const FLinearColor& FallbackColor);

	FString LevelKey(int32 World, int32 Index); // "W0_Reich", "W0_3"
}
