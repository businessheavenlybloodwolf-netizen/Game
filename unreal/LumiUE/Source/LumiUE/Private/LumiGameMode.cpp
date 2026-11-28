#include "LumiGameMode.h"
#include "LumiActors.h"
#include "LumiCharacter.h"
#include "LumiHUD.h"
#include "LumiSaveGame.h"
#include "LumiTypes.h"
#include "Components/DirectionalLightComponent.h"
#include "Components/ExponentialHeightFogComponent.h"
#include "Components/SkyLightComponent.h"
#include "Components/StaticMeshComponent.h"
#include "Components/VolumetricCloudComponent.h"
#include "Engine/DirectionalLight.h"
#include "Engine/ExponentialHeightFog.h"
#include "Engine/PostProcessVolume.h"
#include "Engine/SkyLight.h"
#include "Engine/StaticMesh.h"
#include "Engine/StaticMeshActor.h"
#include "Components/SkyAtmosphereComponent.h"
#include "Engine/World.h"
#include "GameFramework/PlayerStart.h"
#include "EngineUtils.h"
#include "Misc/FileHelper.h"
#include "Misc/Paths.h"
#include "Serialization/JsonReader.h"
#include "Serialization/JsonSerializer.h"
#include "Kismet/GameplayStatics.h"
#include "Engine/CollisionProfile.h"
#include "Kismet/KismetSystemLibrary.h"
#include "Sound/SoundBase.h"
#include "TimerManager.h"

ALumiGameMode::ALumiGameMode()
{
	PrimaryActorTick.bCanEverTick = true;
	PrimaryActorTick.bTickEvenWhenPaused = true;
	DefaultPawnClass = ALumiCharacter::StaticClass();
	HUDClass = ALumiHUD::StaticClass();
}

ALumiCharacter* ALumiGameMode::GetLumi() const
{
	return Cast<ALumiCharacter>(UGameplayStatics::GetPlayerPawn(this, 0));
}

void ALumiGameMode::InitGame(const FString& MapName, const FString& Options, FString& ErrorMessage)
{
	Super::InitGame(MapName, Options, ErrorMessage);
	Save = ULumiSaveGame::LoadOrCreate();
	World = UGameplayStatics::HasOption(Options, TEXT("W")) ? FCString::Atoi(*UGameplayStatics::ParseOption(Options, TEXT("W"))) : Save->LastWorld;
	Index = UGameplayStatics::HasOption(Options, TEXT("L")) ? FCString::Atoi(*UGameplayStatics::ParseOption(Options, TEXT("L"))) : -1;
	FromOption = UGameplayStatics::ParseOption(Options, TEXT("From"));
	World = FMath::Clamp(World, 0, 7);
	Upscaler = (ELumiUpscaler)FMath::Clamp(Save->Upscaler, 0, (int32)ELumiUpscaler::Count - 1);
	// Die leere Engine-Map hat keinen Startpunkt → einen anlegen (die genaue Position setzt PlacePlayer)
	if (UWorld* W = GetWorld())
	{
		FActorSpawnParameters P;
		P.SpawnCollisionHandlingOverride = ESpawnActorCollisionHandlingMethod::AlwaysSpawn;
		W->SpawnActor<APlayerStart>(APlayerStart::StaticClass(), FVector(0, 0, 300.f), FRotator::ZeroRotator, P);
	}
}

void ALumiGameMode::StartPlay()
{
	Super::StartPlay();
	ULumiGraphics::Apply(Upscaler, Save->bFrameGen, Save->bRayTracing);
	LastOutput = ULumiGraphics::OutputSize();
	BuildLevel();
	if (Index < 0) { Save->LastWorld = World; Save->Store(); }
}

FString ALumiGameMode::MoonKey(const FString& Id) const
{
	return Index < 0 ? FString::Printf(TEXT("W%d:%s"), World, *Id) : FString::Printf(TEXT("W%d:L%d:%s"), World, Index, *Id);
}

int32 ALumiGameMode::MoonsWorld() const { return Save ? Save->MoonCount(World) : 0; }

// ---------------- Level aufbauen ----------------

bool ALumiGameMode::LoadJson()
{
	const FString File = FPaths::ProjectContentDir() / TEXT("Lumi/Data") / (Lumi::LevelKey(World, Index) + TEXT(".json"));
	FString Text;
	if (!FFileHelper::LoadFileToString(Text, *File)) return false;
	TSharedRef<TJsonReader<>> Reader = TJsonReaderFactory<>::Create(Text);
	return FJsonSerializer::Deserialize(Reader, Data) && Data.IsValid();
}

void ALumiGameMode::BuildLevel()
{
	if (!LoadJson())
	{
		Toast(FString::Printf(TEXT("Leveldaten fehlen: Content/Lumi/Data/%s.json – bitte \"npm run export:unreal\" ausführen (SETUP-UNREAL.md)"), *Lumi::LevelKey(World, Index)), 30.f);
		Data = MakeShared<FJsonObject>();
	}
	Kind = Lumi::Str(Data, TEXT("kind"), TEXT("kingdom"));
	LevelTitle = Lumi::Str(Data, TEXT("name"), Lumi::LevelKey(World, Index));
	BuildLighting();
	BuildScenery();
	BuildObjects();
	PlacePlayer();
}

