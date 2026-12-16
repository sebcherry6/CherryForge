#pragma once

#include "CoreMinimal.h"
#include "GameFramework/Actor.h"
#include "include/cherryforge.h"
#include "CFFightDirector.generated.h"

class ACFFighter;
class UCFFighterLook;
class APlayerController;
class UCameraComponent;
class UMaterialInstanceDynamic;
class UStaticMesh;
class UStaticMeshComponent;

// Runs one fight. The fight itself is the C# one in CherryForgeNative.dll - this feeds it buttons sixty times
// a second, whatever Unreal's frame rate is doing, and shows the result: the two fighters, their ki blasts
// and beams, and a side-on camera that follows the action. The HUD reads the bars and the clock from here.
//
// Drop one in a level to set the fighters and arena, or let the game mode spawn one with the defaults.
UCLASS()
class CHERRYFORGE_API ACFFightDirector : public AActor
{
	GENERATED_BODY()

public:
	ACFFightDirector();

	// fighter ids, the folder names in content/fighters
	UPROPERTY(EditAnywhere, Category = "Fight")
	FString P1Fighter = TEXT("temper");

	UPROPERTY(EditAnywhere, Category = "Fight")
	FString P2Fighter = TEXT("kiln");

	// a folder in content/arenas - sets the stage size and walls
	UPROPERTY(EditAnywhere, Category = "Fight")
	FString Arena = TEXT("forge-floor");

	// -1 is a person, 0/1/2 a CPU on easy/normal/hard
	UPROPERTY(EditAnywhere, Category = "Fight", meta = (ClampMin = "-1", ClampMax = "2"))
	int32 P1Cpu = -1;

	UPROPERTY(EditAnywhere, Category = "Fight", meta = (ClampMin = "-1", ClampMax = "2"))
	int32 P2Cpu = 1;

	// simple inputs: specials on one button, like the MonoGame game's option
	UPROPERTY(EditAnywhere, Category = "Fight")
	bool bP1Simple = false;

	UPROPERTY(EditAnywhere, Category = "Fight")
	bool bP2Simple = false;

	UPROPERTY(EditAnywhere, Category = "Fight")
	bool bSkipIntros = true;

	// the repo's content folder; left empty it's found from where the project lives
	UPROPERTY(EditAnywhere, Category = "Fight")
	FString ContentFolder;

	// one stage unit (the 320-wide classic fight space) in centimetres
	UPROPERTY(EditAnywhere, Category = "Look")
	float CentimetresPerUnit = 2.f;

	// each fighter's Look is found at /Game/Fighters/<fighter id>/Look; one listed here (by fighter id) wins,
	// for trying a Look out without moving it there
	UPROPERTY(EditAnywhere, Category = "Look")
	TMap<FString, TObjectPtr<UCFFighterLook>> Looks;

	// name, state and animation over real characters too, not just the stand-ins
	UPROPERTY(EditAnywhere, Category = "Look")
	bool bShowLabels = false;

	// a floor and some light, for testing in an empty level. Turn off in a real arena.
	UPROPERTY(EditAnywhere, Category = "Look")
	bool bBuildPlaceholderStage = true;

	UPROPERTY(EditAnywhere, Category = "Camera")
	float FieldOfView = 38.f;

	UPROPERTY(EditAnywhere, Category = "Camera")
	float CameraHeight = 140.f;

	UPROPERTY(EditAnywhere, Category = "Camera")
	float ClosestCamera = 900.f;

	// once the match is won, how long until a fresh one starts
	UPROPERTY(EditAnywhere, Category = "Fight")
	float RestartAfterSeconds = 6.f;

	UPROPERTY(VisibleAnywhere, Category = "Camera")
	TObjectPtr<UCameraComponent> Camera;

	// for the HUD
	bool IsRunning() const { return Fight != 0; }
	const FString& GetError() const { return Error; }
	const CfMatchView& GetMatch() const { return Match; }
	const CfFighterView& GetFighter(int32 Player) const { return Player == 1 ? P1View : P2View; }
	const FString& GetFighterName(int32 Player) const { return Player == 1 ? P1Fighter : P2Fighter; }
	// the last big moment ("COUNTER", "K.O." ...) and how long ago, in seconds
	const FString& GetCallout() const { return Callout; }
	float GetCalloutAge() const { return CalloutAge; }

	virtual void Tick(float DeltaSeconds) override;

protected:
	virtual void BeginPlay() override;
	virtual void EndPlay(const EEndPlayReason::Type Reason) override;

private:
	int32 Fight = 0;
	FString Error;
	double Unspent = 0.0;
	float MatchOverFor = 0.f;
	CfMatchView Match = {};
	CfFighterView P1View = {};
	CfFighterView P2View = {};
	FString Callout;
	float CalloutAge = 100.f;
	float Shake = 0.f;

	UPROPERTY()
	TObjectPtr<ACFFighter> P1;

	UPROPERTY()
	TObjectPtr<ACFFighter> P2;

	// ki blasts and beams, reused
	UPROPERTY()
	TArray<TObjectPtr<UStaticMeshComponent>> Blasts;

	UPROPERTY()
	TObjectPtr<UMaterialInstanceDynamic> BlastPaint;

	UPROPERTY()
	TObjectPtr<UStaticMesh> SphereShape;

	UPROPERTY()
	TObjectPtr<UStaticMesh> PlaneShape;

	// the fight's names for each player's animation numbers, asked for once each
	TMap<int32, FName> P1Names;
	TMap<int32, FName> P2Names;

	bool StartFight();
	void StopFight();
	void Step();
	void ReadViews();
	void React(const CfEvent& Event);
	void ShowProjectiles();
	void MoveCamera(float DeltaSeconds, bool bSnap);
	void BuildPlaceholderStage();
	void Fail(const FString& Why);
	UCFFighterLook* FindLook(const FString& Id) const;
	FName AnimationName(int32 Player, int32 Anim);

	APlayerController* LocalController() const;
	uint16 ReadPlayerOne(const APlayerController* Controller) const;
	uint16 ReadPlayerTwo(const APlayerController* Controller) const;

	FVector ToWorld(float X, float Y) const;
};
