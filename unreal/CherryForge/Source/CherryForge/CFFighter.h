#pragma once

#include "CoreMinimal.h"
#include "GameFramework/Actor.h"
#include "include/cherryforge.h"
#include "CFFighter.generated.h"

class UCFAnimationSet;
class UAnimSequence;
class UMaterialInstanceDynamic;
class UStaticMeshComponent;
class USkeletalMeshComponent;
class UTextRenderComponent;

// One fighter on screen. It doesn't decide anything - every frame the fight director hands it the fight's
// view of this fighter and it shows that.
//
// Until a fighter has a real character (a skeletal mesh and an animation set), it's drawn as a stand-in: a
// coloured body that crouches, leans into its attacks, reels when hit and drops when knocked down, with a
// label saying what the fight thinks it's doing. Give it a Mesh and Animations and the stand-in hides itself.
UCLASS()
class CHERRYFORGE_API ACFFighter : public AActor
{
	GENERATED_BODY()

public:
	ACFFighter();

	UPROPERTY(VisibleAnywhere, Category = "Fighter")
	TObjectPtr<USceneComponent> Root;

	// the real character, once there is one
	UPROPERTY(VisibleAnywhere, Category = "Fighter")
	TObjectPtr<USkeletalMeshComponent> Mesh;

	UPROPERTY(EditAnywhere, Category = "Fighter")
	TObjectPtr<UCFAnimationSet> Animations;

	// the stand-in
	UPROPERTY(VisibleAnywhere, Category = "Stand-in")
	TObjectPtr<UStaticMeshComponent> Body;

	UPROPERTY(VisibleAnywhere, Category = "Stand-in")
	TObjectPtr<UStaticMeshComponent> Head;

	UPROPERTY(VisibleAnywhere, Category = "Stand-in")
	TObjectPtr<UStaticMeshComponent> Arm;

	UPROPERTY(VisibleAnywhere, Category = "Stand-in")
	TObjectPtr<UTextRenderComponent> Label;

	// P1 red, P2 blue
	void SetPlayer(int32 InPlayer, const FString& Name);

	// this frame's fight view, and where that is in the world
	void Show(const CfFighterView& View, const FVector& WorldPosition);

private:
	int32 Player = 1;
	FString FighterName;
	int32 ShownAnimation = INDEX_NONE;

	UPROPERTY()
	TObjectPtr<UMaterialInstanceDynamic> Paint;

	bool HasCharacter() const;
	void ShowCharacter(const CfFighterView& View);
	void ShowStandIn(const CfFighterView& View);
	static FString StateName(int32 State);
};
