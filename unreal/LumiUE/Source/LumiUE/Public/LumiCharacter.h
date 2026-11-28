// Lumi – Spielfigur. Werte aus src/player.js übernommen (Meter → Zentimeter):
// Laufen 8,6 m/s, Sprung 14 m/s, Doppelsprung 12,5 m/s, Schwerkraft 38 m/s², max. Fall 32 m/s, Stampfen 34 m/s.
#pragma once

#include "CoreMinimal.h"
#include "GameFramework/Character.h"
#include "InputActionValue.h"
#include "LumiCharacter.generated.h"

class USpringArmComponent;
class UCameraComponent;
class UInputAction;
class UInputMappingContext;
class ALumiGameMode;

UCLASS()
class LUMIUE_API ALumiCharacter : public ACharacter
{
	GENERATED_BODY()

public:
	ALumiCharacter();

	UPROPERTY(VisibleAnywhere, BlueprintReadOnly, Category = "Lumi") TObjectPtr<USpringArmComponent> Boom;
	UPROPERTY(VisibleAnywhere, BlueprintReadOnly, Category = "Lumi") TObjectPtr<UCameraComponent> Camera;
	UPROPERTY(VisibleAnywhere, BlueprintReadOnly, Category = "Lumi") TObjectPtr<UStaticMeshComponent> Body;

	// Physik-Werte (cm, s)
	UPROPERTY(EditAnywhere, Category = "Lumi|Bewegung") float RunSpeed = 860.f;
	UPROPERTY(EditAnywhere, Category = "Lumi|Bewegung") float JumpSpeed = 1400.f;
	UPROPERTY(EditAnywhere, Category = "Lumi|Bewegung") float DoubleJumpSpeed = 1250.f;
	UPROPERTY(EditAnywhere, Category = "Lumi|Bewegung") float GameGravity = 3800.f;
	UPROPERTY(EditAnywhere, Category = "Lumi|Bewegung") float MaxFall = 3200.f;
	UPROPERTY(EditAnywhere, Category = "Lumi|Bewegung") float PoundSpeed = 3400.f;
	UPROPERTY(EditAnywhere, Category = "Lumi|Bewegung") float CoyoteTime = 0.12f;
	UPROPERTY(EditAnywhere, Category = "Lumi|Bewegung") float JumpBufferTime = 0.12f;
	UPROPERTY(EditAnywhere, Category = "Lumi|Bewegung") float SpinDuration = 0.45f;

	UPROPERTY(BlueprintReadOnly, Category = "Lumi") int32 Health = 3;
	UPROPERTY(BlueprintReadOnly, Category = "Lumi") int32 MaxHealth = 3;

	bool IsSpinning() const { return SpinTime > 0.f; }
	bool IsPounding() const { return bPounding; }
	bool IsFalling() const;
	void Bounce(float StrengthMetersPerSecond);   // Trampolin, Gegner-Stampfer
	void AddUpdraft(float StrengthMetersPerSecond2, float DeltaTime);
	void Hurt(const FVector& From);
	void Heal(int32 Amount = 1);
	void ResetAt(const FVector& Location, float YawDeg);
	void SetGravityMultiplier(float G) { GravityMul = G; }

	virtual void Tick(float DeltaTime) override;
	virtual void Landed(const FHitResult& Hit) override;
	virtual void SetupPlayerInputComponent(UInputComponent* PlayerInputComponent) override;

protected:
	virtual void BeginPlay() override;
	virtual void PawnClientRestart() override;

private:
	void BuildInput();
	void Move(const FInputActionValue& V);
	void Look(const FInputActionValue& V);
	void JumpPressed();
	void JumpReleased();
	void SpinPressed();
	void PoundPressed();
	void InteractPressed();
	void MenuPressed();
	void GraphicsPressed();
	void FrameGenPressed();
	void RayTracingPressed();
	void QuitPressed();
	void DoJump(float Speed);
	ALumiGameMode* GM() const;

	UPROPERTY() TObjectPtr<UInputMappingContext> Mapping;
	UPROPERTY() TObjectPtr<UInputAction> MoveAction;
	UPROPERTY() TObjectPtr<UInputAction> LookAction;
	UPROPERTY() TObjectPtr<UInputAction> JumpAction;
	UPROPERTY() TObjectPtr<UInputAction> SpinAction;
	UPROPERTY() TObjectPtr<UInputAction> PoundAction;
	UPROPERTY() TObjectPtr<UInputAction> InteractAction;
	UPROPERTY() TObjectPtr<UInputAction> MenuAction;
	UPROPERTY() TObjectPtr<UInputAction> GraphicsAction;
	UPROPERTY() TObjectPtr<UInputAction> FrameGenAction;
	UPROPERTY() TObjectPtr<UInputAction> RayTracingAction;
	UPROPERTY() TObjectPtr<UInputAction> QuitAction;

	bool bJumpHeld = false;
	bool bFromBounce = false;
	bool bPounding = false;
	bool bAirSpinUsed = false;
	int32 JumpsLeft = 1;
	float Coyote = 0.f;
	float JumpBuffer = 0.f;
	float SpinTime = 0.f;
	float SpinCooldown = 0.f;
	float PoundWind = 0.f;
	float Invuln = 0.f;
	float Squash = 0.f;
	float GravityMul = 1.f;
	bool bModel = false; // importiertes Lumi-Modell vorhanden (sonst Platzhalter-Kugel)
};
