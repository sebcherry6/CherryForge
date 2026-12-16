#pragma once

#include "CoreMinimal.h"
#include "GameFramework/Actor.h"
#include "include/cherryforge.h"
#include "CFFighter.generated.h"

class UAnimSequence;
class UCFAnimInstance;
class UCFFighterLook;
class UMaterialInstanceDynamic;
class USkeletalMeshComponent;
class UStaticMeshComponent;
class UTextRenderComponent;

// One fighter on screen. It doesn't decide anything - every frame the fight director hands it the fight's
// view of this fighter and it shows that.
//
// With a Look that has a character (a MetaHuman), the character is spawned, attached and posed straight from
// the fight; UCFFighterLook says how its animations are found. Without one, the fighter is a stand-in: a
// coloured body that crouches, leans into its attacks, reels when hit and drops when knocked down.
UCLASS()
class CHERRYFORGE_API ACFFighter : public AActor
{
	GENERATED_BODY()

public:
	ACFFighter();

	UPROPERTY(VisibleAnywhere, Category = "Fighter")
	TObjectPtr<USceneComponent> Root;

	// the stand-in
	UPROPERTY(VisibleAnywhere, Category = "Stand-in")
	TObjectPtr<UStaticMeshComponent> Body;

	UPROPERTY(VisibleAnywhere, Category = "Stand-in")
	TObjectPtr<UStaticMeshComponent> Head;

	UPROPERTY(VisibleAnywhere, Category = "Stand-in")
	TObjectPtr<UStaticMeshComponent> Arm;

	// name, state and animation over the fighter's head
	UPROPERTY(VisibleAnywhere, Category = "Fighter")
	TObjectPtr<UTextRenderComponent> Label;

	// P1 red, P2 blue (for the stand-in)
	void SetPlayer(int32 InPlayer, const FString& Name);

	// dresses the fighter in a Look: spawns its character and gathers its animations. The character animates
	// after AnimateAfter has ticked, so the pose is always this frame's.
	void SetLook(UCFFighterLook* InLook, AActor* AnimateAfter);

	// the label is always on for the stand-in; this shows it over a real character too
	void SetLabelVisible(bool bVisible) { bLabelWanted = bVisible; }

	// this frame's view of the fighter, the fight's name for its animation, the fight frame and where it is
	void Show(const CfFighterView& View, FName Animation, int32 Frame, const FVector& WorldPosition);

	bool HasCharacter() const;

protected:
	virtual void EndPlay(const EEndPlayReason::Type Reason) override;

private:
	int32 Player = 1;
	FString FighterName;
	bool bLabelWanted = false;

	UPROPERTY()
	TObjectPtr<UMaterialInstanceDynamic> Paint;

	UPROPERTY()
	TObjectPtr<UCFFighterLook> Look;

	UPROPERTY()
	TObjectPtr<AActor> Character;

	UPROPERTY()
	TObjectPtr<USkeletalMeshComponent> CharacterMesh;

	UPROPERTY()
	TObjectPtr<UCFAnimInstance> Pose;

	// the Look's animations by name: everything in its folder, with the hand-picked ones on top
	UPROPERTY()
	TMap<FName, TObjectPtr<UAnimSequence>> Library;

	// what each of the fight's animations turned out to be, substitutes and all, so that's worked out once
	UPROPERTY()
	TMap<FName, TObjectPtr<UAnimSequence>> Chosen;

	// what's showing, so a change can blend from it
	FName ShownName;
	int32 ShownAnimTime = 0;
	float ShownSeconds = 0.f;
	float FromSeconds = 0.f;
	int32 BlendStart = 0;

	UPROPERTY()
	TObjectPtr<UAnimSequence> ShownClip;

	UPROPERTY()
	TObjectPtr<UAnimSequence> FromClip;

	void GatherAnimations();
	UAnimSequence* ChooseAnimation(FName Name, int32 Move);
	void ShowCharacter(const CfFighterView& View, FName Animation, int32 Frame);
	void ShowStandIn(const CfFighterView& View);
	static USkeletalMeshComponent* FindBody(AActor* Actor, FName Preferred);
	static FString StateName(int32 State);
};
