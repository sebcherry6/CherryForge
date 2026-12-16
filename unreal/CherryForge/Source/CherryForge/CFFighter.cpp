#include "CFFighter.h"
#include "CFAnimInstance.h"
#include "CFFighterLook.h"
#include "CherryForge.h"
#include "Animation/AnimSequence.h"
#include "AssetRegistry/AssetData.h"
#include "AssetRegistry/IAssetRegistry.h"
#include "Components/SkeletalMeshComponent.h"
#include "Components/StaticMeshComponent.h"
#include "Components/TextRenderComponent.h"
#include "Engine/StaticMesh.h"
#include "Engine/World.h"
#include "Materials/MaterialInstanceDynamic.h"
#include "UObject/ConstructorHelpers.h"

ACFFighter::ACFFighter()
{
	PrimaryActorTick.bCanEverTick = false;

	Root = CreateDefaultSubobject<USceneComponent>(TEXT("Root"));
	SetRootComponent(Root);

	static ConstructorHelpers::FObjectFinder<UStaticMesh> Cube(TEXT("/Engine/BasicShapes/Cube.Cube"));
	static ConstructorHelpers::FObjectFinder<UStaticMesh> Sphere(TEXT("/Engine/BasicShapes/Sphere.Sphere"));

	auto MakePart = [this](const TCHAR* Name, UStaticMesh* Shape)
	{
		UStaticMeshComponent* Part = CreateDefaultSubobject<UStaticMeshComponent>(Name);
		Part->SetupAttachment(Root);
		Part->SetStaticMesh(Shape);
		Part->SetCollisionEnabled(ECollisionEnabled::NoCollision);
		Part->SetMobility(EComponentMobility::Movable);
		return Part;
	};
	Body = MakePart(TEXT("Body"), Cube.Object);
	Head = MakePart(TEXT("Head"), Sphere.Object);
	Arm = MakePart(TEXT("Arm"), Cube.Object);

	Label = CreateDefaultSubobject<UTextRenderComponent>(TEXT("Label"));
	Label->SetupAttachment(Root);
	Label->SetHorizontalAlignment(EHTA_Center);
	Label->SetWorldSize(14.f);
	Label->SetRelativeLocation(FVector(0.f, 0.f, 230.f));
	// faces the camera, which looks along +X
	Label->SetRelativeRotation(FRotator(0.f, 180.f, 0.f));
}

void ACFFighter::SetPlayer(int32 InPlayer, const FString& Name)
{
	Player = InPlayer;
	FighterName = Name.ToUpper();
	if (Paint == nullptr && Body->GetMaterial(0) != nullptr)
	{
		Paint = UMaterialInstanceDynamic::Create(Body->GetMaterial(0), this);
		Body->SetMaterial(0, Paint);
		Head->SetMaterial(0, Paint);
		Arm->SetMaterial(0, Paint);
	}
	if (Paint != nullptr)
	{
		Paint->SetVectorParameterValue(TEXT("Color"), Player == 1 ? FLinearColor(0.55f, 0.04f, 0.03f) : FLinearColor(0.04f, 0.12f, 0.5f));
	}
}

void ACFFighter::SetLook(UCFFighterLook* InLook, AActor* AnimateAfter)
{
	Look = InLook;
	if (Look == nullptr || !Look->Character)
	{
		return;
	}

	FActorSpawnParameters Spawn;
	Spawn.Owner = this;
	Spawn.SpawnCollisionHandlingOverride = ESpawnActorCollisionHandlingMethod::AlwaysSpawn;
	Character = GetWorld()->SpawnActor<AActor>(Look->Character, GetActorTransform(), Spawn);
	if (Character == nullptr)
	{
		UE_LOG(LogCherryForge, Warning, TEXT("%s: couldn't spawn %s"), *FighterName, *GetNameSafe(Look->Character));
		return;
	}
	Character->SetActorEnableCollision(false);
	Character->AttachToComponent(Root, FAttachmentTransformRules::SnapToTargetNotIncludingScale);
	Character->SetActorRelativeRotation(FRotator(0.f, Look->Yaw, 0.f));
	Character->SetActorRelativeScale3D(FVector(Look->Scale));

	CharacterMesh = FindBody(Character, Look->BodyComponent);
	if (CharacterMesh != nullptr)
	{
		CharacterMesh->SetAnimInstanceClass(UCFAnimInstance::StaticClass());
		Pose = Cast<UCFAnimInstance>(CharacterMesh->GetAnimInstance());
	}
	if (Pose == nullptr)
	{
		UE_LOG(LogCherryForge, Warning, TEXT("%s: %s has no skeletal mesh to animate - showing the stand-in"),
			*FighterName, *GetNameSafe(Look->Character));
		Character->Destroy();
		Character = nullptr;
		CharacterMesh = nullptr;
		return;
	}

	// pose this frame's fight, not last frame's
	if (AnimateAfter != nullptr)
	{
		CharacterMesh->AddTickPrerequisiteActor(AnimateAfter);
	}
	GatherAnimations();
}