void ALumiGameMode::BuildScenery()
{
	UWorld* W = GetWorld();
	const FString Path = FString::Printf(TEXT("/Game/Lumi/Levels/%s/Scene"), *Lumi::LevelKey(World, Index));
	TArray<UStaticMesh*> Meshes = Lumi::FindMeshes(Path);
	for (UStaticMesh* M : Meshes)
	{
		AStaticMeshActor* A = W->SpawnActorDeferred<AStaticMeshActor>(AStaticMeshActor::StaticClass(), FTransform::Identity);
		A->GetStaticMeshComponent()->SetMobility(EComponentMobility::Static);
		A->GetStaticMeshComponent()->SetStaticMesh(M);
		A->GetStaticMeshComponent()->SetCollisionProfileName(UCollisionProfile::BlockAll_ProfileName);
		A->FinishSpawning(FTransform::Identity);
	}
	if (Meshes.Num() == 0)
	{
		// Notboden, damit man nicht endlos fällt, solange die Szenerie noch nicht importiert ist
		Toast(FString::Printf(TEXT("Szenerie nicht importiert: %s – im Editor Werkzeuge > Python-Skript ausführen > Content/Python/import_lumi.py ausführen"), *Path), 30.f);
		AStaticMeshActor* A = W->SpawnActorDeferred<AStaticMeshActor>(AStaticMeshActor::StaticClass(), FTransform::Identity);
		A->GetStaticMeshComponent()->SetStaticMesh(Lumi::Shape(TEXT("Cube")));
		A->GetStaticMeshComponent()->SetMaterial(0, Lumi::Tinted(A, FLinearColor(0.3f, 0.6f, 0.3f)));
		A->FinishSpawning(FTransform(FRotator::ZeroRotator, FVector(0, 0, -60), FVector(400, 400, 1)));
	}
}

void ALumiGameMode::BuildLighting()
{
	UWorld* W = GetWorld();
	const TSharedPtr<FJsonObject>* ThemePtr = nullptr;
	TSharedPtr<FJsonObject> Th = Data->TryGetObjectField(TEXT("theme"), ThemePtr) ? *ThemePtr : MakeShared<FJsonObject>();

	// Sonne (Richtung zur Sonne aus dem Web-Spiel -> Lichtrichtung)
	FVector ToSun(0.5, 0.3, 0.8);
	const TArray<TSharedPtr<FJsonValue>>* SunDir = nullptr;
	if (Th->TryGetArrayField(TEXT("sunDir"), SunDir) && SunDir->Num() == 3)
		ToSun = FVector((*SunDir)[0]->AsNumber(), (*SunDir)[2]->AsNumber(), (*SunDir)[1]->AsNumber());
	ToSun = ToSun.GetSafeNormal();
	ADirectionalLight* Sun = W->SpawnActor<ADirectionalLight>(FVector::ZeroVector, (-ToSun).Rotation());
	if (UDirectionalLightComponent* L = Cast<UDirectionalLightComponent>(Sun->GetLightComponent()))
	{
		L->SetMobility(EComponentMobility::Movable);
		L->SetIntensity(Lumi::Num(Th, TEXT("sunI"), 2.6) * 3.5f);
		L->SetLightColor(Lumi::Color(Th, TEXT("sunColor"), FLinearColor(1.f, 0.95f, 0.85f)));
		L->SetAtmosphereSunLight(true);
		L->SetDynamicShadowDistanceMovableLight(20000.f);
		L->SetCastShadows(true);
		L->MarkRenderStateDirty();
	}

	// Himmel: physikalische Atmosphäre + Wolken
	AActor* SkyActor = W->SpawnActor<AActor>();
	USkyAtmosphereComponent* Atmo = NewObject<USkyAtmosphereComponent>(SkyActor);
	SkyActor->SetRootComponent(Atmo);
	Atmo->RegisterComponent();
	UVolumetricCloudComponent* Clouds = NewObject<UVolumetricCloudComponent>(SkyActor);
	Clouds->SetupAttachment(Atmo);
	Clouds->RegisterComponent();

	// Himmelslicht (Echtzeit-Erfassung, Lumen nutzt es für indirektes Licht)
	ASkyLight* Sky = W->SpawnActor<ASkyLight>();
	if (USkyLightComponent* S = Sky->GetLightComponent())
	{
		S->SetMobility(EComponentMobility::Movable);
		S->bRealTimeCapture = true;
		S->MarkRenderStateDirty();
		S->SetIntensity(Lumi::Num(Th, TEXT("hemiI"), 1.6) * 0.75f);
		S->SetLowerHemisphereColor(Lumi::Color(Th, TEXT("hemiGround"), FLinearColor(0.3f, 0.35f, 0.25f)));
		S->bLowerHemisphereIsBlack = false;
		S->RecaptureSky();
	}

	// Nebel in der Weltfarbe
	AExponentialHeightFog* Fog = W->SpawnActor<AExponentialHeightFog>(FVector(0, 0, -500), FRotator::ZeroRotator);
	if (UExponentialHeightFogComponent* F = Fog->GetComponent())
	{
		const float Far = FMath::Max(50.0, Lumi::Num(Th, TEXT("fogFar"), 280.0));
		F->SetFogDensity(FMath::Clamp(0.02f * 280.f / Far, 0.002f, 0.08f));
		F->SetFogHeightFalloff(0.05f);
		F->SetFogInscatteringColor(Lumi::Color(Th, TEXT("fog"), FLinearColor(1.f, 0.9f, 0.95f)));
		F->SetVolumetricFog(true);
		F->SetStartDistance(Lumi::ToUELen(Lumi::Num(Th, TEXT("fogNear"), 70.0)) * 0.5f);
	}

	// Nachbearbeitung: Lumen GI + Reflexionen, sanftes Bloom, leichte Farbgebung wie im Web-Spiel
	APostProcessVolume* PP = W->SpawnActor<APostProcessVolume>();
	PP->bUnbound = true;
	FPostProcessSettings& S = PP->Settings;
	S.bOverride_DynamicGlobalIlluminationMethod = true; S.DynamicGlobalIlluminationMethod = EDynamicGlobalIlluminationMethod::Lumen;
	S.bOverride_ReflectionMethod = true; S.ReflectionMethod = EReflectionMethod::Lumen;
	S.bOverride_LumenFinalGatherQuality = true; S.LumenFinalGatherQuality = 2.f;
	S.bOverride_LumenSceneLightingQuality = true; S.LumenSceneLightingQuality = 2.f;
	S.bOverride_BloomIntensity = true; S.BloomIntensity = 0.45f;
	S.bOverride_AutoExposureMinBrightness = true; S.AutoExposureMinBrightness = 0.6f;
	S.bOverride_AutoExposureMaxBrightness = true; S.AutoExposureMaxBrightness = 2.0f;
	S.bOverride_ColorSaturation = true; S.ColorSaturation = FVector4(1.12f, 1.12f, 1.12f, 1.f);
	S.bOverride_VignetteIntensity = true; S.VignetteIntensity = 0.25f;
	S.bOverride_AmbientOcclusionIntensity = true; S.AmbientOcclusionIntensity = 0.6f;
}

