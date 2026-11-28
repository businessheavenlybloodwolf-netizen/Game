#include "LumiActors.h"
#include "LumiCharacter.h"
#include "LumiGameMode.h"
#include "LumiTypes.h"
#include "Components/PointLightComponent.h"
#include "Components/StaticMeshComponent.h"
#include "Components/TextRenderComponent.h"
#include "Engine/StaticMesh.h"
#include "GameFramework/CharacterMovementComponent.h"
#include "Kismet/GameplayStatics.h"
#include "Engine/CollisionProfile.h"
#include "Camera/PlayerCameraManager.h"
#include "Materials/MaterialInstanceDynamic.h"

// ---------------- Basis ----------------

ALumiActorBase::ALumiActorBase()
{
	PrimaryActorTick.bCanEverTick = false;
	Root = CreateDefaultSubobject<USceneComponent>(TEXT("Root"));
	SetRootComponent(Root);
	Mesh = CreateDefaultSubobject<UStaticMeshComponent>(TEXT("Mesh"));
	Mesh->SetupAttachment(Root);
	Mesh->SetCollisionEnabled(ECollisionEnabled::NoCollision);
	Mesh->SetGenerateOverlapEvents(false);
}

ALumiCharacter* ALumiActorBase::Player() const { return Cast<ALumiCharacter>(UGameplayStatics::GetPlayerPawn(this, 0)); }
ALumiGameMode* ALumiActorBase::GM() const { return Cast<ALumiGameMode>(UGameplayStatics::GetGameMode(this)); }
float ALumiActorBase::Time() const { return GetWorld() ? GetWorld()->GetTimeSeconds() : 0.f; }

static FVector Feet(const ALumiCharacter* C) { return C->GetActorLocation() - FVector(0, 0, 62.5f); }

// ---------------- Sammelobjekte ----------------

ALumiPickup::ALumiPickup() { PrimaryActorTick.bCanEverTick = true; }

void ALumiPickup::Setup(ELumiPickup InType, const FString& InId)
{
	Type = InType; Id = InId; Home = GetActorLocation(); Phase = FMath::FRand() * 6.f;
	switch (Type)
	{
	case ELumiPickup::Spark: Lumi::SetModelOrShape(Mesh, TEXT("/Game/Lumi/Models/Spark"), TEXT("Sphere"), FVector(40.f), FLinearColor(1.f, 0.85f, 0.2f)); PickRadius = 100.f; break;
	case ELumiPickup::Heart: Lumi::SetModelOrShape(Mesh, TEXT("/Game/Lumi/Models/Heart"), TEXT("Sphere"), FVector(60.f), FLinearColor(1.f, 0.25f, 0.4f)); PickRadius = 110.f; break;
	case ELumiPickup::Moon: Lumi::SetModelOrShape(Mesh, TEXT("/Game/Lumi/Models/Moonstone"), TEXT("Sphere"), FVector(70.f), FLinearColor(0.5f, 0.7f, 1.f)); PickRadius = 140.f; break;
	case ELumiPickup::Key: Lumi::SetModelOrShape(Mesh, TEXT("/Game/Lumi/Models/Key"), TEXT("Cube"), FVector(30.f, 60.f, 20.f), FLinearColor(1.f, 0.8f, 0.2f)); PickRadius = 130.f; break;
	case ELumiPickup::Goal: Lumi::SetModelOrShape(Mesh, TEXT("/Game/Lumi/Models/Shard"), TEXT("Cone"), FVector(80.f, 80.f, 120.f), FLinearColor(0.8f, 0.9f, 1.f)); PickRadius = 170.f; break;
	}
	if (Type == ELumiPickup::Moon || Type == ELumiPickup::Goal || Type == ELumiPickup::Key)
	{
		UPointLightComponent* L = NewObject<UPointLightComponent>(this);
		L->SetupAttachment(Root);
		L->SetIntensity(Type == ELumiPickup::Goal ? 8000.f : 3000.f);
		L->SetAttenuationRadius(600.f);
		L->SetLightColor(Type == ELumiPickup::Key ? FLinearColor(1.f, 0.8f, 0.3f) : FLinearColor(0.6f, 0.75f, 1.f));
		L->SetCastShadows(false);
		L->RegisterComponent();
	}
}

