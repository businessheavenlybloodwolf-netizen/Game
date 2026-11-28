#include "LumiSaveGame.h"
#include "Kismet/GameplayStatics.h"

int32 ULumiSaveGame::MoonCount(int32 World) const
{
	const FString Prefix = FString::Printf(TEXT("W%d:"), World);
	int32 N = 0;
	for (const FString& M : Moons) if (M.StartsWith(Prefix)) N++;
	return N;
}

ULumiSaveGame* ULumiSaveGame::LoadOrCreate()
{
	if (UGameplayStatics::DoesSaveGameExist(SlotName(), 0))
		if (ULumiSaveGame* S = Cast<ULumiSaveGame>(UGameplayStatics::LoadGameFromSlot(SlotName(), 0))) return S;
	return Cast<ULumiSaveGame>(UGameplayStatics::CreateSaveGameObject(ULumiSaveGame::StaticClass()));
}

void ULumiSaveGame::Store()
{
	UGameplayStatics::SaveGameToSlot(this, SlotName(), 0);
}