bool ACFFighter::HasCharacter() const
{
	return Pose != nullptr;
}

USkeletalMeshComponent* ACFFighter::FindBody(AActor* Actor, FName Preferred)
{
	TArray<USkeletalMeshComponent*> Meshes;
	Actor->GetComponents<USkeletalMeshComponent>(Meshes);
	for (USkeletalMeshComponent* Candidate : Meshes)
	{
		if (!Preferred.IsNone() && Candidate->GetFName() == Preferred)
		{
			return Candidate;
		}
	}
	// otherwise the one the others follow
	for (USkeletalMeshComponent* Candidate : Meshes)
	{
		if (!Candidate->LeaderPoseComponent.IsValid() && Candidate->GetSkeletalMeshAsset() != nullptr)
		{
			return Candidate;
		}
	}
	return nullptr;
}

void ACFFighter::GatherAnimations()
{
	Library.Reset();
	Chosen.Reset();

	// every animation in the Look's folder, by asset name - walk_forward counts as walk-forward, and names
	// don't care about capitals
	const FString Folder = Look->AnimationPath();
	TArray<FAssetData> Assets;
	IAssetRegistry::GetChecked().GetAssetsByPath(FName(*Folder), Assets, true);
	for (const FAssetData& Asset : Assets)
	{
		if (!Asset.IsInstanceOf(UAnimSequence::StaticClass()))
		{
			continue;
		}
		if (UAnimSequence* Sequence = Cast<UAnimSequence>(Asset.GetAsset()))
		{
			Library.Add(FName(*Asset.AssetName.ToString().Replace(TEXT("_"), TEXT("-"))), Sequence);
		}
	}

	// the ones picked by hand win
	for (const TPair<FName, TObjectPtr<UAnimSequence>>& Picked : Look->Animations)
	{
		if (Picked.Value != nullptr)
		{
			Library.Add(Picked.Key, Picked.Value);
		}
	}

	if (Library.Num() == 0)
	{
		UE_LOG(LogCherryForge, Warning, TEXT("%s has no animations yet - put some in %s, named after the fight's (stand, walk-forward, punch...)"),
			*FighterName, *Folder);
	}
	else
	{
		UE_LOG(LogCherryForge, Log, TEXT("%s: %d animations from %s"), *FighterName, Library.Num(), *Folder);
	}
}

UAnimSequence* ACFFighter::ChooseAnimation(FName Name, int32 Move)
{
	if (const TObjectPtr<UAnimSequence>* Known = Chosen.Find(Name))
	{
		return *Known;
	}

	// the animation itself, or whatever stands in for it
	auto Lookup = [this](FName Wanted) -> UAnimSequence*
	{
		for (int32 Step = 0; Step < 8 && !Wanted.IsNone(); ++Step)
		{
			if (const TObjectPtr<UAnimSequence>* Found = Library.Find(Wanted))
			{
				return *Found;
			}
			const FName* Instead = Look->Substitutes.Find(Wanted);
			Wanted = Instead != nullptr ? *Instead : NAME_None;
		}
		return nullptr;
	};

	UAnimSequence* Clip = Lookup(Name);
	if (Clip == nullptr)
	{
		Clip = Lookup(UCFFighterLook::GeneralName(Move));
	}
	if (Clip == nullptr)
	{
		Clip = Look->Fallback;
	}
	if (Clip == nullptr)
	{
		Clip = Lookup(TEXT("stand"));
	}
	Chosen.Add(Name, Clip);
	return Clip;
}

void ACFFighter::Show(const CfFighterView& View, FName Animation, int32 Frame, const FVector& WorldPosition)
{
	SetActorLocation(WorldPosition);
	// the fight runs left to right along the world's Y axis: facing right looks down +Y, facing left down -Y
	SetActorRotation(FRotator(0.f, View.facing >= 0 ? 90.f : -90.f, 0.f));

	const bool bCharacter = HasCharacter();
	Body->SetVisibility(!bCharacter);
	Head->SetVisibility(!bCharacter);
	Arm->SetVisibility(!bCharacter);

	if (bCharacter)
	{
		ShowCharacter(View, Animation, Frame);
	}
	else
	{
		ShowStandIn(View);
	}

	const bool bLabel = bLabelWanted || !bCharacter;
	Label->SetVisibility(bLabel);
	if (bLabel)
	{
		FString Text = FString::Printf(TEXT("%s\n%s"), *FighterName, *StateName(View.state));
		if (!Animation.IsNone())
		{
			Text += TEXT("  ") + Animation.ToString();
		}
		Label->SetText(FText::FromString(Text));
		// readable whichever way the fighter faces
		Label->SetWorldRotation(FRotator(0.f, 180.f, 0.f));
	}
}