void ALumiPickup::Tick(float Dt)
{
	Super::Tick(Dt);
	if (bTaken) return;
	const float T = Time();
	const float Spin = Type == ELumiPickup::Spark ? 0.f : (Type == ELumiPickup::Key ? 143.f : 115.f);
	Mesh->AddLocalRotation(FRotator(0.f, Spin * Dt, 0.f));
	SetActorLocation(Home + FVector(0, 0, FMath::Sin(T * 2.f + Phase) * 13.f));
	if (ALumiCharacter* C = Player())
		if (FVector::Dist(C->GetActorLocation(), GetActorLocation()) < PickRadius)
		{
			bTaken = true;
			SetActorHiddenInGame(true);
			SetActorTickEnabled(false);
			if (ALumiGameMode* G = GM()) G->Collect(this);
			SetLifeSpan(0.1f);
		}
}

ALumiCheckpoint::ALumiCheckpoint()
{
	PrimaryActorTick.bCanEverTick = true;
	Lamp = CreateDefaultSubobject<UPointLightComponent>(TEXT("Lamp"));
	Lamp->SetupAttachment(Root);
	Lamp->SetRelativeLocation(FVector(0, 0, 170.f));
	Lamp->SetIntensity(0.f);
	Lamp->SetAttenuationRadius(700.f);
	Lamp->SetLightColor(FLinearColor(1.f, 0.65f, 0.25f));
	Lamp->SetCastShadows(false);
}

void ALumiCheckpoint::Tick(float Dt)
{
	Super::Tick(Dt);
	if (!Mesh->GetStaticMesh())
	{
		Lumi::SetModelOrShape(Mesh, TEXT("/Game/Lumi/Models/Checkpoint"), TEXT("Cylinder"), FVector(25.f, 25.f, 160.f), FLinearColor(0.6f, 0.55f, 0.7f));
		if (!Lumi::FindMesh(TEXT("/Game/Lumi/Models/Checkpoint"))) Mesh->SetRelativeLocation(FVector(0, 0, 80.f));
	}
	Lamp->SetIntensity(FMath::FInterpTo(Lamp->Intensity, bActive ? 5000.f : 0.f, Dt, 4.f));
	if (ALumiCharacter* C = Player())
		if (FVector::Dist2D(C->GetActorLocation(), GetActorLocation()) < 150.f && FMath::Abs(Feet(C).Z - GetActorLocation().Z) < 250.f)
			if (ALumiGameMode* G = GM()) G->ReachCheckpoint(this);
}

// ---------------- Röhren & Tore ----------------

ALumiPortal::ALumiPortal()
{
	PrimaryActorTick.bCanEverTick = true;
	Label = CreateDefaultSubobject<UTextRenderComponent>(TEXT("Label"));
	Label->SetupAttachment(Root);
	Label->SetHorizontalAlignment(EHTA_Center);
	Label->SetVerticalAlignment(EVRTA_TextCenter);
	Label->SetWorldSize(55.f);
	Swirl = CreateDefaultSubobject<UStaticMeshComponent>(TEXT("Swirl"));
	Swirl->SetupAttachment(Root);
	Swirl->SetCollisionEnabled(ECollisionEnabled::NoCollision);
}

void ALumiPortal::Setup(const FString& InTargetType, int32 InTargetIndex, const FString& InName, bool bInLocked, bool bInPipe, float TopCm)
{
	TargetType = InTargetType; TargetIndex = InTargetIndex; Title = InName; bLocked = bInLocked; bPipe = bInPipe;
	Radius = bPipe ? 290.f : 260.f;
	// Röhre/Tor selbst ist Teil der importierten Szenerie – hier nur Schild und leuchtende Öffnung
	const FLinearColor Col = bLocked ? FLinearColor(0.3f, 0.3f, 0.35f) : (TargetType == TEXT("bonus") ? FLinearColor(1.f, 0.82f, 0.25f) : FLinearColor(0.44f, 0.91f, 0.85f));
	Swirl->SetStaticMesh(Lumi::Shape(TEXT("Cylinder")));
	Swirl->SetMaterial(0, Lumi::Tinted(Swirl, Col));
	if (bPipe) { Swirl->SetRelativeLocation(FVector(0, 0, TopCm)); Swirl->SetRelativeScale3D(FVector(2.2f, 2.2f, 0.03f)); }
	else { Swirl->SetRelativeLocation(FVector(0, 0, 170.f)); Swirl->SetRelativeScale3D(FVector(3.0f, 3.0f, 0.03f)); Swirl->SetRelativeRotation(FRotator(90.f, 0.f, 0.f)); }
	Label->SetText(FText::FromString(bLocked ? Title + TEXT("  (verschlossen)") : Title));
	Label->SetTextRenderColor(bLocked ? FColor(136, 136, 136) : (TargetType == TEXT("bonus") ? FColor(255, 210, 63) : FColor(111, 232, 216)));
	Label->SetRelativeLocation(FVector(0, 0, (bPipe ? TopCm : 0.f) + 300.f));
}

