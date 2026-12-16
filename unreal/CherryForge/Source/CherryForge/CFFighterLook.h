#pragma once

#include "CoreMinimal.h"
#include "Engine/DataAsset.h"
#include "Templates/SubclassOf.h"
#include "UObject/SoftObjectPath.h"
#include "CFFighterLook.generated.h"

class AActor;
class UAnimSequence;

// How one fighter looks in 3D: the character to show (a MetaHuman's BP_ Blueprint) and the animations for the
// fight's moves. Make one per fighter at /Game/Fighters/<fighter id>/Look - that's where the fight director
// looks (so Temper's is /Game/Fighters/temper/Look).
//
// Animations go by the fight's own names for them ("stand", "jab", "hit-high-hard"). For each one it uses:
//   1. the Animations map, if it lists that name
//   2. an animation asset with that name in the animation folder (walk-forward or walk_forward)
//   3. its substitute, found the same way (hit-low-light -> hit-high-light -> ...)
//   4. a general one for that kind of move: punch, kick, crouch-punch, crouch-kick, air-punch, air-kick,
//      throw or special
//   5. Fallback, and after that stand
// so a handful of animations is enough to see a fighter move, and the rest can come in over time.
UCLASS(BlueprintType)
class CHERRYFORGE_API UCFFighterLook : public UDataAsset
{
	GENERATED_BODY()

public:
	UCFFighterLook();

	// what to show: a MetaHuman's BP_ Blueprint, or any actor with a skeletal mesh in it
	UPROPERTY(EditAnywhere, Category = "Character")
	TSubclassOf<AActor> Character;

	// the skeletal mesh in it that gets animated - the rest (a MetaHuman's face and clothes) follow it.
	// If there's none by this name, it's the first one that isn't following another.
	UPROPERTY(EditAnywhere, Category = "Character")
	FName BodyComponent = TEXT("Body");

	// turns the character to face the way the fighter does. Unreal characters face +Y, hence -90.
	UPROPERTY(EditAnywhere, Category = "Character")
	float Yaw = -90.f;

	// size against the fight's hitboxes, which make Temper about 1.89 m tall and Kiln 2.02 m
	UPROPERTY(EditAnywhere, Category = "Character", meta = (ClampMin = "0.5", ClampMax = "2.0"))
	float Scale = 1.f;

	// where the animations named after the fight's ones are. Empty means the Animations folder next to this.
	UPROPERTY(EditAnywhere, Category = "Animations", meta = (ContentDir))
	FDirectoryPath AnimationFolder;

	// animations picked by hand, which win over the folder
	UPROPERTY(EditAnywhere, Category = "Animations")
	TMap<FName, TObjectPtr<UAnimSequence>> Animations;

	// what to show for an animation that isn't there yet
	UPROPERTY(EditAnywhere, Category = "Animations")
	TMap<FName, FName> Substitutes;

	// the last resort before plain standing
	UPROPERTY(EditAnywhere, Category = "Animations")
	TObjectPtr<UAnimSequence> Fallback;

	// these play at their own speed and loop (idles, walks, air poses). Everything else is stretched to the
	// fight's timing, so a punch connects on the tick the fight says it does.
	UPROPERTY(EditAnywhere, Category = "Animations")
	TSet<FName> OwnSpeed;

	// fight ticks to blend one animation into the next
	UPROPERTY(EditAnywhere, Category = "Animations", meta = (ClampMin = "0", ClampMax = "15"))
	int32 BlendTicks = 4;

	// the content folder the animations come from, as a package path ("/Game/Fighters/temper/Animations")
	FString AnimationPath() const;

	// the general animation for a fight move number (punch, kick...), or none for things that aren't attacks
	static FName GeneralName(int32 Move);
};
