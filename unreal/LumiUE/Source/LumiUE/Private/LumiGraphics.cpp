#include "LumiGraphics.h"
#include "HAL/IConsoleManager.h"
#include "Engine/Engine.h"
#include "Engine/GameViewportClient.h"
#include "RHI.h"
#include "RenderUtils.h"

static IConsoleVariable* CVar(const TCHAR* Name) { return IConsoleManager::Get().FindConsoleVariable(Name); }
static void SetI(const TCHAR* Name, int32 V) { if (IConsoleVariable* C = CVar(Name)) C->Set(V, ECVF_SetByGameSetting); }
static void SetF(const TCHAR* Name, float V) { if (IConsoleVariable* C = CVar(Name)) C->Set(V, ECVF_SetByGameSetting); }

bool ULumiGraphics::HasDLSS()
{
	// Das DLSS-Plugin registriert diese Variablen nur, wenn es geladen ist; "r.NGX.DLSS.Available" meldet Hardware-Unterstützung
	if (!CVar(TEXT("r.NGX.DLSS.Enable"))) return false;
	if (IConsoleVariable* A = CVar(TEXT("r.NGX.DLSS.Available"))) return A->GetInt() != 0;
	return true;
}

bool ULumiGraphics::HasFrameGen()
{
	if (!CVar(TEXT("r.Streamline.DLSSG.Enable"))) return false;
	if (IConsoleVariable* A = CVar(TEXT("r.Streamline.DLSSG.Available"))) return A->GetInt() != 0;
	return true;
}

bool ULumiGraphics::HasRayTracing()
{
	return GRHISupportsRayTracing && IsRayTracingEnabled();
}

FIntPoint ULumiGraphics::OutputSize()
{
	if (GEngine && GEngine->GameViewport && GEngine->GameViewport->Viewport) return GEngine->GameViewport->Viewport->GetSizeXY();
	return FIntPoint(1920, 1080);
}

float ULumiGraphics::RenderPercent(ELumiUpscaler Mode)
{
	const float H = FMath::Max(1, OutputSize().Y);
	switch (Mode)
	{
	case ELumiUpscaler::Auto:
	case ELumiUpscaler::TSR: return H <= 1088.f ? 100.f : FMath::Max(1080.f / H, 0.5f) * 100.f;
	case ELumiUpscaler::DLSSQuality: return 66.7f;
	case ELumiUpscaler::DLSSBalanced: return 58.f;
	case ELumiUpscaler::DLSSPerformance: return 50.f;
	default: return 100.f;
	}
}

FString ULumiGraphics::ModeName(ELumiUpscaler Mode)
{
	switch (Mode)
	{
	case ELumiUpscaler::Auto: return TEXT("Automatisch");
	case ELumiUpscaler::DLAA: return TEXT("DLAA");
	case ELumiUpscaler::DLSSQuality: return TEXT("DLSS Qualität");
	case ELumiUpscaler::DLSSBalanced: return TEXT("DLSS Ausgewogen");
	case ELumiUpscaler::DLSSPerformance: return TEXT("DLSS Leistung");
	case ELumiUpscaler::TSR: return TEXT("TSR");
	default: return TEXT("Nativ");
	}
}

void ULumiGraphics::Apply(ELumiUpscaler Mode, bool bFrameGen, bool bRayTracing)
{
	const bool bDLSS = HasDLSS();
	const float Pct = RenderPercent(Mode);
	const bool bWantsNvidia = Mode == ELumiUpscaler::Auto || Mode == ELumiUpscaler::DLAA || Mode == ELumiUpscaler::DLSSQuality
		|| Mode == ELumiUpscaler::DLSSBalanced || Mode == ELumiUpscaler::DLSSPerformance;

	SetI(TEXT("r.AntiAliasingMethod"), 4); // TSR als Basis; DLSS ersetzt ihn, wenn aktiv
	if (bDLSS && bWantsNvidia)
	{
		const bool bNative = Pct >= 99.9f;
		SetI(TEXT("r.NGX.DLSS.Enable"), bNative ? 0 : 1);
		SetI(TEXT("r.NGX.DLAA.Enable"), bNative ? 1 : 0);
	}
	else
	{
		SetI(TEXT("r.NGX.DLSS.Enable"), 0);
		SetI(TEXT("r.NGX.DLAA.Enable"), 0);
	}
	SetF(TEXT("r.ScreenPercentage"), Pct);
	SetI(TEXT("r.ScreenPercentage.Mode"), 2); // manuell

	// Frame Generation braucht DLSS oder DLAA; Reflex senkt die Latenz
	SetI(TEXT("r.Streamline.DLSSG.Enable"), (bFrameGen && HasFrameGen() && bDLSS && bWantsNvidia) ? 1 : 0);
	SetI(TEXT("t.Streamline.Reflex.Enable"), 1);

	// Raytracing für Lumen (globale Beleuchtung, Reflexionen); ohne RT-Hardware nutzt Lumen Software-Tracing
	SetI(TEXT("r.Lumen.HardwareRayTracing"), (bRayTracing && HasRayTracing()) ? 1 : 0);
	SetI(TEXT("r.Lumen.Reflections.HardwareRayTracing"), (bRayTracing && HasRayTracing()) ? 1 : 0);
}

FString ULumiGraphics::Describe(ELumiUpscaler Mode, bool bFrameGen, bool bRayTracing)
{
	const FIntPoint Out = OutputSize();
	const float Pct = RenderPercent(Mode);
	const int32 InH = FMath::RoundToInt(Out.Y * Pct / 100.f);
	const bool bNvidia = HasDLSS();
	FString Tech;
	const bool bWantsNvidia = Mode != ELumiUpscaler::TSR && Mode != ELumiUpscaler::Native;
	if (bWantsNvidia && bNvidia) Tech = Pct >= 99.9f ? TEXT("DLAA") : TEXT("DLSS");
	else Tech = Pct >= 99.9f ? TEXT("nativ + TSR") : TEXT("TSR");
	FString S = FString::Printf(TEXT("Upscaling: %s -> %s (%dp -> %dp)"), *ModeName(Mode), *Tech, InH, Out.Y);
	S += FString::Printf(TEXT("   ·   Frame Generation: %s"), !HasFrameGen() ? TEXT("nicht verfügbar") : (bFrameGen ? TEXT("an") : TEXT("aus")));
	S += FString::Printf(TEXT("   ·   Raytracing: %s"), !HasRayTracing() ? TEXT("nicht verfügbar") : (bRayTracing ? TEXT("an") : TEXT("aus")));
	if (bWantsNvidia && !bNvidia) S += TEXT("   ·   (DLSS-Plugin fehlt -> TSR)");
	return S;
}