void ACFFighter::ShowCharacter(const CfFighterView& View, FName Animation, int32 Frame)
{
	UAnimSequence* Clip = ChooseAnimation(Animation, View.move);
	const bool bOwnSpeed = Look->OwnSpeed.Contains(Animation);

	// where we are in it: loops at their own pace from when the fight state began; everything else at the
	// same point as the fight's version, stretched to fit, or plain seconds if the fight's holds forever
	float Seconds = 0.f;
	if (Clip != nullptr)
	{
		const float Length = Clip->GetPlayLength();
		if (bOwnSpeed)
		{
			Seconds = Length > 0.f ? FMath::Fmod(View.stateTime / 60.f, Length) : 0.f;
		}
		else if (View.animLength > 0)
		{
			Seconds = Length * FMath::Clamp(static_cast<float>(View.animTime) / View.animLength, 0.f, 1.f);
		}
		else
		{
			Seconds = FMath::Min(View.animTime / 60.f, Length);
		}
	}

	// a new animation - or the same one starting over - blends in from whatever was showing
	const bool bStartedOver = Animation == ShownName && !bOwnSpeed && View.animTime < ShownAnimTime;
	if (Animation != ShownName || bStartedOver)
	{
		FromClip = ShownClip;
		FromSeconds = ShownSeconds;
		BlendStart = Frame;
		ShownName = Animation;
	}
	// a fresh match counts frames from 0 again
	if (Frame < BlendStart)
	{
		BlendStart = Frame;
	}
	ShownClip = Clip;
	ShownSeconds = Seconds;
	ShownAnimTime = View.animTime;

	const int32 Ticks = Look->BlendTicks;
	const float Blend = Ticks <= 0 || FromClip == nullptr
		? 1.f
		: FMath::Clamp(static_cast<float>(Frame - BlendStart) / Ticks, 0.f, 1.f);
	Pose->ShowPose(Clip, Seconds, FromClip, FromSeconds, Blend);
}

void ACFFighter::ShowStandIn(const CfFighterView& View)
{
	const bool bCrouching = View.state == CF_STATE_CROUCH;
	const bool bDown = View.state == CF_STATE_DOWN || View.state == CF_STATE_FALL || (View.flags & CF_FIGHTER_KNOCKED_OUT) != 0;
	const bool bHurt = View.state == CF_STATE_HIT_STUN || View.state == CF_STATE_GUARD_HIT || View.state == CF_STATE_DAZED;
	const bool bAttacking = View.state == CF_STATE_ATTACK;

	// local +X is the way the fighter faces (the actor's turned to face along the fight)
	Head->SetRelativeScale3D(FVector(0.3f));
	float ArmHeight = 0.f;
	if (bDown)
	{
		// flat on their back
		Body->SetRelativeScale3D(FVector(1.7f, 0.5f, 0.35f));
		Body->SetRelativeRotation(FRotator::ZeroRotator);
		Body->SetRelativeLocation(FVector(-60.f, 0.f, 17.f));
		Head->SetRelativeLocation(FVector(-160.f, 0.f, 18.f));
	}
	else
	{
		// 170 cm standing, 95 crouched; leaning into attacks, rocked back when hit
		const float Height = bCrouching ? 95.f : 170.f;
		const float Lean = bHurt ? -18.f : bAttacking ? 10.f : 0.f;
		Body->SetRelativeScale3D(FVector(0.35f, 0.5f, Height / 100.f));
		Body->SetRelativeRotation(FRotator(-Lean, 0.f, 0.f));
		Body->SetRelativeLocation(FVector(0.f, 0.f, Height / 2.f));
		Head->SetRelativeLocation(FVector(bHurt ? -14.f : bAttacking ? 8.f : 0.f, 0.f, Height + 18.f));
		ArmHeight = Height * 0.72f;
	}

	// the arm shoots out while attacking
	Arm->SetVisibility(bAttacking && !bDown);
	Arm->SetRelativeScale3D(FVector(0.7f, 0.12f, 0.12f));
	Arm->SetRelativeLocation(FVector(45.f, 0.f, ArmHeight));
}

void ACFFighter::EndPlay(const EEndPlayReason::Type Reason)
{
	// the character's a separate actor riding along; it goes when the fighter does
	if (Reason == EEndPlayReason::Destroyed && Character != nullptr)
	{
		Character->Destroy();
		Character = nullptr;
	}
	Super::EndPlay(Reason);
}

FString ACFFighter::StateName(int32 State)
{
	static const TCHAR* Names[] = {
		TEXT("INTRO"), TEXT("STAND"), TEXT("WALK"), TEXT("CROUCH"), TEXT("JUMP"), TEXT("AIR"), TEXT("LAND"), TEXT("RUN"),
		TEXT("GUARD"), TEXT("ATTACK"), TEXT("GUARD HIT"), TEXT("HIT"), TEXT("FALL"), TEXT("DOWN"), TEXT("GET UP"),
		TEXT("WIN"), TEXT("LOSE"), TEXT("DAZED"), TEXT("THROWN"), TEXT("CHARGE"), TEXT("CINEMATIC")
	};
	return State >= 0 && State < static_cast<int32>(UE_ARRAY_COUNT(Names)) ? FString(Names[State]) : FString::Printf(TEXT("STATE %d"), State);
}