void ALumiPortal::Tick(float Dt)
{
	Super::Tick(Dt);
	// Schild zur Kamera drehen
	if (APlayerCameraManager* Cam = UGameplayStatics::GetPlayerCameraManager(this, 0))
	{
		const FVector D = Cam->GetCameraLocation() - Label->GetComponentLocation();
		Label->SetWorldRotation(FRotator(0.f, D.Rotation().Yaw, 0.f));
	}
	if (bPipe) Swirl->AddLocalRotation(FRotator(0.f, 86.f * Dt, 0.f));
}

// ---------------- Plattformen ----------------

ALumiPlatform::ALumiPlatform()
{
	Mesh->SetCollisionEnabled(ECollisionEnabled::QueryAndPhysics);
	Mesh->SetCollisionProfileName(UCollisionProfile::BlockAll_ProfileName);
	Mesh->SetMobility(EComponentMobility::Movable);
	Root->SetMobility(EComponentMobility::Movable);
}

void ALumiPlatform::Shape(bool bCyl, float RCm, float WCm, float DCm, float HCm, const FLinearColor& Color)
{
	Mesh->SetStaticMesh(Lumi::Shape(bCyl ? TEXT("Cylinder") : TEXT("Cube")));
	Mesh->SetRelativeScale3D(bCyl ? FVector(RCm / 50.f, RCm / 50.f, HCm / 100.f) : FVector(WCm / 100.f, DCm / 100.f, HCm / 100.f));
	Mesh->SetMaterial(0, Lumi::Tinted(Mesh, Color));
}

ALumiMover::ALumiMover() { PrimaryActorTick.bCanEverTick = true; PrimaryActorTick.TickGroup = TG_PrePhysics; }

void ALumiMover::Tick(float Dt)
{
	Super::Tick(Dt);
	PhaseT += Dt;
	FVector P;
	if (bCircle)
	{
		// Spiel dreht in X/Z gegen den Uhrzeigersinn; durch die Y/Z-Spiegelung bleibt die Formel gleich (cos → X, sin → Y)
		Angle += Dt * CircleSpeed;
		P = CircleCenter + FVector(FMath::Cos(Angle) * CircleR, FMath::Sin(Angle) * CircleR, 0.f);
	}
	else
	{
		const float T = (1.f - FMath::Cos(PhaseT / FMath::Max(0.01f, Period) * 2.f * PI)) / 2.f;
		P = FMath::Lerp(From, To, T);
	}
	SetActorLocation(P);
}

ALumiCrumble::ALumiCrumble() { PrimaryActorTick.bCanEverTick = true; }

void ALumiCrumble::Tick(float Dt)
{
	Super::Tick(Dt);
	if (BaseScale.IsZero()) BaseScale = Mesh->GetRelativeScale3D();
	const FVector S0 = BaseScale;
	ALumiCharacter* C = Player();
	if (State == 0 && C && C->GetMovementBase() == Mesh) { State = 1; T = 0.f; }
	if (State == 1)
	{
		T += Dt;
		SetActorLocation(Home + FVector(FMath::FRandRange(-6.f, 6.f), FMath::FRandRange(-6.f, 6.f), 0.f));
		if (T > 0.55f) { State = 2; T = 0.f; Vz = 0.f; Mesh->SetCollisionEnabled(ECollisionEnabled::NoCollision); if (ALumiGameMode* G = GM()) G->PlaySfx(TEXT("crumble")); }
	}
	else if (State == 2)
	{
		T += Dt; Vz -= 3000.f * Dt;
		AddActorWorldOffset(FVector(0, 0, Vz * Dt));
		AddActorLocalRotation(FRotator(0.f, 0.f, 46.f * Dt));
		if (T > 3.2f)
		{
			State = 0; SetActorLocation(Home); SetActorRotation(FRotator::ZeroRotator);
			Mesh->SetCollisionEnabled(ECollisionEnabled::QueryAndPhysics);
			Grow = 0.01f;
		}
	}
	if (Grow < 1.f) { Grow = FMath::Min(1.f, Grow + Dt * 3.f); Mesh->SetRelativeScale3D(S0 * Grow); }
}

