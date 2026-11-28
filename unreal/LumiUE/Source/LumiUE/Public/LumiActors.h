// Alle Spielobjekte, die der Level-Bauer (ALumiGameMode::BuildLevel) aus dem JSON erzeugt.
// Verhalten nach src/world.js: gleiche Zeiten, Radien und Formeln, nur in Zentimetern.
#pragma once

#include "CoreMinimal.h"
#include "GameFramework/Actor.h"
#include "LumiActors.generated.h"

class UStaticMeshComponent;
class USphereComponent;
class UTextRenderComponent;
class ALumiCharacter;

// Gemeinsame Basis: Wurzel-Szenenkomponente + ein sichtbares Mesh
UCLASS(Abstract)
class LUMIUE_API ALumiActorBase : public AActor
{
	GENERATED_BODY()
public:
	ALumiActorBase();
	UPROPERTY(VisibleAnywhere) TObjectPtr<USceneComponent> Root;
	UPROPERTY(VisibleAnywhere) TObjectPtr<UStaticMeshComponent> Mesh;
protected:
	ALumiCharacter* Player() const;
	class ALumiGameMode* GM() const;
	float Time() const;
};

// ---------- Sammelobjekte ----------
UENUM()
enum class ELumiPickup : uint8 { Spark, Heart, Moon, Key, Goal };

UCLASS()
class LUMIUE_API ALumiPickup : public ALumiActorBase
{
	GENERATED_BODY()
public:
	ALumiPickup();
	void Setup(ELumiPickup InType, const FString& InId);
	virtual void Tick(float Dt) override;
	ELumiPickup Type = ELumiPickup::Spark;
	FString Id;
	FVector Home;
	bool bTaken = false;
	float Phase = 0.f;
	float PickRadius = 100.f;
};

UCLASS()
class LUMIUE_API ALumiCheckpoint : public ALumiActorBase
{
	GENERATED_BODY()
public:
	ALumiCheckpoint();
	virtual void Tick(float Dt) override;
	float Yaw = 0.f;
	bool bActive = false;
	UPROPERTY() TObjectPtr<class UPointLightComponent> Lamp;
};

// Röhre (pipe) oder Tor (gate) zu einem anderen Level
UCLASS()
class LUMIUE_API ALumiPortal : public ALumiActorBase
{
	GENERATED_BODY()
public:
	ALumiPortal();
	void Setup(const FString& InTargetType, int32 InTargetIndex, const FString& InName, bool bInLocked, bool bInPipe, float TopCm);
	virtual void Tick(float Dt) override;
	FString TargetType; // "challenge", "bonus", "boss", "kingdom"
	int32 TargetIndex = 0;
	FString Title;
	bool bLocked = false;
	bool bPipe = true;
	float Radius = 290.f;
	UPROPERTY(VisibleAnywhere) TObjectPtr<UTextRenderComponent> Label;
	UPROPERTY(VisibleAnywhere) TObjectPtr<UStaticMeshComponent> Swirl;
};

// ---------- Plattformen ----------
UCLASS()
class LUMIUE_API ALumiPlatform : public ALumiActorBase
{
	GENERATED_BODY()
public:
	ALumiPlatform();
	// Zylinder (Radius) oder Quader (Breite/Tiefe), Höhe; Position = Mitte
	void Shape(bool bCyl, float RCm, float WCm, float DCm, float HCm, const FLinearColor& Color);
};

UCLASS()
class LUMIUE_API ALumiMover : public ALumiPlatform
{
	GENERATED_BODY()
public:
	ALumiMover();
	virtual void Tick(float Dt) override;
	FVector From, To;
	float Period = 5.f, PhaseT = 0.f;
	bool bCircle = false;
	FVector CircleCenter; float CircleR = 0.f, CircleSpeed = 1.f, Angle = 0.f;
};

UCLASS()
class LUMIUE_API ALumiCrumble : public ALumiPlatform
{
	GENERATED_BODY()
public:
	ALumiCrumble();
	virtual void Tick(float Dt) override;
	FVector Home;
	int32 State = 0; // 0 ruhig, 1 wackelt, 2 fällt
	FVector BaseScale = FVector::ZeroVector;
	float T = 0.f, Vz = 0.f, Grow = 1.f;
};

UCLASS()
class LUMIUE_API ALumiBlink : public ALumiPlatform
{
	GENERATED_BODY()
public:
	ALumiBlink();
	virtual void Tick(float Dt) override;
	int32 Group = 0;
	float Period = 4.f;
	FLinearColor Col;
	UPROPERTY() TObjectPtr<class UMaterialInstanceDynamic> MID;
};

