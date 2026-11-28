#include "LumiTypes.h"
#include "AssetRegistry/AssetRegistryModule.h"
#include "AssetRegistry/IAssetRegistry.h"
#include "Engine/StaticMesh.h"
#include "Components/StaticMeshComponent.h"
#include "Materials/MaterialInstanceDynamic.h"
#include "Materials/MaterialInterface.h"

namespace Lumi
{
	FVector Vec(const TArray<TSharedPtr<FJsonValue>>& A)
	{
		if (A.Num() < 3) return FVector::ZeroVector;
		return ToUE(A[0]->AsNumber(), A[1]->AsNumber(), A[2]->AsNumber());
	}

	FVector VecField(const TSharedPtr<FJsonObject>& O, const FString& Key)
	{
		const TArray<TSharedPtr<FJsonValue>>* A = nullptr;
		if (O.IsValid() && O->TryGetArrayField(Key, A)) return Vec(*A);
		return FVector::ZeroVector;
	}

	FVector XYZ(const TSharedPtr<FJsonObject>& O)
	{
		return ToUE(Num(O, TEXT("x")), Num(O, TEXT("y")), Num(O, TEXT("z")));
	}

	double Num(const TSharedPtr<FJsonObject>& O, const FString& Key, double Default)
	{
		double V = Default;
		if (O.IsValid()) O->TryGetNumberField(Key, V);
		return V;
	}

	FString Str(const TSharedPtr<FJsonObject>& O, const FString& Key, const FString& Default)
	{
		FString V = Default;
		if (O.IsValid()) O->TryGetStringField(Key, V);
		return V;
	}

	bool Bool(const TSharedPtr<FJsonObject>& O, const FString& Key, bool Default)
	{
		bool V = Default;
		if (O.IsValid()) O->TryGetBoolField(Key, V);
		return V;
	}

	FLinearColor Color(const TSharedPtr<FJsonObject>& O, const FString& Key, const FLinearColor& Default)
	{
		FString Hex;
		if (!O.IsValid() || !O->TryGetStringField(Key, Hex) || Hex.IsEmpty()) return Default;
		// Web-Farben sind sRGB → in lineare Farbe umrechnen
		return FLinearColor(FColor::FromHex(Hex));
	}

	static IAssetRegistry& Registry()
	{
		return FModuleManager::LoadModuleChecked<FAssetRegistryModule>("AssetRegistry").Get();
	}

	TArray<UStaticMesh*> FindMeshes(const FString& ContentPath)
	{
		TArray<UStaticMesh*> Out;
		FARFilter Filter;
		Filter.PackagePaths.Add(FName(*ContentPath));
		Filter.bRecursivePaths = true;
		Filter.ClassPaths.Add(UStaticMesh::StaticClass()->GetClassPathName());
		TArray<FAssetData> Assets;
		Registry().GetAssets(Filter, Assets);
		Assets.Sort([](const FAssetData& A, const FAssetData& B) { return A.AssetName.ToString() < B.AssetName.ToString(); });
		for (const FAssetData& A : Assets)
			if (UStaticMesh* M = Cast<UStaticMesh>(A.GetAsset())) Out.Add(M);
		return Out;
	}

	UStaticMesh* FindMesh(const FString& ContentPath)
	{
		static TMap<FString, TWeakObjectPtr<UStaticMesh>> Cache;
		if (TWeakObjectPtr<UStaticMesh>* Hit = Cache.Find(ContentPath))
			if (Hit->IsValid()) return Hit->Get();
		TArray<UStaticMesh*> All = FindMeshes(ContentPath);
		UStaticMesh* M = All.Num() ? All[0] : nullptr;
		Cache.Add(ContentPath, M);
		return M;
	}

	UStaticMesh* Shape(const TCHAR* Name)
	{
		static TMap<FString, TObjectPtr<UStaticMesh>> Cache;
		if (TObjectPtr<UStaticMesh>* Hit = Cache.Find(Name)) return *Hit;
		const FString Path = FString::Printf(TEXT("/Engine/BasicShapes/%s.%s"), Name, Name);
		UStaticMesh* M = LoadObject<UStaticMesh>(nullptr, *Path);
		if (M) M->AddToRoot(); // Engine-Grundformen dauerhaft halten
		Cache.Add(Name, M);
		return M;
	}

	UMaterialInterface* Tinted(UObject* Outer, const FLinearColor& Tint)
	{
		static UMaterialInterface* Base = nullptr;
		if (!Base) Base = LoadObject<UMaterialInterface>(nullptr, TEXT("/Engine/BasicShapes/BasicShapeMaterial.BasicShapeMaterial"));
		if (!Base) return nullptr;
		UMaterialInstanceDynamic* MID = UMaterialInstanceDynamic::Create(Base, Outer);
		MID->SetVectorParameterValue(TEXT("Color"), Tint);
		return MID;
	}

	void SetModelOrShape(UStaticMeshComponent* C, const FString& ModelPath, const TCHAR* Fallback, const FVector& FallbackSizeCm, const FLinearColor& FallbackColor)
	{
		if (!C) return;
		if (UStaticMesh* M = ModelPath.IsEmpty() ? nullptr : FindMesh(ModelPath))
		{
			C->SetStaticMesh(M);
			C->SetRelativeRotation(ModelFix());
			return;
		}
		C->SetStaticMesh(Shape(Fallback));
		C->SetRelativeScale3D(FallbackSizeCm / 100.0);
		C->SetMaterial(0, Tinted(C, FallbackColor));
	}

	FString LevelKey(int32 World, int32 Index)
	{
		return Index < 0 ? FString::Printf(TEXT("W%d_Reich"), World) : FString::Printf(TEXT("W%d_%d"), World, Index);
	}
}
