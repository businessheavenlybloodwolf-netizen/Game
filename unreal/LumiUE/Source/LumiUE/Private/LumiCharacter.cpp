#include "LumiCharacter.h"
#include "LumiGameMode.h"
#include "LumiActors.h"
#include "LumiTypes.h"
#include "Camera/CameraComponent.h"
#include "Components/CapsuleComponent.h"
#include "Components/StaticMeshComponent.h"
#include "GameFramework/CharacterMovementComponent.h"
#include "GameFramework/SpringArmComponent.h"
#include "EnhancedInputComponent.h"
#include "EnhancedInputSubsystems.h"
#include "InputAction.h"
#include "InputMappingContext.h"
#include "InputModifiers.h"
#include "Kismet/GameplayStatics.h"

ALumiCharacter::ALumiCharacter()
{
	PrimaryActorTick.bCanEverTick = true;
	// Spieler-Zylinder im Web-Spiel: Radius 0,4 m, Höhe 1,25 m
	GetCapsuleComponent()->InitCapsuleSize(40.f, 62.5f);

	bUseControllerRotationYaw = false;
	bUseControllerRotationPitch = false;
	bUseControllerRotationRoll = false;

	UCharacterMovementComponent* M = GetCharacterMovement();
	M->bOrientRotationToMovement = true;
	M->RotationRate = FRotator(0.f, 1080.f, 0.f);
	M->MaxWalkSpeed = RunSpeed;
	M->MaxAcceleration = 6000.f;            // ACC_G 60 m/s²
	M->BrakingDecelerationWalking = 6000.f;
	M->BrakingDecelerationFalling = 0.f;
	M->GroundFriction = 8.f;
	M->AirControl = 0.45f;                  // ACC_A 26 / ACC_G 60
	M->AirControlBoostMultiplier = 1.f;
	M->GravityScale = 3800.f / 980.f;       // GRAV 38 m/s²
	M->JumpZVelocity = JumpSpeed;
	M->MaxStepHeight = 42.f;                // Stufenhöhe 0,42 m
	M->SetWalkableFloorAngle(50.f);
	M->bCanWalkOffLedges = true;
	M->PerchRadiusThreshold = 10.f;
	JumpMaxCount = 1;                       // Doppelsprung machen wir selbst (andere Höhe)

	Boom = CreateDefaultSubobject<USpringArmComponent>(TEXT("Boom"));
	Boom->SetupAttachment(RootComponent);
	Boom->TargetArmLength = 800.f;
	Boom->SocketOffset = FVector(0.f, 0.f, 120.f);
	Boom->bUsePawnControlRotation = true;
	Boom->bEnableCameraLag = true;
	Boom->CameraLagSpeed = 10.f;
	Boom->ProbeSize = 20.f;

	Camera = CreateDefaultSubobject<UCameraComponent>(TEXT("Camera"));
	Camera->SetupAttachment(Boom, USpringArmComponent::SocketName);
	Camera->bUsePawnControlRotation = false;
	Camera->SetFieldOfView(60.f);

	Body = CreateDefaultSubobject<UStaticMeshComponent>(TEXT("Body"));
	Body->SetupAttachment(RootComponent);
	Body->SetCollisionEnabled(ECollisionEnabled::NoCollision);
	Body->SetRelativeLocation(FVector(0.f, 0.f, -62.5f)); // Modell-Füße auf Kapselboden
}

void ALumiCharacter::BeginPlay()
{
	Super::BeginPlay();
	Lumi::SetModelOrShape(Body, TEXT("/Game/Lumi/Models/Lumi"), TEXT("Sphere"), FVector(90.f, 90.f, 110.f), FLinearColor(1.f, 0.75f, 0.85f));
	bModel = Lumi::FindMesh(TEXT("/Game/Lumi/Models/Lumi")) != nullptr;
	if (!bModel) Body->SetRelativeLocation(FVector::ZeroVector);
}

ALumiGameMode* ALumiCharacter::GM() const
{
	return Cast<ALumiGameMode>(UGameplayStatics::GetGameMode(this));
}

bool ALumiCharacter::IsFalling() const
{
	return GetCharacterMovement()->IsFalling();
}

// ---------------- Eingabe (Enhanced Input, komplett in C++ angelegt – keine Assets nötig) ----------------

static UInputAction* MakeAction(UObject* Outer, const TCHAR* Name, EInputActionValueType Type)
{
	UInputAction* A = NewObject<UInputAction>(Outer, Name);
	A->ValueType = Type;
	return A;
}