ALumiBlink::ALumiBlink() { PrimaryActorTick.bCanEverTick = true; }

void ALumiBlink::Tick(float Dt)
{
	Super::Tick(Dt);
	if (!MID) MID = Cast<UMaterialInstanceDynamic>(Mesh->GetMaterial(0));
	const float Per = FMath::Max(0.1f, Period);
	const float T = FMath::Fmod(Time() + Group * Per / 2.f, Per) / Per;
	const bool bOn = T < 0.5f;
	const bool bWarn = T > 0.38f && T < 0.5f;
	Mesh->SetCollisionEnabled(bOn ? ECollisionEnabled::QueryAndPhysics : ECollisionEnabled::NoCollision);
	Mesh->SetVisibility(bOn || FMath::Fmod(Time(), 0.5f) < 0.12f);
	if (MID) MID->SetVectorParameterValue(TEXT("Color"), bWarn && FMath::Sin(Time() * 40.f) > 0.f ? FLinearColor::White : Col);
}

ALumiGhost::ALumiGhost() { PrimaryActorTick.bCanEverTick = true; }

void ALumiGhost::Tick(float Dt)
{
	Super::Tick(Dt);
	// unsichtbare Plattform: nur in Lumis Nähe sichtbar (Kollision immer da)
	ALumiCharacter* C = Player();
	Mesh->SetVisibility(C && FVector::Dist(Feet(C), GetActorLocation()) < 600.f);
}

ALumiBouncer::ALumiBouncer()
{
	PrimaryActorTick.bCanEverTick = true;
	Mesh->SetCollisionEnabled(ECollisionEnabled::QueryAndPhysics);
	Mesh->SetCollisionProfileName(UCollisionProfile::BlockAll_ProfileName);
}

void ALumiBouncer::Tick(float Dt)
{
	Super::Tick(Dt);
	if (!Mesh->GetStaticMesh())
	{
		Lumi::SetModelOrShape(Mesh, TEXT("/Game/Lumi/Models/Bouncer"), TEXT("Cylinder"), FVector(190.f, 190.f, 72.f), FLinearColor(1.f, 0.48f, 0.72f));
		if (!Lumi::FindMesh(TEXT("/Game/Lumi/Models/Bouncer"))) Mesh->SetRelativeLocation(FVector(0, 0, 36.f));
	}
	if (BaseScale.IsZero()) BaseScale = Mesh->GetRelativeScale3D();
	if (Wobble > 0.f) Wobble -= Dt;
	const float K = Wobble > 0.f ? FMath::Sin(Wobble * 30.f) * Wobble * 1.2f : 0.f;
	Mesh->SetRelativeScale3D(BaseScale * FVector(1.f + K * 0.3f, 1.f + K * 0.3f, 1.f - K * 0.6f));
}

// ---------------- Gefahren & Helfer ----------------

ALumiUpdraft::ALumiUpdraft() { PrimaryActorTick.bCanEverTick = true; }

void ALumiUpdraft::Tick(float Dt)
{
	Super::Tick(Dt);
	if (!Mesh->GetStaticMesh())
	{
		Mesh->SetStaticMesh(Lumi::Shape(TEXT("Cylinder")));
		// leuchtender Ring am Boden markiert den Aufwind (die Luftsäule selbst ist ein Effekt für Phase 2)
		Mesh->SetMaterial(0, Lumi::Tinted(Mesh, FLinearColor(0.8f, 0.95f, 1.f)));
		Mesh->SetRelativeScale3D(FVector(R / 50.f, R / 50.f, 0.03f));
		Mesh->SetRelativeLocation(FVector(0, 0, 5.f));
	}
	ALumiCharacter* C = Player();
	if (!C) return;
	const FVector F = Feet(C);
	const FVector P = GetActorLocation();
	if (FVector::Dist2D(F, P) < R && F.Z > Y0 - 100.f && F.Z < Y1) C->AddUpdraft(Strength, Dt);
}

ALumiGeyser::ALumiGeyser()
{
	PrimaryActorTick.bCanEverTick = true;
	Jet = CreateDefaultSubobject<UStaticMeshComponent>(TEXT("Jet"));
	Jet->SetupAttachment(Root);
	Jet->SetCollisionEnabled(ECollisionEnabled::NoCollision);
}