template <class T>
static T* SpawnAt(UWorld* W, const FVector& At)
{
	FActorSpawnParameters P;
	P.SpawnCollisionHandlingOverride = ESpawnActorCollisionHandlingMethod::AlwaysSpawn;
	return W->SpawnActor<T>(T::StaticClass(), At, FRotator::ZeroRotator, P);
}

static FString QuestText(const FString& Type)
{
	if (Type == TEXT("collect")) return TEXT("Sammle die verstreuten Dinge ein");
	if (Type == TEXT("deliver")) return TEXT("Bring ein Paket ans Ziel");
	if (Type == TEXT("race")) return TEXT("Wettlauf");
	if (Type == TEXT("catch")) return TEXT("Fang das flinke Wesen");
	if (Type == TEXT("defeat")) return TEXT("Vertreibe die Unruhestifter");
	if (Type == TEXT("lanterns")) return TEXT("Entzünde die Laternen");
	if (Type == TEXT("lost")) return TEXT("Finde das Verlorene");
	if (Type == TEXT("view")) return TEXT("Erreiche den Aussichtspunkt");
	return Type;
}

void ALumiGameMode::BuildObjects()
{
	UWorld* W = GetWorld();
	const FString Key = Lumi::LevelKey(World, Index);
	auto Arr = [this](const TCHAR* Name) -> const TArray<TSharedPtr<FJsonValue>>&
	{
		static const TArray<TSharedPtr<FJsonValue>> Empty;
		const TArray<TSharedPtr<FJsonValue>>* A = nullptr;
		return Data->TryGetArrayField(Name, A) ? *A : Empty;
	};

	// Sammelobjekte
	for (const TSharedPtr<FJsonValue>& V : Arr(TEXT("sparks")))
	{
		ALumiPickup* P = SpawnAt<ALumiPickup>(W, Lumi::Vec(V->AsArray()));
		P->Setup(ELumiPickup::Spark, FString());
		SparksTotalHere++;
	}
	for (const TSharedPtr<FJsonValue>& V : Arr(TEXT("hearts")))
		SpawnAt<ALumiPickup>(W, Lumi::Vec(V->AsArray()))->Setup(ELumiPickup::Heart, FString());
	for (const TSharedPtr<FJsonValue>& V : Arr(TEXT("moons")))
	{
		const TSharedPtr<FJsonObject> O = V->AsObject();
		const FString Id = Lumi::Str(O, TEXT("id"));
		if (Save->Moons.Contains(MoonKey(Id))) continue;
		SpawnAt<ALumiPickup>(W, Lumi::VecField(O, TEXT("pos")))->Setup(ELumiPickup::Moon, Id);
	}
	const TArray<TSharedPtr<FJsonValue>>* KeyPos = nullptr;
	if (Data->TryGetArrayField(TEXT("key"), KeyPos) && !Save->Keys.Contains(World))
		SpawnAt<ALumiPickup>(W, Lumi::Vec(*KeyPos))->Setup(ELumiPickup::Key, TEXT("key"));
	const TArray<TSharedPtr<FJsonValue>>* GoalPos = nullptr;
	if (Data->TryGetArrayField(TEXT("goal"), GoalPos))
		SpawnAt<ALumiPickup>(W, Lumi::Vec(*GoalPos))->Setup(ELumiPickup::Goal, TEXT("goal"));

	// Kontrollpunkte
	for (const TSharedPtr<FJsonValue>& V : Arr(TEXT("checkpoints")))
	{
		const TSharedPtr<FJsonObject> O = V->AsObject();
		ALumiCheckpoint* C = SpawnAt<ALumiCheckpoint>(W, Lumi::XYZ(O));
		C->Yaw = Lumi::YawToUE(Lumi::Num(O, TEXT("yaw")));
		Checkpoints.Add(C);
	}

	// Röhren (Herausforderungen/Bonus) und Tore (Boss)
	auto AddPortal = [&](const TSharedPtr<FJsonObject>& O, bool bPipe)
	{
		const TSharedPtr<FJsonObject>* T = nullptr;
		FString Type = TEXT("kingdom"); int32 I = 0;
		if (O->TryGetObjectField(TEXT("target"), T)) { Type = Lumi::Str(*T, TEXT("type"), Type); I = (int32)Lumi::Num(*T, TEXT("i"), 0); }
		bool bLocked = Lumi::Bool(O, TEXT("locked"));
		// Sperren nach den Regeln des Web-Spiels: Bonus braucht den Schlüssel der Welt, Boss 5 + Welt Mondsteine
		if (Type == TEXT("bonus")) bLocked = !Save->Keys.Contains(World);
		else if (Type == TEXT("boss")) bLocked = MoonsWorld() < BossRequirement();
		else if (Type == TEXT("challenge") || Type == TEXT("kingdom")) bLocked = false;
		ALumiPortal* P = SpawnAt<ALumiPortal>(W, Lumi::XYZ(O));
		P->Setup(Type, I, Lumi::Str(O, TEXT("name")), bLocked, bPipe, Lumi::ToUELen(Lumi::Num(O, TEXT("top"), Lumi::Num(O, TEXT("y")) + 1.6) - Lumi::Num(O, TEXT("y"))));
		Portals.Add(P);
	};
	for (const TSharedPtr<FJsonValue>& V : Arr(TEXT("pipes"))) AddPortal(V->AsObject(), true);
	for (const TSharedPtr<FJsonValue>& V : Arr(TEXT("gates"))) AddPortal(V->AsObject(), false);

	// Figuren mit Aufgaben
	TMap<int32, TSharedPtr<FJsonObject>> Quests;
	for (const TSharedPtr<FJsonValue>& V : Arr(TEXT("quests"))) Quests.Add((int32)Lumi::Num(V->AsObject(), TEXT("i")), V->AsObject());
	int32 NpcIndex = 0;
	for (const TSharedPtr<FJsonValue>& V : Arr(TEXT("npcs")))
	{
		const TSharedPtr<FJsonObject> O = V->AsObject();
		const FString NpcKind = Lumi::Str(O, TEXT("kind"));
		int32 Q = -1; double QD = -1; if (O->TryGetNumberField(TEXT("quest"), QD)) Q = (int32)QD;
		FString Text = NpcKind == TEXT("shop") ? TEXT("Laden – kommt in Phase 2") : NpcKind == TEXT("lost") ? TEXT("Fundbüro") : TEXT("…");
		if (const TSharedPtr<FJsonObject>* QO = Quests.Find(Q))
			Text = FString::Printf(TEXT("%s: %s"), *Lumi::Str(*QO, TEXT("name")), *QuestText(Lumi::Str(*QO, TEXT("type"))));
		ALumiNPC* N = SpawnAt<ALumiNPC>(W, Lumi::XYZ(O));
		N->Setup(NpcKind, Q, Text, FString::Printf(TEXT("/Game/Lumi/Levels/%s/Npc_%d"), *Key, NpcIndex++));
		NPCs.Add(N);
	}

	// Gegner
	for (const TSharedPtr<FJsonValue>& V : Arr(TEXT("enemies")))
	{
		const TSharedPtr<FJsonObject> O = V->AsObject();
		const FString Type = Lumi::Str(O, TEXT("type"), TEXT("nebling"));
		ALumiEnemy* E = SpawnAt<ALumiEnemy>(W, Lumi::VecField(O, TEXT("pos")));
		E->Setup(Type, FString::Printf(TEXT("/Game/Lumi/Levels/%s/Enemy_%s"), *Key, *Type), Lumi::Num(O, TEXT("range"), 3), Lumi::Str(O, TEXT("axis"), TEXT("x")) == TEXT("x"), Lumi::Num(O, TEXT("speed"), 2.2), Lumi::Bool(O, TEXT("chase")));
		Enemies.Add(E);
	}

	// Plattformen
	for (const TSharedPtr<FJsonValue>& V : Arr(TEXT("movers")))
	{
		const TSharedPtr<FJsonObject> O = V->AsObject();
		ALumiMover* M = SpawnAt<ALumiMover>(W, Lumi::VecField(O, TEXT("from")));
		const bool bCyl = Lumi::Str(O, TEXT("shape")) == TEXT("cyl");
		M->Shape(bCyl, Lumi::ToUELen(Lumi::Num(O, TEXT("r"))), Lumi::ToUELen(Lumi::Num(O, TEXT("w"))), Lumi::ToUELen(Lumi::Num(O, TEXT("d"))), Lumi::ToUELen(Lumi::Num(O, TEXT("h"), 0.8)), FLinearColor(0.95f, 0.75f, 0.45f));
		M->From = Lumi::VecField(O, TEXT("from")); M->To = Lumi::VecField(O, TEXT("to"));
		M->Period = Lumi::Num(O, TEXT("period"), 5); M->PhaseT = Lumi::Num(O, TEXT("phase"), 0);
		const TSharedPtr<FJsonObject>* C = nullptr;
		if (O->TryGetObjectField(TEXT("circle"), C))
		{
			M->bCircle = true;
			M->CircleCenter = Lumi::ToUE(Lumi::Num(*C, TEXT("cx")), Lumi::Num(*C, TEXT("cy")), Lumi::Num(*C, TEXT("cz")));
			M->CircleR = Lumi::ToUELen(Lumi::Num(*C, TEXT("R")));
			M->CircleSpeed = Lumi::Num(*C, TEXT("speed"), 1);
			M->Angle = Lumi::Num(*C, TEXT("phase"), 0);
		}
	}
	for (const TSharedPtr<FJsonValue>& V : Arr(TEXT("crumbles")))
	{
		const TSharedPtr<FJsonObject> O = V->AsObject();
		ALumiCrumble* C = SpawnAt<ALumiCrumble>(W, Lumi::VecField(O, TEXT("pos")));
		C->Shape(Lumi::Str(O, TEXT("shape")) == TEXT("cyl"), Lumi::ToUELen(Lumi::Num(O, TEXT("r"))), Lumi::ToUELen(Lumi::Num(O, TEXT("w"))), Lumi::ToUELen(Lumi::Num(O, TEXT("d"))), 80.f, FLinearColor(1.f, 0.8f, 0.6f));
		C->Home = C->GetActorLocation();
	}
	for (const TSharedPtr<FJsonValue>& V : Arr(TEXT("blinks")))
	{
		const TSharedPtr<FJsonObject> O = V->AsObject();
		ALumiBlink* B = SpawnAt<ALumiBlink>(W, Lumi::VecField(O, TEXT("pos")));
		B->Group = (int32)Lumi::Num(O, TEXT("group")); B->Period = Lumi::Num(O, TEXT("period"), 4);
		B->Col = B->Group ? FLinearColor(0.42f, 0.83f, 1.f) : FLinearColor(1.f, 0.48f, 0.72f);
		B->Shape(true, Lumi::ToUELen(Lumi::Num(O, TEXT("r"), 1.5)), 0, 0, 60.f, B->Col);
	}
	for (const TSharedPtr<FJsonValue>& V : Arr(TEXT("ghosts")))
	{
		const TSharedPtr<FJsonObject> O = V->AsObject();
		ALumiGhost* G = SpawnAt<ALumiGhost>(W, Lumi::XYZ(O) - FVector(0, 0, 30));
		G->Shape(true, Lumi::ToUELen(Lumi::Num(O, TEXT("r"), 1.4)), 0, 0, 60.f, FLinearColor(0.9f, 0.94f, 1.f));
	}
	for (const TSharedPtr<FJsonValue>& V : Arr(TEXT("bouncers")))
	{
		const TSharedPtr<FJsonObject> O = V->AsObject();
		SpawnAt<ALumiBouncer>(W, Lumi::XYZ(O))->Strength = Lumi::Num(O, TEXT("strength"), 23);
	}
	for (const TSharedPtr<FJsonValue>& V : Arr(TEXT("updrafts")))
	{
		const TSharedPtr<FJsonObject> O = V->AsObject();
		const double Y0 = Lumi::Num(O, TEXT("y0")), Y1 = Lumi::Num(O, TEXT("y1"), Y0 + 10);
		ALumiUpdraft* U = SpawnAt<ALumiUpdraft>(W, Lumi::ToUE(Lumi::Num(O, TEXT("x")), Y0, Lumi::Num(O, TEXT("z"))));
		U->R = Lumi::ToUELen(Lumi::Num(O, TEXT("r"), 2)); U->Y0 = Lumi::ToUELen(Y0); U->Y1 = Lumi::ToUELen(Y1); U->Strength = Lumi::Num(O, TEXT("strength"), 55);
	}
	for (const TSharedPtr<FJsonValue>& V : Arr(TEXT("geysers")))
	{
		const TSharedPtr<FJsonObject> O = V->AsObject();
		ALumiGeyser* G = SpawnAt<ALumiGeyser>(W, Lumi::ToUE(Lumi::Num(O, TEXT("x")), Lumi::Num(O, TEXT("top")), Lumi::Num(O, TEXT("z"))));
		G->PhaseT = Lumi::Num(O, TEXT("phase")); G->Period = Lumi::Num(O, TEXT("period"), 4);
	}
	for (const TSharedPtr<FJsonValue>& V : Arr(TEXT("firebars")))
	{
		const TSharedPtr<FJsonObject> O = V->AsObject();
		SpawnAt<ALumiFirebar>(W, Lumi::VecField(O, TEXT("pos")))->Setup(Lumi::Num(O, TEXT("len"), 4), Lumi::Num(O, TEXT("speed"), 1.4), (int32)Lumi::Num(O, TEXT("balls"), 5), FLinearColor(1.f, 0.54f, 0.24f));
	}
	for (const TSharedPtr<FJsonValue>& V : Arr(TEXT("crates")))
	{
		const TSharedPtr<FJsonObject> O = V->AsObject();
		ALumiCrate* C = SpawnAt<ALumiCrate>(W, Lumi::VecField(O, TEXT("pos")));
		C->Sparks = (int32)Lumi::Num(O, TEXT("sparks"), 3);
		C->MoonId = Lumi::Str(O, TEXT("moon"));
		if (!C->MoonId.IsEmpty() && Save->Moons.Contains(MoonKey(C->MoonId))) C->MoonId.Empty();
		SparksTotalHere += C->Sparks;
		Crates.Add(C);
	}
	for (const TSharedPtr<FJsonValue>& V : Arr(TEXT("poundSpots")))
	{
		const TSharedPtr<FJsonObject> O = V->AsObject();
		const FString Id = Lumi::Str(O, TEXT("id"));
		if (Save->Moons.Contains(MoonKey(Id))) continue;
		ALumiPoundSpot* P = SpawnAt<ALumiPoundSpot>(W, Lumi::XYZ(O));
		P->Id = Id;
		PoundSpots.Add(P);
	}

	// Gefahren: Wasser/Lava/Nebel-Senken, Absturzhöhe, Weltgrenze
	const FString Style = Lumi::Str(Data, TEXT("hazardStyle"), TEXT("meadow"));
	for (const TSharedPtr<FJsonValue>& V : Arr(TEXT("hazards")))
	{
		const TSharedPtr<FJsonObject> O = V->AsObject();
		ALumiHazardPlane* H = SpawnAt<ALumiHazardPlane>(W, FVector::ZeroVector);
		H->Setup(Lumi::Num(O, TEXT("minX")), Lumi::Num(O, TEXT("maxX")), Lumi::Num(O, TEXT("minZ")), Lumi::Num(O, TEXT("maxZ")), Lumi::Num(O, TEXT("level")), Style);
		Hazards.Add(H);
	}
	double KY = 0;
	KillZ = Data->TryGetNumberField(TEXT("killY"), KY) ? Lumi::ToUELen(KY) : -6000.f;
	const TSharedPtr<FJsonObject>* B = nullptr;
	if (Data->TryGetObjectField(TEXT("bound"), B))
	{
		BoundCenter = FVector2D(Lumi::ToUELen(Lumi::Num(*B, TEXT("cx"))), Lumi::ToUELen(Lumi::Num(*B, TEXT("cz"))));
		BoundR = Lumi::ToUELen(Lumi::Num(*B, TEXT("r")));
	}

	// Boss
	const TSharedPtr<FJsonObject>* BO = nullptr;
	if (Data->TryGetObjectField(TEXT("boss"), BO))
	{
		Boss = SpawnAt<ALumiBoss>(W, Lumi::VecField(*BO, TEXT("center")));
		Boss->Setup(Lumi::Str(*BO, TEXT("type")), FString::Printf(TEXT("/Game/Lumi/Levels/%s/Boss"), *Key), Lumi::Num(*BO, TEXT("arenaR"), 18), (int32)Lumi::Num(*BO, TEXT("hp"), 3));
		if (Save->Bosses.Contains(FString::Printf(TEXT("W%d"), World))) { Boss->Destroy(); Boss = nullptr; }
	}
}

