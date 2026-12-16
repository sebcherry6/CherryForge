#pragma once

#include "CoreMinimal.h"
#include "GameFramework/GameModeBase.h"
#include "CFGameMode.generated.h"

// The default game mode (set in DefaultEngine.ini): the fight HUD, a fight director - the one placed in the
// level, or a fresh one with the defaults if there isn't one - and a plain, invisible pawn for the player, so
// Unreal doesn't hand them a spectator that flies about on WASD.
UCLASS()
class CHERRYFORGE_API ACFGameMode : public AGameModeBase
{
	GENERATED_BODY()

public:
	ACFGameMode();

	virtual void StartPlay() override;
};
