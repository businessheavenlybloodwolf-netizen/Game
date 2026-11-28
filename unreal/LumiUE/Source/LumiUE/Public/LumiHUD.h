// Einfaches Canvas-HUD (Phase 1): Herzen, Funken, Mondsteine, Level-Banner, Hinweise, Pausemenü, Grafik-Status.
#pragma once

#include "CoreMinimal.h"
#include "GameFramework/HUD.h"
#include "LumiHUD.generated.h"

UCLASS()
class LUMIUE_API ALumiHUD : public AHUD
{
	GENERATED_BODY()
public:
	virtual void DrawHUD() override;
private:
	void Text(const FString& S, float X, float Y, const FLinearColor& Col, UFont* Font, float Scale, bool bCenter = false);
};