void ALumiGameMode::PlacePlayer()
{
	const TSharedPtr<FJsonObject>* SP = nullptr;
	TSharedPtr<FJsonObject> S = Data->TryGetObjectField(TEXT("spawn"), SP) ? *SP : MakeShared<FJsonObject>();
	Respawn = Lumi::XYZ(S);
	RespawnYaw = Lumi::YawToUE(Lumi::Num(S, TEXT("yaw")));
	// Rückkehr aus einem Sublevel: an der Röhre/dem Tor auftauchen, aus der/dem man gekommen ist
	if (!FromOption.IsEmpty() && Index < 0)
	{
		FString Type, Idx;
		if (!FromOption.Split(TEXT(":"), &Type, &Idx)) Type = FromOption;
		for (ALumiPortal* P : Portals)
			if (P->TargetType == Type && (Type != TEXT("challenge") || P->TargetIndex == FCString::Atoi(*Idx)))
			{
				Respawn = P->GetActorLocation() + FVector(0, 0, P->bPipe ? 180.f : 0.f) + (P->bPipe ? FVector::ZeroVector : P->GetActorForwardVector() * 300.f);
				break;
			}
	}
	if (ALumiCharacter* C = GetLumi())
	{
		C->SetGravityMultiplier(Lumi::Num(Data, TEXT("gravity"), 1.0));
		C->ResetAt(Respawn, RespawnYaw);
		bPlaced = true;
	}
	BannerTime = 5.f;
}

