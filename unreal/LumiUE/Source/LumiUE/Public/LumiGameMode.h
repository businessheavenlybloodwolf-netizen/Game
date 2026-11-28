// Spielregeln + Level-Bauer: liest Content/Lumi/Data/<Level>.json (aus dem Web-Spiel exportiert),
// stellt die importierte Szenerie (/Game/Lumi/Levels/<Level>/Scene) auf und erzeugt alle Spielobjekte.
// Eine leere Map (/Engine/Maps/Entry); Levelwechsel per OpenLevel mit ?W=<Welt>?L=<Level>.
#pragma once

#include "CoreMinimal.h"
#include "GameFramework/GameModeBase.h"
#include "LumiGraphics.h"
#include "LumiGameMode.generated.h"

class ALumiCharacter;
class ALumiPickup;
class ALumiEnemy;
class ALumiCrate;
class ALumiPoundSpot;
class ALumiPortal;
class ALumiNPC;
class ALumiBoss;
class ALumiCheckpoint;
class ALumiHazardPlane;
class ULumiSaveGame;
class FJsonObject;

UCLASS()
class LUMIUE_API ALumiGameMode : public AGameModeBase
{
	GENERATED_BODY()

public:
	ALumiGameMode();

	virtual void InitGame(const FString& MapName, const FString& Options, FString& ErrorMessage) override;
	virtual void StartPlay() override;
	virtual void Tick(float DeltaSeconds) override;

	// Spielablauf
	void Collect(ALumiPickup* P);
	void ReachCheckpoint(ALumiCheckpoint* C);
	void OnPlayerSpin(ALumiCharacter* C);
	void OnPound(ALumiCharacter* C, const FVector& Feet);
	void Interact(ALumiCharacter* C);
	void PlayerFell();
	void PlayerDied();
	void BossDefeated(ALumiBoss* B);
	void SpawnMoon(const FVector& At, const FString& Id);
	void SpawnSparks(const FVector& At, int32 N);
	void TravelTo(const FString& Type, int32 Index);
	void Toast(const FString& Text, float Seconds = 2.5f);
	void PlaySfx(const TCHAR* Name);

	// Menü & Grafik
	void ToggleMenu();
	void CycleGraphics();
	void ToggleFrameGen();
	void ToggleRayTracing();
	void QuitGame();
	bool IsMenuOpen() const { return bMenu; }

	// für das HUD
	int32 World = 0, Index = -1;
	FString Kind, LevelTitle, WorldTitle;
	int32 SparksHere = 0, SparksTotalHere = 0;
	float LevelTime = 0.f;
	FString ToastText; float ToastTime = 0.f;
	float BannerTime = 5.f;
	UPROPERTY() TObjectPtr<ULumiSaveGame> Save;
	int32 MoonsWorld() const;
	int32 BossRequirement() const { return 5 + World; }
	FString GraphicsLine() const;
	ALumiCharacter* GetLumi() const;

	UPROPERTY() TArray<TObjectPtr<ALumiEnemy>> Enemies;
	UPROPERTY() TArray<TObjectPtr<ALumiCrate>> Crates;
	UPROPERTY() TArray<TObjectPtr<ALumiPoundSpot>> PoundSpots;
	UPROPERTY() TArray<TObjectPtr<ALumiPortal>> Portals;
	UPROPERTY() TArray<TObjectPtr<ALumiNPC>> NPCs;
	UPROPERTY() TArray<TObjectPtr<ALumiCheckpoint>> Checkpoints;
	UPROPERTY() TArray<TObjectPtr<ALumiHazardPlane>> Hazards;
	UPROPERTY() TObjectPtr<ALumiBoss> Boss;

private:
	bool LoadJson();
	void BuildLevel();
	void BuildScenery();
	void BuildLighting();
	void BuildObjects();
	void PlacePlayer();
	FString MoonKey(const FString& Id) const;

	TSharedPtr<FJsonObject> Data;
	FString FromOption;   // aus welchem Sublevel wir zurückkommen ("challenge:2" …)
	FVector Respawn = FVector::ZeroVector;
	float RespawnYaw = 0.f;
	float KillZ = -1e9f;
	FVector2D BoundCenter = FVector2D::ZeroVector; float BoundR = 0.f;
	ELumiUpscaler Upscaler = ELumiUpscaler::Auto;
	bool bMenu = false;
	bool bLeaving = false;
	bool bPlaced = false;
	FIntPoint LastOutput = FIntPoint::ZeroValue;
};