void ALumiGeyser::Tick(float Dt)
{
	Super::Tick(Dt);
	if (!Jet->GetStaticMesh())
	{
		Mesh->SetStaticMesh(Lumi::Shape(TEXT("Cylinder")));
		Mesh->SetRelativeScale3D(FVector(2.4f, 2.4f, 0.1f));
		Mesh->SetMaterial(0, Lumi::Tinted(Mesh, FLinearColor(0.25f, 0.15f, 0.12f)));
		Jet->SetStaticMesh(Lumi::Shape(TEXT("Cylinder")));
		Jet->SetRelativeScale3D(FVector(1.8f, 1.8f, 6.f));
		Jet->SetRelativeLocation(FVector(0, 0, 300.f));
		Jet->SetMaterial(0, Lumi::Tinted(Jet, FLinearColor(1.f, 0.55f, 0.1f)));
	}
	const float Per = FMath::Max(2.f, Period);
	const float T = FMath::Fmod(Time() + PhaseT, Per);
	const bool bErupt = T >= Per - 1.2f;
	const bool bWarn = !bErupt && T >= Per - 1.9f;
	Jet->SetVisibility(bErupt);
	Mesh->SetRelativeScale3D(FVector(2.4f, 2.4f, bWarn ? 0.1f + FMath::Abs(FMath::Sin(Time() * 30.f)) * 0.08f : 0.1f));
	if (bErupt)
	{
		Jet->SetRelativeScale3D(FVector(1.8f + FMath::Sin(Time() * 30.f) * 0.18f, 1.8f + FMath::Cos(Time() * 30.f) * 0.18f, 6.f));
		if (ALumiCharacter* C = Player())
		{
			const FVector F = Feet(C);
			if (FVector::Dist2D(F, GetActorLocation()) < 110.f && F.Z < GetActorLocation().Z + 600.f && F.Z > GetActorLocation().Z - 100.f) C->Hurt(GetActorLocation());
		}
	}
}

ALumiFirebar::ALumiFirebar()
{
	PrimaryActorTick.bCanEverTick = true;
	Pivot = CreateDefaultSubobject<USceneComponent>(TEXT("Pivot"));
	Pivot->SetupAttachment(Root);
	Mesh->SetCollisionEnabled(ECollisionEnabled::QueryAndPhysics);
	Mesh->SetCollisionProfileName(UCollisionProfile::BlockAll_ProfileName);
}

void ALumiFirebar::Setup(float LenM, float InSpeed, int32 Balls, const FLinearColor& Color)
{
	Speed = InSpeed;
	Mesh->SetStaticMesh(Lumi::Shape(TEXT("Cylinder")));
	Mesh->SetRelativeScale3D(FVector(0.6f, 0.6f, 0.8f));
	Mesh->SetRelativeLocation(FVector(0, 0, -40.f));
	Mesh->SetMaterial(0, Lumi::Tinted(Mesh, FLinearColor(0.29f, 0.23f, 0.37f)));
	UMaterialInterface* Mat = Lumi::Tinted(this, Color * 3.f);
	for (int32 i = 0; i < Balls; i++)
	{
		UStaticMeshComponent* B = NewObject<UStaticMeshComponent>(this);
		B->SetupAttachment(Pivot);
		B->SetStaticMesh(Lumi::Shape(TEXT("Sphere")));
		B->SetRelativeScale3D(FVector(0.64f));
		B->SetRelativeLocation(FVector((i + 0.6f) * Lumi::ToUELen(LenM) / Balls, 0.f, 0.f));
		B->SetMaterial(0, Mat);
		B->SetCollisionEnabled(ECollisionEnabled::NoCollision);
		B->RegisterComponent();
		BallMeshes.Add(B);
	}
	UPointLightComponent* L = NewObject<UPointLightComponent>(this);
	L->SetupAttachment(Root); L->SetIntensity(2500.f); L->SetLightColor(Color); L->SetAttenuationRadius(Lumi::ToUELen(LenM) + 300.f); L->SetCastShadows(false);
	L->RegisterComponent();
}

void ALumiFirebar::Tick(float Dt)
{
	Super::Tick(Dt);
	// rotation.y im rechtshändigen Spiel → negativer Yaw im linkshändigen Unreal
	Pivot->SetRelativeRotation(FRotator(0.f, -FMath::RadiansToDegrees(Time() * Speed), 0.f));
	if (ALumiCharacter* C = Player())
		for (UStaticMeshComponent* B : BallMeshes)
			if (FVector::Dist(B->GetComponentLocation(), C->GetActorLocation()) < 32.f + 55.f) { C->Hurt(B->GetComponentLocation()); break; }
}