void ALumiCharacter::BuildInput()
{
	if (Mapping) return;
	Mapping = NewObject<UInputMappingContext>(this, TEXT("LumiMapping"));
	MoveAction = MakeAction(this, TEXT("Move"), EInputActionValueType::Axis2D);
	LookAction = MakeAction(this, TEXT("Look"), EInputActionValueType::Axis2D);
	JumpAction = MakeAction(this, TEXT("Jump"), EInputActionValueType::Boolean);
	SpinAction = MakeAction(this, TEXT("Spin"), EInputActionValueType::Boolean);
	PoundAction = MakeAction(this, TEXT("Pound"), EInputActionValueType::Boolean);
	InteractAction = MakeAction(this, TEXT("Interact"), EInputActionValueType::Boolean);
	MenuAction = MakeAction(this, TEXT("Menu"), EInputActionValueType::Boolean);
	GraphicsAction = MakeAction(this, TEXT("Graphics"), EInputActionValueType::Boolean);
	FrameGenAction = MakeAction(this, TEXT("FrameGen"), EInputActionValueType::Boolean);
	RayTracingAction = MakeAction(this, TEXT("RayTracing"), EInputActionValueType::Boolean);
	QuitAction = MakeAction(this, TEXT("Quit"), EInputActionValueType::Boolean);
	// Menü- und Grafiktasten funktionieren auch in der Pause
	for (UInputAction* A : { MenuAction.Get(), InteractAction.Get(), GraphicsAction.Get(), FrameGenAction.Get(), RayTracingAction.Get(), QuitAction.Get() }) A->bTriggerWhenPaused = true;

	auto Swizzle = [this]() { UInputModifierSwizzleAxis* S = NewObject<UInputModifierSwizzleAxis>(this); S->Order = EInputAxisSwizzle::YXZ; return S; };
	auto Negate = [this]() { return NewObject<UInputModifierNegate>(this); };

	// Bewegung: WASD / Pfeile / linker Stick
	Mapping->MapKey(MoveAction, EKeys::W).Modifiers.Add(Swizzle());
	{ FEnhancedActionKeyMapping& K = Mapping->MapKey(MoveAction, EKeys::S); K.Modifiers.Add(Swizzle()); K.Modifiers.Add(Negate()); }
	Mapping->MapKey(MoveAction, EKeys::A).Modifiers.Add(Negate());
	Mapping->MapKey(MoveAction, EKeys::D);
	Mapping->MapKey(MoveAction, EKeys::Up).Modifiers.Add(Swizzle());
	{ FEnhancedActionKeyMapping& K = Mapping->MapKey(MoveAction, EKeys::Down); K.Modifiers.Add(Swizzle()); K.Modifiers.Add(Negate()); }
	Mapping->MapKey(MoveAction, EKeys::Left).Modifiers.Add(Negate());
	Mapping->MapKey(MoveAction, EKeys::Right);
	{ FEnhancedActionKeyMapping& K = Mapping->MapKey(MoveAction, EKeys::Gamepad_Left2D); K.Modifiers.Add(NewObject<UInputModifierDeadZone>(this)); }

	// Kamera: Maus / rechter Stick
	{ FEnhancedActionKeyMapping& K = Mapping->MapKey(LookAction, EKeys::Mouse2D); UInputModifierNegate* N = Negate(); N->bX = false; N->bY = true; N->bZ = false; K.Modifiers.Add(N); }
	{ FEnhancedActionKeyMapping& K = Mapping->MapKey(LookAction, EKeys::Gamepad_Right2D); K.Modifiers.Add(NewObject<UInputModifierDeadZone>(this));
	  UInputModifierScalar* S = NewObject<UInputModifierScalar>(this); S->Scalar = FVector(4.0, -3.0, 1.0); K.Modifiers.Add(S); }

	Mapping->MapKey(JumpAction, EKeys::SpaceBar);
	Mapping->MapKey(JumpAction, EKeys::Gamepad_FaceButton_Bottom);
	Mapping->MapKey(SpinAction, EKeys::LeftMouseButton);
	Mapping->MapKey(SpinAction, EKeys::J);
	Mapping->MapKey(SpinAction, EKeys::Gamepad_FaceButton_Left);
	Mapping->MapKey(PoundAction, EKeys::LeftShift);
	Mapping->MapKey(PoundAction, EKeys::C);
	Mapping->MapKey(PoundAction, EKeys::Gamepad_FaceButton_Right);
	Mapping->MapKey(PoundAction, EKeys::Gamepad_LeftTrigger);
	Mapping->MapKey(InteractAction, EKeys::E);
	Mapping->MapKey(InteractAction, EKeys::Gamepad_FaceButton_Top);
	Mapping->MapKey(MenuAction, EKeys::Escape);
	Mapping->MapKey(MenuAction, EKeys::Gamepad_Special_Right);
	Mapping->MapKey(GraphicsAction, EKeys::F2);
	Mapping->MapKey(GraphicsAction, EKeys::Gamepad_Special_Left);
	Mapping->MapKey(FrameGenAction, EKeys::F3);
	Mapping->MapKey(RayTracingAction, EKeys::F4);
	Mapping->MapKey(QuitAction, EKeys::F10);
}

