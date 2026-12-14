#include "CFGameMode.h"
#include "CFFightDirector.h"
#include "CFHud.h"
#include "EngineUtils.h"
#include "GameFramework/Pawn.h"

ACFGameMode::ACFGameMode()
{
	HUDClass = ACFHud::StaticClass();
	DefaultPawnClass = APawn::StaticClass();
}

void ACFGameMode::StartPlay()
{
	// before Super, so the director's BeginPlay runs with everything else's
	if (!TActorIterator<ACFFightDirector>(GetWorld()))
	{
		FActorSpawnParameters Spawn;
		Spawn.SpawnCollisionHandlingOverride = ESpawnActorCollisionHandlingMethod::AlwaysSpawn;
		GetWorld()->SpawnActor<ACFFightDirector>(ACFFightDirector::StaticClass(), FTransform::Identity, Spawn);
	}
	Super::StartPlay();
}