// ---------------- Laufzeit ----------------

void ALumiGameMode::Tick(float DeltaSeconds)
{
	Super::Tick(DeltaSeconds);
	if (ToastTime > 0.f) ToastTime -= DeltaSeconds;
	if (BannerTime > 0.f) BannerTime -= DeltaSeconds;
	// Auflösung geändert (Fenster ↔ Vollbild) -> Upscaling neu berechnen
	const FIntPoint Out = ULumiGraphics::OutputSize();
	if (Out != LastOutput) { LastOutput = Out; ULumiGraphics::Apply(Upscaler, Save->bFrameGen, Save->bRayTracing); }
	if (UGameplayStatics::IsGamePaused(this) || bLeaving) return;
	LevelTime += DeltaSeconds;

	ALumiCharacter* C = GetLumi();
	if (!C) return;
	if (!bPlaced) { PlacePlayer(); return; } // Spielfigur erst nach StartPlay entstanden
	const FVector P = C->GetActorLocation();
	const float Feet = P.Z - 62.5f;
	if (Feet < KillZ) { PlayerFell(); return; }
	for (ALumiHazardPlane* H : Hazards)
		if (H->Area.IsInside(FVector2D(P.X, P.Y)) && Feet < H->LevelCm - 20.f) { PlayerFell(); return; }
	// Weltgrenze (Kreis) wie terrain.clampBound
	if (BoundR > 0.f)
	{
		const FVector2D D = FVector2D(P.X, P.Y) - BoundCenter;
		if (D.Size() > BoundR)
		{
			const FVector2D In = BoundCenter + D.GetSafeNormal() * BoundR;
			C->SetActorLocation(FVector(In.X, In.Y, P.Z));
		}
	}
}