void ALumiCharacter::PawnClientRestart()
{
	Super::PawnClientRestart();
	BuildInput();
	if (APlayerController* PC = Cast<APlayerController>(GetController()))
		if (UEnhancedInputLocalPlayerSubsystem* Sub = ULocalPlayer::GetSubsystem<UEnhancedInputLocalPlayerSubsystem>(PC->GetLocalPlayer()))
		{
			Sub->ClearAllMappings();
			Sub->AddMappingContext(Mapping, 0);
		}
}

void ALumiCharacter::SetupPlayerInputComponent(UInputComponent* PlayerInputComponent)
{
	Super::SetupPlayerInputComponent(PlayerInputComponent);
	BuildInput();
	UEnhancedInputComponent* EIC = CastChecked<UEnhancedInputComponent>(PlayerInputComponent);
	EIC->BindAction(MoveAction, ETriggerEvent::Triggered, this, &ALumiCharacter::Move);
	EIC->BindAction(LookAction, ETriggerEvent::Triggered, this, &ALumiCharacter::Look);
	EIC->BindAction(JumpAction, ETriggerEvent::Started, this, &ALumiCharacter::JumpPressed);
	EIC->BindAction(JumpAction, ETriggerEvent::Completed, this, &ALumiCharacter::JumpReleased);
	EIC->BindAction(SpinAction, ETriggerEvent::Started, this, &ALumiCharacter::SpinPressed);
	EIC->BindAction(PoundAction, ETriggerEvent::Started, this, &ALumiCharacter::PoundPressed);
	EIC->BindAction(InteractAction, ETriggerEvent::Started, this, &ALumiCharacter::InteractPressed);
	EIC->BindAction(MenuAction, ETriggerEvent::Started, this, &ALumiCharacter::MenuPressed);
	EIC->BindAction(GraphicsAction, ETriggerEvent::Started, this, &ALumiCharacter::GraphicsPressed);
	EIC->BindAction(FrameGenAction, ETriggerEvent::Started, this, &ALumiCharacter::FrameGenPressed);
	EIC->BindAction(RayTracingAction, ETriggerEvent::Started, this, &ALumiCharacter::RayTracingPressed);
	EIC->BindAction(QuitAction, ETriggerEvent::Started, this, &ALumiCharacter::QuitPressed);
}

void ALumiCharacter::Move(const FInputActionValue& V)
{
	const FVector2D In = V.Get<FVector2D>();
	if (!Controller || PoundWind > 0.f) return;
	const FRotator Yaw(0.f, Controller->GetControlRotation().Yaw, 0.f);
	AddMovementInput(FRotationMatrix(Yaw).GetUnitAxis(EAxis::X), In.Y);
	AddMovementInput(FRotationMatrix(Yaw).GetUnitAxis(EAxis::Y), In.X);
}

void ALumiCharacter::Look(const FInputActionValue& V)
{
	const FVector2D In = V.Get<FVector2D>();
	AddControllerYawInput(In.X);
	AddControllerPitchInput(In.Y);
}

void ALumiCharacter::DoJump(float Speed)
{
	UCharacterMovementComponent* M = GetCharacterMovement();
	FVector Vel = M->Velocity;
	Vel.Z = Speed;
	M->Velocity = Vel;
	M->SetMovementMode(MOVE_Falling);
	bFromBounce = false;
	Coyote = 0.f;
	JumpBuffer = 0.f;
	Squash = -0.3f;
	if (ALumiGameMode* G = GM()) G->PlaySfx(TEXT("jump"));
}

