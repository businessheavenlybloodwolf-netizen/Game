#pragma once

#include "CoreMinimal.h"
#include "GameFramework/SaveGame.h"
#include "LumiSaveGame.generated.h"

UCLASS()
class LUMIUE_API ULumiSaveGame : public USaveGame
{
	GENERATED_BODY()
public:
	// Fortschritt
	UPROPERTY() TArray<FString> Moons;       // "W0:peak0", "W0:L2:goal" …
	UPROPERTY() TArray<int32> Keys;          // Welten, deren Schlüssel gefunden ist (öffnet die Bonus-Röhre)
	UPROPERTY() TArray<FString> Bosses;      // besiegte Bosse "W0"
	UPROPERTY() int32 Sparks = 0;
	UPROPERTY() int32 LastWorld = 0;
	// Grafik
	UPROPERTY() int32 Upscaler = 0;          // ELumiUpscaler
	UPROPERTY() bool bFrameGen = true;
	UPROPERTY() bool bRayTracing = true;

	int32 MoonCount(int32 World) const;
	static ULumiSaveGame* LoadOrCreate();
	void Store();
	static FString SlotName() { return TEXT("Lumi"); }
};