void ALumiGameMode::Collect(ALumiPickup* P)
{
	ALumiCharacter* C = GetLumi();
	switch (P->Type)
	{
	case ELumiPickup::Spark:
		SparksHere++; Save->Sparks++; PlaySfx(TEXT("spark"));
		if (C && Save->Sparks % 50 == 0) C->Heal(1);
		break;
	case ELumiPickup::Heart:
		if (C) C->Heal(1); PlaySfx(TEXT("heart"));
		break;
	case ELumiPickup::Moon:
		Save->Moons.AddUnique(MoonKey(P->Id)); Save->Store();
		Toast(FString::Printf(TEXT("Mondstein! Mondsteine: %d"), MoonsWorld()));
		PlaySfx(TEXT("moon"));
		for (ALumiPortal* Pt : Portals) if (Pt->TargetType == TEXT("boss") && Pt->bLocked && MoonsWorld() >= BossRequirement()) { Pt->bLocked = false; Toast(TEXT("Das Boss-Tor hat sich geöffnet!"), 3.f); }
		break;
	case ELumiPickup::Key:
		Save->Keys.AddUnique(World); Save->Store();
		Toast(TEXT("Schlüssel gefunden – der Geheime Pfad im Reich ist offen!"), 3.5f);
		PlaySfx(TEXT("key"));
		break;
	case ELumiPickup::Goal:
		Save->Moons.AddUnique(MoonKey(TEXT("goal"))); Save->Store();
		Toast(FString::Printf(TEXT("%s geschafft! Mondsteine: %d"), *LevelTitle, MoonsWorld()), 4.f);
		PlaySfx(TEXT("goal"));
		bLeaving = true;
		{
			FTimerHandle H;
			GetWorldTimerManager().SetTimer(H, FTimerDelegate::CreateWeakLambda(this, [this]() { TravelTo(TEXT("kingdom"), 0); }), 2.5f, false);
		}
		break;
	}
}