void ALumiCharacter::JumpPressed()
{
	bJumpHeld = true;
	if (bPounding || PoundWind > 0.f) return;
	if (GetCharacterMovement()->IsMovingOnGround() || Coyote > 0.f) { DoJump(JumpSpeed); return; }
	if (JumpsLeft > 0) { JumpsLeft--; DoJump(DoubleJumpSpeed); return; }
	JumpBuffer = JumpBufferTime; // kurz vor der Landung gedrückt → Sprung beim Aufkommen
}

void ALumiCharacter::JumpReleased() { bJumpHeld = false; }

void ALumiCharacter::SpinPressed()
{
	if (SpinCooldown > 0.f || bPounding) return;
	const bool bAir = GetCharacterMovement()->IsFalling();
	if (bAir && bAirSpinUsed) return;
	SpinTime = SpinDuration;
	SpinCooldown = 0.55f;
	if (bAir)
	{
		bAirSpinUsed = true;
		FVector& Vel = GetCharacterMovement()->Velocity;
		if (Vel.Z < 400.f) Vel.Z = 400.f; // kleiner Auftrieb wie im Web-Spiel
	}
	if (ALumiGameMode* G = GM()) { G->PlaySfx(TEXT("spin")); G->OnPlayerSpin(this); }
}

void ALumiCharacter::PoundPressed()
{
	if (!GetCharacterMovement()->IsFalling() || bPounding) return;
	bPounding = true;
	PoundWind = 0.18f; // kurz in der Luft stehen bleiben, dann runter
	GetCharacterMovement()->Velocity = FVector::ZeroVector;
	if (ALumiGameMode* G = GM()) G->PlaySfx(TEXT("pound"));
}

void ALumiCharacter::InteractPressed() { if (ALumiGameMode* G = GM()) G->Interact(this); }
void ALumiCharacter::MenuPressed() { if (ALumiGameMode* G = GM()) G->ToggleMenu(); }
void ALumiCharacter::GraphicsPressed() { if (ALumiGameMode* G = GM()) G->CycleGraphics(); }
void ALumiCharacter::FrameGenPressed() { if (ALumiGameMode* G = GM()) G->ToggleFrameGen(); }
void ALumiCharacter::RayTracingPressed() { if (ALumiGameMode* G = GM()) G->ToggleRayTracing(); }
void ALumiCharacter::QuitPressed() { if (ALumiGameMode* G = GM()) G->QuitGame(); }

// ---------------- Laufzeit ----------------

void ALumiCharacter::Tick(float DeltaTime)
{
	Super::Tick(DeltaTime);
	UCharacterMovementComponent* M = GetCharacterMovement();
	const float BaseGravity = GameGravity * GravityMul;
	M->GravityScale = BaseGravity / 980.f;

	if (Invuln > 0.f) Invuln -= DeltaTime;
	if (SpinCooldown > 0.f) SpinCooldown -= DeltaTime;
	if (SpinTime > 0.f) SpinTime -= DeltaTime;
	if (JumpBuffer > 0.f) JumpBuffer -= DeltaTime;

	if (M->IsMovingOnGround()) Coyote = CoyoteTime;
	else if (Coyote > 0.f) Coyote -= DeltaTime;

	if (M->IsFalling())
	{
		FVector Vel = M->Velocity;
		if (PoundWind > 0.f)
		{
			PoundWind -= DeltaTime;
			Vel = FVector::ZeroVector;
			if (PoundWind <= 0.f) Vel.Z = -PoundSpeed;
		}
		else if (bPounding) Vel = FVector(0.f, 0.f, -PoundSpeed);
		else
		{
			// variabler Sprung: losgelassen → 2,3-fache Schwerkraft nach oben (Engine wendet 1× schon an)
			if (Vel.Z > 0.f && !bJumpHeld && !bFromBounce) Vel.Z -= BaseGravity * 1.3f * DeltaTime;
			// Drehung bremst den Fall (0,35-fache Schwerkraft)
			if (SpinTime > 0.f && Vel.Z < 0.f) Vel.Z += BaseGravity * 0.65f * DeltaTime;
			Vel.Z = FMath::Max(Vel.Z, -MaxFall);
		}
		M->Velocity = Vel;
	}

	// Gestauchte/gestreckte Figur wie im Web-Spiel
	Squash = FMath::FInterpTo(Squash, 0.f, DeltaTime, 8.f);
	const float S = 1.f + Squash;
	const FVector Base = bModel ? FVector(1.f) : FVector(0.9f, 0.9f, 1.1f);
	Body->SetRelativeScale3D(Base * FVector(1.f / FMath::Sqrt(FMath::Max(0.3f, S)), 1.f / FMath::Sqrt(FMath::Max(0.3f, S)), S));
	if (SpinTime > 0.f) Body->AddLocalRotation(FRotator(0.f, 1440.f * DeltaTime, 0.f));
	else Body->SetRelativeRotation(FMath::RInterpTo(Body->GetRelativeRotation(), bModel ? Lumi::ModelFix() : FRotator::ZeroRotator, DeltaTime, 12.f));
	// Blinken bei Unverwundbarkeit
	Body->SetVisibility(Invuln <= 0.f || FMath::Fmod(Invuln, 0.16f) > 0.08f);
}

