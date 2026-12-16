#pragma once

#include "CoreMinimal.h"
#include "Animation/AnimInstance.h"
#include "Animation/AnimInstanceProxy.h"
#include "CFAnimInstance.generated.h"

class UAnimSequence;

// The worker-thread half of UCFAnimInstance: samples the two animations and blends them.
USTRUCT()
struct FCFAnimInstanceProxy : public FAnimInstanceProxy
{
	GENERATED_BODY()

public:
	FCFAnimInstanceProxy() = default;
	FCFAnimInstanceProxy(UAnimInstance* InAnimInstance) : FAnimInstanceProxy(InAnimInstance) {}

	virtual void PreUpdate(UAnimInstance* InAnimInstance, float DeltaSeconds) override;
	virtual bool Evaluate(FPoseContext& Output) override;

private:
	// copied from the anim instance on the game thread before each update, so the workers never touch it
	const UAnimSequence* Current = nullptr;
	const UAnimSequence* Previous = nullptr;
	float CurrentTime = 0.f;
	float PreviousTime = 0.f;
	float Blend = 1.f;
};

// A fighter's body pose, set straight from the fight every frame: one animation at the fight's point in it,
// blended in from the one before over a few ticks. There's no anim graph - nothing in here decides anything,
// so the picture can't drift from the hitboxes, and a rollback just shows the right pose again.
UCLASS(Transient, NotBlueprintable)
class CHERRYFORGE_API UCFAnimInstance : public UAnimInstance
{
	GENERATED_BODY()

public:
	// show InCurrent at InCurrentTime seconds, fading in over InPrevious (held at InPreviousTime) as InBlend
	// goes from 0 to 1. No InPrevious, or InBlend of 1, is just InCurrent.
	void ShowPose(UAnimSequence* InCurrent, float InCurrentTime, UAnimSequence* InPrevious, float InPreviousTime, float InBlend);

protected:
	virtual FAnimInstanceProxy* CreateAnimInstanceProxy() override;

private:
	friend struct FCFAnimInstanceProxy;

	UPROPERTY(Transient)
	TObjectPtr<UAnimSequence> Current;

	UPROPERTY(Transient)
	TObjectPtr<UAnimSequence> Previous;

	float CurrentTime = 0.f;
	float PreviousTime = 0.f;
	float Blend = 1.f;
};