ALumiHazardPlane::ALumiHazardPlane() {}

void ALumiHazardPlane::Setup(float MinX, float MaxX, float MinZ, float MaxZ, float Level, const FString& Style)
{
	const FVector A = Lumi::ToUE(MinX, Level, MinZ), B = Lumi::ToUE(MaxX, Level, MaxZ);
	Area = FBox2D(FVector2D(FMath::Min(A.X, B.X), FMath::Min(A.Y, B.Y)), FVector2D(FMath::Max(A.X, B.X), FMath::Max(A.Y, B.Y)));
	LevelCm = A.Z;
	SetActorLocation(FVector(Area.GetCenter().X, Area.GetCenter().Y, LevelCm));
	FLinearColor Col(0.15f, 0.45f, 0.85f); // Wasser
	if (Style == TEXT("lava")) Col = FLinearColor(3.f, 0.9f, 0.15f);
	else if (Style == TEXT("crystal")) Col = FLinearColor(0.35f, 0.75f, 1.f);
	else if (Style == TEXT("desert")) Col = FLinearColor(0.75f, 0.6f, 0.35f);
	else if (Style == TEXT("fog")) Col = FLinearColor(0.4f, 0.3f, 0.65f);
	else if (Style == TEXT("sky")) Col = FLinearColor(0.95f, 0.95f, 1.f);
	else if (Style == TEXT("snow") || Style == TEXT("ice")) Col = FLinearColor(0.6f, 0.8f, 0.95f);
	Mesh->SetStaticMesh(Lumi::Shape(TEXT("Plane")));
	Mesh->SetRelativeScale3D(FVector(Area.GetSize().X / 100.f, Area.GetSize().Y / 100.f, 1.f));
	Mesh->SetMaterial(0, Lumi::Tinted(Mesh, Col));
}

// ---------------- Gegner ----------------

ALumiEnemy::ALumiEnemy() { PrimaryActorTick.bCanEverTick = true; }

void ALumiEnemy::Setup(const FString& InType, const FString& ModelPath, float RangeM, bool bInAxisX, float SpeedMs, bool bInChase)
{
	Type = InType; Range = Lumi::ToUELen(RangeM); bAxisX = bInAxisX; Speed = Lumi::ToUELen(SpeedMs); bChase = bInChase;
	Home = GetActorLocation(); T = FMath::FRand() * 10.f;
	Radius = Type == TEXT("flatterling") ? 55.f : 62.f;
	Height = Type == TEXT("flatterling") ? 90.f : 115.f;
	bStompable = Type != TEXT("dornling");
	if (Type == TEXT("flatterling")) Home.Z += 180.f;
	SetActorLocation(Home);
	Lumi::SetModelOrShape(Mesh, ModelPath, TEXT("Sphere"), FVector(Radius * 2.f, Radius * 2.f, Height), Type == TEXT("dornling") ? FLinearColor(0.5f, 0.3f, 0.6f) : FLinearColor(0.55f, 0.45f, 0.8f));
	if (!Lumi::FindMesh(ModelPath)) Mesh->SetRelativeLocation(FVector(0, 0, Height / 2.f));
}

void ALumiEnemy::Defeat()
{
	if (!bAlive) return;
	bAlive = false; Dying = 0.4f;
	if (ALumiGameMode* G = GM()) { G->PlaySfx(TEXT("stomp")); G->SpawnSparks(GetActorLocation(), 1); }
}

