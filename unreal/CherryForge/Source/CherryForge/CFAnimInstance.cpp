#include "CFAnimInstance.h"
#include "Animation/AnimNodeBase.h"
#include "Animation/AnimSequence.h"
#include "Animation/AnimationPoseData.h"
#include "AnimationRuntime.h"
#include "BonePose.h"

void UCFAnimInstance::ShowPose(UAnimSequence* InCurrent, float InCurrentTime, UAnimSequence* InPrevious, float InPreviousTime, float InBlend)
{
	Current = InCurrent;
	CurrentTime = InCurrentTime;
	Previous = InPrevious;
	PreviousTime = InPreviousTime;
	Blend = FMath::Clamp(InBlend, 0.f, 1.f);
}

FAnimInstanceProxy* UCFAnimInstance::CreateAnimInstanceProxy()
{
	return new FCFAnimInstanceProxy(this);
}

void FCFAnimInstanceProxy::PreUpdate(UAnimInstance* InAnimInstance, float DeltaSeconds)
{
	FAnimInstanceProxy::PreUpdate(InAnimInstance, DeltaSeconds);

	const UCFAnimInstance* Instance = CastChecked<UCFAnimInstance>(InAnimInstance);
	Current = Instance->Current;
	CurrentTime = Instance->CurrentTime;
	Previous = Instance->Previous;
	PreviousTime = Instance->PreviousTime;
	Blend = Instance->Blend;
}

bool FCFAnimInstanceProxy::Evaluate(FPoseContext& Output)
{
	if (Current == nullptr)
	{
		Output.ResetToRefPose();
		return true;
	}

	FAnimationPoseData Pose(Output);
	Current->GetAnimationPose(Pose, FAnimExtractContext(static_cast<double>(CurrentTime)));

	if (Previous != nullptr && Blend < 1.f)
	{
		FPoseContext Before(Output);
		FAnimationPoseData BeforePose(Before);
		Previous->GetAnimationPose(BeforePose, FAnimExtractContext(static_cast<double>(PreviousTime)));
		FAnimationRuntime::BlendTwoPosesTogetherInPlace(Pose, BeforePose, Blend);
	}

	// the fight moves the fighter, so an animation mustn't carry the body off its spot
	if (Output.Pose.GetNumBones() > 0)
	{
		const FCompactPoseBoneIndex Root(0);
		Output.Pose[Root] = Output.Pose.GetRefPose(Root);
	}
	return true;
}