void ALumiGameMode::ReachCheckpoint(ALumiCheckpoint* Cp)
{
	if (Cp->bActive) return;
	for (ALumiCheckpoint* O : Checkpoints) O->bActive = false;
	Cp->bActive = true;
	Respawn = Cp->GetActorLocation();
	RespawnYaw = Cp->Yaw;
	PlaySfx(TEXT("checkpoint"));
}

void ALumiGameMode::OnPlayerSpin(ALumiCharacter* C)
{
	const FVector P = C->GetActorLocation();
	for (ALumiEnemy* E : Enemies)
		if (E && E->bAlive && FVector::Dist2D(E->GetActorLocation(), P) < 170.f && FMath::Abs(E->GetActorLocation().Z + 50.f - P.Z) < 160.f) E->Defeat();
	for (ALumiCrate* K : Crates)
		if (K && !K->bBroken && FVector::Dist(K->GetActorLocation(), P) < 170.f) K->Smash();
	if (Boss && Boss->bAlive && FVector::Dist2D(Boss->GetActorLocation(), P) < 350.f) Boss->TryHit(P);
}

void ALumiGameMode::OnPound(ALumiCharacter* C, const FVector& Feet)
{
	for (ALumiPoundSpot* S : PoundSpots)
		if (S && !S->bDone && FVector::Dist2D(S->GetActorLocation(), Feet) < 180.f && FMath::Abs(S->GetActorLocation().Z - Feet.Z) < 60.f)
		{
			S->bDone = true;
			S->SetActorHiddenInGame(true);
			SpawnMoon(S->GetActorLocation() + FVector(0, 0, 220.f), S->Id);
		}
	for (ALumiCrate* K : Crates)
		if (K && !K->bBroken && FVector::Dist(K->GetActorLocation(), Feet) < 190.f) K->Smash();
	for (ALumiEnemy* E : Enemies)
		if (E && E->bAlive && FVector::Dist2D(E->GetActorLocation(), Feet) < 230.f && FMath::Abs(E->GetActorLocation().Z - Feet.Z) < 120.f) E->Defeat();
	if (Boss && Boss->bAlive && FVector::Dist2D(Boss->GetActorLocation(), Feet) < 450.f) Boss->TryHit(Feet);
	PlaySfx(TEXT("land"));
}

void ALumiGameMode::Interact(ALumiCharacter* C)
{
	if (bMenu)
	{
		// im Pausemenü: E = zurück ins Reich
		if (Index >= 0) { ToggleMenu(); TravelTo(TEXT("kingdom"), 0); }
		return;
	}
	const FVector P = C->GetActorLocation();
	for (ALumiPortal* Pt : Portals)
	{
		if (FVector::Dist2D(Pt->GetActorLocation(), P) > Pt->Radius || FMath::Abs(Pt->GetActorLocation().Z - P.Z) > 400.f) continue;
		if (Pt->bLocked)
		{
			Toast(Pt->TargetType == TEXT("boss") ? FString::Printf(TEXT("Du brauchst %d Mondsteine (du hast %d)."), BossRequirement(), MoonsWorld()) : FString(TEXT("Verschlossen – finde zuerst den Schlüssel in den Herausforderungen.")), 3.f);
			PlaySfx(TEXT("hurt"));
			return;
		}
		TravelTo(Pt->TargetType, Pt->TargetIndex);
		return;
	}
	for (ALumiNPC* N : NPCs)
		if (FVector::Dist(N->GetActorLocation(), P) < 300.f) { Toast(N->Text, 3.5f); PlaySfx(TEXT("talk")); return; }
}