void ALumiEnemy::Tick(float Dt)
{
	Super::Tick(Dt);
	if (!bAlive)
	{
		Dying -= Dt;
		SetActorScale3D(FVector(FMath::Max(0.01f, Dying / 0.4f)));
		if (Dying <= 0.f) Destroy();
		return;
	}
	T += Dt;
	ALumiCharacter* C = Player();
	FVector P = GetActorLocation();
	FVector Goal;
	if (bChase && C && FVector::Dist2D(C->GetActorLocation(), Home) < Range * 2.f + 600.f && FMath::Abs(Feet(C).Z - Home.Z) < 300.f)
	{
		Goal = C->GetActorLocation(); Goal.Z = P.Z;
		const FVector D = (Goal - Home).GetClampedToMaxSize(Range * 2.f);
		Goal = Home + FVector(D.X, D.Y, 0.f);
		P += (Goal - P).GetClampedToMaxSize(Speed * 1.3f * Dt);
	}
	else
	{
		// hin und her entlang der Achse
		const float Off = FMath::Sin(T * Speed / FMath::Max(1.f, Range)) * Range;
		Goal = Home + (bAxisX ? FVector(Off, 0, 0) : FVector(0, Off, 0));
		P += (Goal - P).GetClampedToMaxSize(Speed * 1.5f * Dt);
	}
	if (Type == TEXT("flatterling")) P.Z = Home.Z + FMath::Sin(T * 3.f) * 25.f;
	const FVector Move = P - GetActorLocation();
	SetActorLocation(P);
	if (Move.SizeSquared2D() > 1.f) SetActorRotation(FRotator(0.f, Move.Rotation().Yaw, 0.f));

	if (!C) return;
	const FVector F = Feet(C);
	const float Base = P.Z, Top = P.Z + Height;
	if (FVector::Dist2D(F, P) < Radius + 40.f && F.Z < Top + 10.f && F.Z + 125.f > Base)
	{
		const bool bFromAbove = C->GetVelocity().Z < 0.f && F.Z > Base + Height * 0.5f;
		if (bFromAbove && bStompable) { Defeat(); C->Bounce(12.f); }
		else if (C->IsSpinning() && bStompable) Defeat();
		else C->Hurt(P);
	}
}

ALumiCrate::ALumiCrate()
{
	Mesh->SetCollisionEnabled(ECollisionEnabled::QueryAndPhysics);
	Mesh->SetCollisionProfileName(UCollisionProfile::BlockAll_ProfileName);
}

void ALumiCrate::BeginPlay()
{
	Super::BeginPlay();
	Lumi::SetModelOrShape(Mesh, TEXT("/Game/Lumi/Models/Crate"), TEXT("Cube"), FVector(100.f), FLinearColor(0.75f, 0.5f, 0.28f));
	if (!Lumi::FindMesh(TEXT("/Game/Lumi/Models/Crate"))) Mesh->SetRelativeLocation(FVector(0, 0, 50.f));
}

void ALumiCrate::Smash()
{
	if (bBroken) return;
	bBroken = true;
	SetActorHiddenInGame(true);
	SetActorEnableCollision(false);
	if (ALumiGameMode* G = GM())
	{
		G->PlaySfx(TEXT("crate"));
		G->SpawnSparks(GetActorLocation(), Sparks);
		if (!MoonId.IsEmpty()) G->SpawnMoon(GetActorLocation() + FVector(0, 0, 150.f), MoonId);
	}
}

ALumiPoundSpot::ALumiPoundSpot() { PrimaryActorTick.bCanEverTick = true; }

void ALumiPoundSpot::Tick(float Dt)
{
	Super::Tick(Dt);
	if (!Mesh->GetStaticMesh())
	{
		Mesh->SetStaticMesh(Lumi::Shape(TEXT("Cylinder")));
		Mesh->SetRelativeScale3D(FVector(2.6f, 2.6f, 0.04f));
		Mesh->SetRelativeLocation(FVector(0, 0, 5.f));
		Mesh->SetMaterial(0, Lumi::Tinted(Mesh, FLinearColor(1.f, 0.85f, 0.3f)));
	}
	const float K = 1.f + FMath::Sin(Time() * 4.f) * 0.06f;
	Mesh->SetRelativeScale3D(FVector(2.6f * K, 2.6f * K, 0.04f));
}

ALumiNPC::ALumiNPC()
{
	PrimaryActorTick.bCanEverTick = true;
	Label = CreateDefaultSubobject<UTextRenderComponent>(TEXT("Label"));
	Label->SetupAttachment(Root);
	Label->SetHorizontalAlignment(EHTA_Center);
	Label->SetWorldSize(40.f);
	Label->SetRelativeLocation(FVector(0, 0, 230.f));
	Mesh->SetCollisionEnabled(ECollisionEnabled::QueryAndPhysics);
	Mesh->SetCollisionProfileName(UCollisionProfile::BlockAll_ProfileName);
}