void ALumiCharacter::Landed(const FHitResult& Hit)
{
	Super::Landed(Hit);
	JumpsLeft = 1;
	bAirSpinUsed = false;
	bFromBounce = false;
	Squash = 0.25f;
	const bool bWasPounding = bPounding;
	bPounding = false;
	PoundWind = 0.f;

	ALumiGameMode* G = GM();
	// Trampolin?
	if (ALumiBouncer* B = Cast<ALumiBouncer>(Hit.GetActor()))
	{
		B->Boing();
		Bounce(B->Strength * (bWasPounding ? 1.25f : 1.f));
		return;
	}
	if (bWasPounding && G) G->OnPound(this, GetActorLocation() - FVector(0.f, 0.f, GetCapsuleComponent()->GetScaledCapsuleHalfHeight()));
	if (JumpBuffer > 0.f) DoJump(JumpSpeed);
}

void ALumiCharacter::Bounce(float StrengthMetersPerSecond)
{
	UCharacterMovementComponent* M = GetCharacterMovement();
	FVector Vel = M->Velocity;
	Vel.Z = Lumi::ToUELen(StrengthMetersPerSecond);
	M->Velocity = Vel;
	M->SetMovementMode(MOVE_Falling);
	JumpsLeft = 1;
	bAirSpinUsed = false;
	bPounding = false;
	PoundWind = 0.f;
	bFromBounce = true;
	Squash = -0.45f;
	if (ALumiGameMode* G = GM()) G->PlaySfx(TEXT("bounce"));
}

void ALumiCharacter::AddUpdraft(float StrengthMetersPerSecond2, float DeltaTime)
{
	UCharacterMovementComponent* M = GetCharacterMovement();
	if (bPounding) return;
	if (!M->IsFalling()) M->SetMovementMode(MOVE_Falling);
	FVector Vel = M->Velocity;
	Vel.Z = FMath::Min(Vel.Z + Lumi::ToUELen(StrengthMetersPerSecond2) * DeltaTime, 1000.f);
	M->Velocity = Vel;
	JumpsLeft = 1;
	bAirSpinUsed = false;
	bFromBounce = true;
}

void ALumiCharacter::Hurt(const FVector& From)
{
	if (Invuln > 0.f) return;
	Health--;
	Invuln = 1.4f;
	FVector Away = GetActorLocation() - From;
	Away.Z = 0.f;
	Away = Away.GetSafeNormal() * 700.f;
	Away.Z = 900.f;
	GetCharacterMovement()->Velocity = Away;
	GetCharacterMovement()->SetMovementMode(MOVE_Falling);
	bPounding = false;
	ALumiGameMode* G = GM();
	if (G) G->PlaySfx(TEXT("hurt"));
	if (Health <= 0 && G) G->PlayerDied();
}

void ALumiCharacter::Heal(int32 Amount) { Health = FMath::Min(MaxHealth, Health + Amount); }

void ALumiCharacter::ResetAt(const FVector& Location, float YawDeg)
{
	const FVector Feet = Location + FVector(0.f, 0.f, GetCapsuleComponent()->GetScaledCapsuleHalfHeight() + 2.f);
	SetActorLocation(Feet, false, nullptr, ETeleportType::TeleportPhysics);
	SetActorRotation(FRotator(0.f, YawDeg, 0.f));
	if (Controller) Controller->SetControlRotation(FRotator(-15.f, YawDeg, 0.f));
	GetCharacterMovement()->Velocity = FVector::ZeroVector;
	GetCharacterMovement()->SetMovementMode(MOVE_Falling);
	bPounding = false; PoundWind = 0.f; SpinTime = 0.f; JumpsLeft = 1; Invuln = 1.f;
}
