#include "CFFighter.h"
#include "CFAnimationSet.h"
#include "Animation/AnimSequence.h"
#include "Components/SkeletalMeshComponent.h"
#include "Components/StaticMeshComponent.h"
#include "Components/TextRenderComponent.h"
#include "Engine/StaticMesh.h"
#include "Materials/MaterialInstanceDynamic.h"
#include "UObject/ConstructorHelpers.h"

ACFFighter::ACFFighter()
{
	PrimaryActorTick.bCanEverTick = false;

	Root = CreateDefaultSubobject<USceneComponent>(TEXT("Root"));
	SetRootComponent(Root);

	Mesh = CreateDefaultSubobject<USkeletalMeshComponent>(TEXT("Mesh"));
	Mesh->SetupAttachment(Root);
	Mesh->SetAnimationMode(EAnimationMode::AnimationSingleNode);
	Mesh->SetCollisionEnabled(ECollisionEnabled::NoCollision);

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

bool ACFFighter::HasCharacter() const
{
	return Mesh->GetSkeletalMeshAsset() != nullptr && Animations != nullptr;
}

void ACFFighter::Show(const CfFighterView& View, const FVector& WorldPosition)
{
	SetActorLocation(WorldPosition);
	// the fight runs left to right along the world's Y axis: facing right looks down +Y, facing left down -Y
	SetActorRotation(FRotator(0.f, View.facing >= 0 ? 90.f : -90.f, 0.f));

	const bool bCharacter = HasCharacter();
	Mesh->SetVisibility(bCharacter);
	Body->SetVisibility(!bCharacter);
	Head->SetVisibility(!bCharacter);
	Arm->SetVisibility(!bCharacter);

	if (bCharacter)
	{
		ShowCharacter(View);
	}
	else
	{
		ShowStandIn(View);
	}

	FString Text = FString::Printf(TEXT("%s\n%s"), *FighterName, *StateName(View.state));
	if (View.move >= 0)
	{
		Text += FString::Printf(TEXT("  move %d"), View.move);
	}
	Label->SetText(FText::FromString(Text));
	// the label stays readable whichever way the fighter faces
	Label->SetWorldRotation(FRotator(0.f, 180.f, 0.f));
}

void ACFFighter::ShowCharacter(const CfFighterView& View)
{
	UAnimSequence* Animation = Animations->Find(View.anim);
	if (Animation == nullptr)
	{
		return;
	}
	if (View.anim != ShownAnimation || Mesh->GetSingleNodeInstance() == nullptr)
	{
		Mesh->PlayAnimation(Animation, false);
		Mesh->SetPlayRate(0.f); // the fight sets the time, not the clock
		ShownAnimation = View.anim;
	}

	// the same point through the animation as the fight's: stretched to fit if the Unreal one is a different
	// length, plain seconds if the fight's version holds forever
	const float Length = Animation->GetPlayLength();
	const float Seconds = View.animLength > 0
		? Length * FMath::Clamp(static_cast<float>(View.animTime) / View.animLength, 0.f, 1.f)
		: FMath::Min(View.animTime / 60.f, Length);
	Mesh->SetPosition(Seconds, false);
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

FString ACFFighter::StateName(int32 State)
{
	static const TCHAR* Names[] = {
		TEXT("INTRO"), TEXT("STAND"), TEXT("WALK"), TEXT("CROUCH"), TEXT("JUMP"), TEXT("AIR"), TEXT("LAND"), TEXT("RUN"),
		TEXT("GUARD"), TEXT("ATTACK"), TEXT("GUARD HIT"), TEXT("HIT"), TEXT("FALL"), TEXT("DOWN"), TEXT("GET UP"),
		TEXT("WIN"), TEXT("LOSE"), TEXT("DAZED"), TEXT("THROWN"), TEXT("CHARGE"), TEXT("CINEMATIC")
	};
	return State >= 0 && State < static_cast<int32>(UE_ARRAY_COUNT(Names)) ? FString(Names[State]) : FString::Printf(TEXT("STATE %d"), State);
}