void ALumiNPC::Setup(const FString& InKind, int32 InQuest, const FString& InText, const FString& ModelPath)
{
	Kind = InKind; Quest = InQuest; Text = InText;
	const FLinearColor Col = Kind == TEXT("shop") ? FLinearColor(1.f, 0.7f, 0.3f) : Kind == TEXT("lost") ? FLinearColor(0.6f, 0.8f, 1.f) : FLinearColor(0.75f, 1.f, 0.6f);
	Lumi::SetModelOrShape(Mesh, ModelPath, TEXT("Cylinder"), FVector(70.f, 70.f, 150.f), Col);
	bModel = Lumi::FindMesh(ModelPath) != nullptr;
	Label->SetText(FText::FromString(Kind == TEXT("quest") ? TEXT("!") : Kind == TEXT("shop") ? TEXT("Laden") : TEXT("?")));
	Label->SetTextRenderColor(FColor(255, 230, 120));
}

void ALumiNPC::Tick(float Dt)
{
	Super::Tick(Dt);
	if (APlayerCameraManager* Cam = UGameplayStatics::GetPlayerCameraManager(this, 0))
		Label->SetWorldRotation(FRotator(0.f, (Cam->GetCameraLocation() - Label->GetComponentLocation()).Rotation().Yaw, 0.f));
	Mesh->SetRelativeLocation(FVector(0, 0, (bModel ? 0.f : 75.f) + FMath::Abs(FMath::Sin(Time() * 3.f)) * 8.f));
}

// ---------------- Boss ----------------

ALumiBoss::ALumiBoss() { PrimaryActorTick.bCanEverTick = true; }

void ALumiBoss::Setup(const FString& InType, const FString& ModelPath, float ArenaRM, int32 InHp)
{
	Type = InType; ArenaR = Lumi::ToUELen(ArenaRM); Hp = MaxHp = FMath::Max(1, InHp); Center = GetActorLocation();
	Lumi::SetModelOrShape(Mesh, ModelPath, TEXT("Sphere"), FVector(400.f), FLinearColor(0.6f, 0.3f, 0.5f));
	if (!Lumi::FindMesh(ModelPath)) Mesh->SetRelativeLocation(FVector(0, 0, 200.f));
}

bool ALumiBoss::TryHit(const FVector& From)
{
	if (!bAlive || HitCd > 0.f) return false;
	Hp--; HitCd = 1.2f;
	if (ALumiGameMode* G = GM()) { G->PlaySfx(TEXT("bosshit")); G->Toast(FString::Printf(TEXT("Treffer! %d / %d"), MaxHp - Hp, MaxHp), 1.5f); }
	if (Hp <= 0) { bAlive = false; Dying = 2.5f; }
	return true;
}

void ALumiBoss::Tick(float Dt)
{
	Super::Tick(Dt);
	T += Dt;
	if (HitCd > 0.f) HitCd -= Dt;
	if (!bAlive)
	{
		Dying -= Dt;
		SetActorScale3D(FVector(FMath::Max(0.01f, Dying / 2.5f)));
		AddActorLocalRotation(FRotator(0.f, (240.f + (2.5f - Dying) * 300.f) * Dt, 0.f));
		if (Dying <= 0.f) { if (ALumiGameMode* G = GM()) G->BossDefeated(this); Destroy(); }
		return;
	}
	// Phase 1: kreist durch die Arena und verfolgt Lumi langsam; Angriffs-Muster der 8 Bosse folgen in Phase 2
	ALumiCharacter* C = Player();
	const float Orbit = ArenaR * 0.45f;
	FVector Goal = Center + FVector(FMath::Cos(T * 0.4f) * Orbit, FMath::Sin(T * 0.4f) * Orbit, 0.f);
	if (C && FMath::Fmod(T, 8.f) > 5.f) { Goal = C->GetActorLocation(); Goal.Z = Center.Z; }
	FVector P = GetActorLocation();
	P += (Goal - P).GetClampedToMaxSize((HitCd > 0.f ? 150.f : 420.f) * Dt);
	P.Z = Center.Z + FMath::Abs(FMath::Sin(T * 2.f)) * 40.f;
	SetActorLocation(P);
	if (C)
	{
		SetActorRotation(FRotator(0.f, (C->GetActorLocation() - P).Rotation().Yaw, 0.f));
		const float R = FMath::Max(150.f, Mesh->Bounds.SphereRadius * 0.55f);
		const FVector F = Feet(C);
		if (FVector::Dist2D(F, P) < R + 40.f && F.Z < P.Z + R * 1.6f)
		{
			const bool bFromAbove = C->GetVelocity().Z < 0.f && F.Z > P.Z + R * 0.8f;
			if (bFromAbove) { TryHit(F); C->Bounce(16.f); }
			else if (HitCd <= 0.f) C->Hurt(P);
		}
	}
}
