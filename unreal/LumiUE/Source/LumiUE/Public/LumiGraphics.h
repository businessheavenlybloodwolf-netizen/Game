// Grafik-Einstellungen: DLSS / DLAA / Frame Generation (NVIDIA-Plugins), sonst TSR; Raytracing für Lumen.
// Regel wie im Web-Spiel: bis 1080p wird in voller Auflösung gerendert (DLAA), darüber hochskaliert (DLSS).
#pragma once

#include "CoreMinimal.h"
#include "Kismet/BlueprintFunctionLibrary.h"
#include "LumiGraphics.generated.h"

UENUM(BlueprintType)
enum class ELumiUpscaler : uint8
{
	Auto,            // ≤1080p: DLAA, darüber DLSS mit 1080p-Renderhöhe
	DLAA,            // immer volle Auflösung + KI-Kantenglättung
	DLSSQuality,     // 67 %
	DLSSBalanced,    // 58 %
	DLSSPerformance, // 50 %
	TSR,             // Unreal Temporal Super Resolution (jede Grafikkarte), Auto-Regel
	Native,          // volle Auflösung mit TSR als Kantenglättung
	Count UMETA(Hidden)
};

UCLASS()
class LUMIUE_API ULumiGraphics : public UBlueprintFunctionLibrary
{
	GENERATED_BODY()
public:
	static bool HasDLSS();      // NVIDIA DLSS-Plugin aktiv und Grafikkarte unterstützt es
	static bool HasFrameGen();  // Streamline DLSS-G (RTX 40/50)
	static bool HasRayTracing();
	static void Apply(ELumiUpscaler Mode, bool bFrameGen, bool bRayTracing);
	static FString Describe(ELumiUpscaler Mode, bool bFrameGen, bool bRayTracing);
	static FIntPoint OutputSize();
	static float RenderPercent(ELumiUpscaler Mode);
	static FString ModeName(ELumiUpscaler Mode);
};