UCLASS()
class LUMIUE_API ALumiGhost : public ALumiPlatform
{
	GENERATED_BODY()
public:
	ALumiGhost();
	virtual void Tick(float Dt) override;
};

UCLASS()
class LUMIUE_API ALumiBouncer : public ALumiActorBase
{
	GENERATED_BODY()
public:
	ALumiBouncer();
	virtual void Tick(float Dt) override;
	void Boing() { Wobble = 0.4f; }
	float Strength = 23.f; // m/s wie im Web-Spiel
	float Wobble = 0.f;
	FVector BaseScale = FVector::ZeroVector;
};

// ---------- Gefahren & Helfer ----------
UCLASS()
class LUMIUE_API ALumiUpdraft : public ALumiActorBase
{
	GENERATED_BODY()
public:
	ALumiUpdraft();
	virtual void Tick(float Dt) override;
	float R = 200.f, Y0 = 0.f, Y1 = 1000.f, Strength = 55.f;
};

UCLASS()
class LUMIUE_API ALumiGeyser : public ALumiActorBase
{
	GENERATED_BODY()
public:
	ALumiGeyser();
	virtual void Tick(float Dt) override;
	float PhaseT = 0.f, Period = 4.f;
	UPROPERTY(VisibleAnywhere) TObjectPtr<UStaticMeshComponent> Jet;
};

UCLASS()
class LUMIUE_API ALumiFirebar : public ALumiActorBase
{
	GENERATED_BODY()
public:
	ALumiFirebar();
	void Setup(float LenM, float InSpeed, int32 Balls, const FLinearColor& Color);
	virtual void Tick(float Dt) override;
	float Speed = 1.4f;
	UPROPERTY() TArray<TObjectPtr<UStaticMeshComponent>> BallMeshes;
	UPROPERTY(VisibleAnywhere) TObjectPtr<USceneComponent> Pivot;
};

UCLASS()
class LUMIUE_API ALumiHazardPlane : public ALumiActorBase
{
	GENERATED_BODY()
public:
	ALumiHazardPlane();
	void Setup(float MinX, float MaxX, float MinZ, float MaxZ, float Level, const FString& Style);
	FBox2D Area; float LevelCm = 0.f;
};

// ---------- Gegner ----------
UCLASS()
class LUMIUE_API ALumiEnemy : public ALumiActorBase
{
	GENERATED_BODY()
public:
	ALumiEnemy();
	void Setup(const FString& InType, const FString& ModelPath, float RangeM, bool bAxisX, float SpeedMs, bool bInChase);
	virtual void Tick(float Dt) override;
	void Defeat();
	FString Type;
	FVector Home;
	float Range = 300.f, Speed = 220.f, T = 0.f, Dir = 1.f, Radius = 60.f, Height = 115.f, Dying = 0.f;
	bool bAxisX = true, bChase = false, bAlive = true, bStompable = true;
};

UCLASS()
class LUMIUE_API ALumiCrate : public ALumiActorBase
{
	GENERATED_BODY()
public:
	ALumiCrate();
	void Smash();
	virtual void BeginPlay() override;
	int32 Sparks = 3;
	FString MoonId;
	bool bBroken = false;
};

UCLASS()
class LUMIUE_API ALumiPoundSpot : public ALumiActorBase
{
	GENERATED_BODY()
public:
	ALumiPoundSpot();
	virtual void Tick(float Dt) override;
	FString Id;
	bool bDone = false;
};

UCLASS()
class LUMIUE_API ALumiNPC : public ALumiActorBase
{
	GENERATED_BODY()
public:
	ALumiNPC();
	void Setup(const FString& InKind, int32 InQuest, const FString& InText, const FString& ModelPath);
	virtual void Tick(float Dt) override;
	FString Kind; int32 Quest = -1; FString Text; bool bModel = false;
	UPROPERTY(VisibleAnywhere) TObjectPtr<UTextRenderComponent> Label;
};

// Boss (Phase 1: Treffer durch Stampfen/Drehung, Angriffs-Muster folgen in Phase 2 – siehe SETUP-UNREAL.md)
UCLASS()
class LUMIUE_API ALumiBoss : public ALumiActorBase
{
	GENERATED_BODY()
public:
	ALumiBoss();
	void Setup(const FString& InType, const FString& ModelPath, float ArenaRM, int32 InHp);
	virtual void Tick(float Dt) override;
	bool TryHit(const FVector& From);
	FString Type; FVector Center; float ArenaR = 1800.f; int32 Hp = 3, MaxHp = 3; float T = 0.f, HitCd = 0.f, Dying = 0.f;
	bool bAlive = true;
};
