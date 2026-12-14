#pragma once

#include "CoreMinimal.h"
#include "Engine/DataAsset.h"
#include "CFAnimationSet.generated.h"

class UAnimSequence;

// One fighter's Unreal animations, matched to the fight's animation numbers (the "animations" in their
// fighter.json - 0 is standing, 200 a light punch and so on). The fight says which animation a fighter is in
// and how far through; the matching animation here is played at exactly that point, stretched to fit, so the
// picture always lines up with the hitboxes - and a rollback just shows the right pose again.
UCLASS(BlueprintType)
class CHERRYFORGE_API UCFAnimationSet : public UDataAsset
{
	GENERATED_BODY()

public:
	// animation number -> the animation to show for it
	UPROPERTY(EditAnywhere, Category = "Animations")
	TMap<int32, TObjectPtr<UAnimSequence>> ByNumber;

	// shown for any number that isn't in the map yet
	UPROPERTY(EditAnywhere, Category = "Animations")
	TObjectPtr<UAnimSequence> Fallback;

	UAnimSequence* Find(int32 Number) const
	{
		const TObjectPtr<UAnimSequence>* Found = ByNumber.Find(Number);
		return Found != nullptr && *Found != nullptr ? Found->Get() : Fallback.Get();
	}
};