void ALumiGameMode::TravelTo(const FString& Type, int32 TargetIndex)
{
	bLeaving = true;
	int32 L = -1;
	FString From;
	if (Type == TEXT("challenge")) L = TargetIndex;
	else if (Type == TEXT("boss")) L = 5;
	else if (Type == TEXT("bonus")) L = 6;
	if (L < 0 && Index >= 0)
		From = Index == 5 ? TEXT("boss") : Index == 6 ? TEXT("bonus") : FString::Printf(TEXT("challenge:%d"), Index);
	Save->Store();
	FString Options = FString::Printf(TEXT("W=%d?L=%d"), World, L);
	if (!From.IsEmpty()) Options += TEXT("?From=") + From;
	UGameplayStatics::OpenLevel(this, FName(TEXT("/Engine/Maps/Entry")), true, Options);
}

void ALumiGameMode::SpawnMoon(const FVector& At, const FString& Id)
{
	if (Save->Moons.Contains(MoonKey(Id))) return;
	ALumiPickup* P = GetWorld()->SpawnActor<ALumiPickup>(ALumiPickup::StaticClass(), At, FRotator::ZeroRotator);
	P->Setup(ELumiPickup::Moon, Id);
}

void ALumiGameMode::SpawnSparks(const FVector& At, int32 N)
{
	for (int32 i = 0; i < N; i++)
	{
		const float A = i * 2.f * PI / FMath::Max(1, N);
		ALumiPickup* P = GetWorld()->SpawnActor<ALumiPickup>(ALumiPickup::StaticClass(), At + FVector(FMath::Cos(A) * 90.f, FMath::Sin(A) * 90.f, 60.f), FRotator::ZeroRotator);
		P->Setup(ELumiPickup::Spark, FString());
	}
}

void ALumiGameMode::BossDefeated(ALumiBoss* B)
{
	Save->Bosses.AddUnique(FString::Printf(TEXT("W%d"), World));
	Save->Store();
	Toast(TEXT("Boss besiegt!"), 4.f);
	ALumiPickup* P = GetWorld()->SpawnActor<ALumiPickup>(ALumiPickup::StaticClass(), B->Center + FVector(0, 0, 150.f), FRotator::ZeroRotator);
	P->Setup(ELumiPickup::Goal, TEXT("goal"));
}

void ALumiGameMode::PlayerFell()
{
	ALumiCharacter* C = GetLumi();
	if (!C) return;
	C->Health--;
	PlaySfx(TEXT("fall"));
	if (C->Health <= 0) { PlayerDied(); return; }
	C->ResetAt(Respawn, RespawnYaw);
}

void ALumiGameMode::PlayerDied()
{
	ALumiCharacter* C = GetLumi();
	if (!C) return;
	Toast(TEXT("Lumi ruht sich kurz aus …"), 2.f);
	C->Health = C->MaxHealth;
	C->ResetAt(Respawn, RespawnYaw);
}

void ALumiGameMode::Toast(const FString& Text, float Seconds)
{
	ToastText = Text;
	ToastTime = Seconds;
	UE_LOG(LogTemp, Display, TEXT("[Lumi] %s"), *Text);
}

void ALumiGameMode::PlaySfx(const TCHAR* Name)
{
	// Töne liegen (nach Phase 2) unter /Game/Lumi/Audio/<Name>; fehlen sie, bleibt es still
	static TMap<FString, TWeakObjectPtr<USoundBase>> Cache;
	const FString Key(Name);
	USoundBase* S = nullptr;
	if (TWeakObjectPtr<USoundBase>* Hit = Cache.Find(Key)) S = Hit->Get();
	else
	{
		S = LoadObject<USoundBase>(nullptr, *FString::Printf(TEXT("/Game/Lumi/Audio/%s.%s"), Name, Name), nullptr, LOAD_NoWarn | LOAD_Quiet);
		Cache.Add(Key, S);
	}
	if (S) UGameplayStatics::PlaySound2D(this, S);
}

// ---------------- Menü & Grafik ----------------

void ALumiGameMode::ToggleMenu()
{
	bMenu = !bMenu;
	UGameplayStatics::SetGamePaused(this, bMenu);
}

void ALumiGameMode::CycleGraphics()
{
	Upscaler = (ELumiUpscaler)(((int32)Upscaler + 1) % (int32)ELumiUpscaler::Count);
	Save->Upscaler = (int32)Upscaler; Save->Store();
	ULumiGraphics::Apply(Upscaler, Save->bFrameGen, Save->bRayTracing);
	Toast(GraphicsLine(), 4.f);
}

void ALumiGameMode::ToggleFrameGen()
{
	Save->bFrameGen = !Save->bFrameGen; Save->Store();
	ULumiGraphics::Apply(Upscaler, Save->bFrameGen, Save->bRayTracing);
	Toast(GraphicsLine(), 4.f);
}

void ALumiGameMode::ToggleRayTracing()
{
	Save->bRayTracing = !Save->bRayTracing; Save->Store();
	ULumiGraphics::Apply(Upscaler, Save->bFrameGen, Save->bRayTracing);
	Toast(GraphicsLine(), 4.f);
}

void ALumiGameMode::QuitGame()
{
	Save->Store();
	UKismetSystemLibrary::QuitGame(this, UGameplayStatics::GetPlayerController(this, 0), EQuitPreference::Quit, false);
}

FString ALumiGameMode::GraphicsLine() const
{
	return ULumiGraphics::Describe(Upscaler, Save ? Save->bFrameGen : true, Save ? Save->bRayTracing : true);
}
