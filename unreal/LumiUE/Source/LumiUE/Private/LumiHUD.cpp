#include "LumiHUD.h"
#include "LumiCharacter.h"
#include "LumiGameMode.h"
#include "Engine/Canvas.h"
#include "Engine/Engine.h"
#include "Engine/Font.h"
#include "Kismet/GameplayStatics.h"

void ALumiHUD::Text(const FString& S, float X, float Y, const FLinearColor& Col, UFont* Font, float Scale, bool bCenter)
{
	float W = 0.f, H = 0.f;
	Canvas->TextSize(Font, S, W, H, Scale, Scale);
	const float PX = bCenter ? X - W / 2.f : X;
	// weicher Schatten für Lesbarkeit
	DrawText(S, FLinearColor(0.f, 0.f, 0.f, 0.55f * Col.A), PX + 2.f * Scale, Y + 2.f * Scale, Font, Scale);
	DrawText(S, Col, PX, Y, Font, Scale);
}

void ALumiHUD::DrawHUD()
{
	Super::DrawHUD();
	ALumiGameMode* G = Cast<ALumiGameMode>(UGameplayStatics::GetGameMode(this));
	ALumiCharacter* C = Cast<ALumiCharacter>(GetOwningPawn());
	if (!G || !Canvas) return;
	const float K = Canvas->ClipY / 1080.f;
	UFont* Big = GEngine->GetLargeFont();
	UFont* Mid = GEngine->GetMediumFont();

	// Herzen, Funken, Mondsteine (oben links)
	if (C)
	{
		Text(FString::Printf(TEXT("Herzen  %d / %d"), C->Health, C->MaxHealth), 40.f * K, 30.f * K, FLinearColor(1.f, 0.35f, 0.45f), Big, 1.6f * K);
	}
	Text(FString::Printf(TEXT("Funken  %d / %d"), G->SparksHere, G->SparksTotalHere), 40.f * K, 80.f * K, FLinearColor(1.f, 0.85f, 0.3f), Big, 1.3f * K);
	Text(FString::Printf(TEXT("Mondsteine  %d   (Boss-Tor ab %d)"), G->MoonsWorld(), G->BossRequirement()), 40.f * K, 122.f * K, FLinearColor(0.7f, 0.8f, 1.f), Big, 1.3f * K);

	// Level-Banner
	if (G->BannerTime > 0.f)
	{
		const float A = FMath::Clamp(G->BannerTime, 0.f, 1.f);
		Text(G->LevelTitle, Canvas->ClipX / 2.f, 140.f * K, FLinearColor(1.f, 1.f, 1.f, A), Big, 2.6f * K, true);
		Text(G->Index < 0 ? TEXT("Reich") : G->Index == 5 ? TEXT("Boss") : G->Index == 6 ? TEXT("Bonus") : TEXT("Herausforderung"), Canvas->ClipX / 2.f, 205.f * K, FLinearColor(1.f, 0.9f, 0.7f, A), Mid, 1.6f * K, true);
	}

	// Hinweis (Toast)
	if (G->ToastTime > 0.f && !G->ToastText.IsEmpty())
	{
		const float A = FMath::Clamp(G->ToastTime * 2.f, 0.f, 1.f);
		DrawRect(FLinearColor(0.05f, 0.03f, 0.1f, 0.55f * A), Canvas->ClipX * 0.15f, Canvas->ClipY - 170.f * K, Canvas->ClipX * 0.7f, 70.f * K);
		Text(G->ToastText, Canvas->ClipX / 2.f, Canvas->ClipY - 155.f * K, FLinearColor(1.f, 1.f, 1.f, A), Mid, 1.5f * K, true);
	}

	// Pausemenü
	if (G->IsMenuOpen())
	{
		DrawRect(FLinearColor(0.02f, 0.01f, 0.06f, 0.6f), 0.f, 0.f, Canvas->ClipX, Canvas->ClipY);
		float Y = Canvas->ClipY * 0.3f;
		Text(TEXT("Pause"), Canvas->ClipX / 2.f, Y, FLinearColor::White, Big, 3.f * K, true); Y += 110.f * K;
		const TCHAR* Lines[] = {
			TEXT("Esc  –  weiterspielen"),
			TEXT("E  –  zurück ins Reich"),
			TEXT("F2  –  Upscaling wechseln (Auto / DLAA / DLSS / TSR / Nativ)"),
			TEXT("F3  –  Frame Generation an/aus"),
			TEXT("F4  –  Raytracing an/aus"),
			TEXT("F10  –  Spiel beenden"),
		};
		for (const TCHAR* L : Lines) { Text(L, Canvas->ClipX / 2.f, Y, FLinearColor(0.9f, 0.9f, 1.f), Mid, 1.6f * K, true); Y += 48.f * K; }
		Y += 30.f * K;
		Text(G->GraphicsLine(), Canvas->ClipX / 2.f, Y, FLinearColor(0.6f, 1.f, 0.85f), Mid, 1.2f * K, true);
	}
}
