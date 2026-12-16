#include "CFFightDirector.h"
#include "CFFighter.h"
#include "CFFighterLook.h"
#include "CFNative.h"
#include "CherryForge.h"
#include "Camera/CameraComponent.h"
#include "Components/DirectionalLightComponent.h"
#include "Components/StaticMeshComponent.h"
#include "Engine/DirectionalLight.h"
#include "Engine/Light.h"
#include "Engine/StaticMesh.h"
#include "Engine/World.h"
#include "EngineUtils.h"
#include "GameFramework/PlayerController.h"
#include "InputCoreTypes.h"
#include "Materials/MaterialInstanceDynamic.h"
#include "UObject/ConstructorHelpers.h"

namespace
{
	// the fight always runs at 60 ticks a second
	constexpr double TickSeconds = 1.0 / 60.0;
	// if the game hitches, catch up at most this many ticks in one frame rather than fast-forwarding
	constexpr int32 MostTicksPerFrame = 4;
	constexpr int32 MostProjectiles = 16;
}

ACFFightDirector::ACFFightDirector()
{
	PrimaryActorTick.bCanEverTick = true;

	SetRootComponent(CreateDefaultSubobject<USceneComponent>(TEXT("Root")));

	Camera = CreateDefaultSubobject<UCameraComponent>(TEXT("Camera"));
	Camera->SetupAttachment(GetRootComponent());
	// it moves by itself in the world, wherever the director was dropped
	Camera->SetUsingAbsoluteLocation(true);
	Camera->SetUsingAbsoluteRotation(true);

	static ConstructorHelpers::FObjectFinder<UStaticMesh> Sphere(TEXT("/Engine/BasicShapes/Sphere.Sphere"));
	static ConstructorHelpers::FObjectFinder<UStaticMesh> Plane(TEXT("/Engine/BasicShapes/Plane.Plane"));
	SphereShape = Sphere.Object;
	PlaneShape = Plane.Object;
}

void ACFFightDirector::BeginPlay()
{
	Super::BeginPlay();

	Camera->SetFieldOfView(FieldOfView);
	if (bBuildPlaceholderStage)
	{
		BuildPlaceholderStage();
	}

	FActorSpawnParameters Spawn;
	Spawn.SpawnCollisionHandlingOverride = ESpawnActorCollisionHandlingMethod::AlwaysSpawn;
	P1 = GetWorld()->SpawnActor<ACFFighter>(ACFFighter::StaticClass(), FTransform::Identity, Spawn);
	P2 = GetWorld()->SpawnActor<ACFFighter>(ACFFighter::StaticClass(), FTransform::Identity, Spawn);
	P1->SetPlayer(1, P1Fighter);
	P2->SetPlayer(2, P2Fighter);
	P1->SetLook(FindLook(P1Fighter), this);
	P2->SetLook(FindLook(P2Fighter), this);
	P1->SetLabelVisible(bShowLabels);
	P2->SetLabelVisible(bShowLabels);

	if (StartFight())
	{
		ReadViews();
	}
	MoveCamera(0.f, true);

	if (APlayerController* Controller = LocalController())
	{
		Controller->SetInputMode(FInputModeGameOnly());
		Controller->SetViewTarget(this);
	}
}

void ACFFightDirector::EndPlay(const EEndPlayReason::Type Reason)
{
	StopFight();
	Super::EndPlay(Reason);
}

bool ACFFightDirector::StartFight()
{
	const FCFNative* Native = FCFNative::Get();
	if (Native == nullptr)
	{
		Fail(FCFNative::LoadError());
		return false;
	}

	const FString Content = ContentFolder.IsEmpty() ? FString(CF_REPO_ROOT) / TEXT("content") : ContentFolder;
	const FTCHARToUTF8 ContentPath(*Content);
	if (Native->OpenContent(reinterpret_cast<const char*>(ContentPath.Get())) == 0)
	{
		Fail(FString::Printf(TEXT("Couldn't open the content in %s: %s"), *Content, *Native->LastErrorText()));
		return false;
	}

	// the UTF-8 copies have to live until cf_create has read them
	const FTCHARToUTF8 P1Id(*P1Fighter);
	const FTCHARToUTF8 P2Id(*P2Fighter);
	const FTCHARToUTF8 ArenaId(*Arena);
	CfOptions Options = {};
	Options.p1 = reinterpret_cast<const char*>(P1Id.Get());
	Options.p2 = reinterpret_cast<const char*>(P2Id.Get());
	Options.arena = reinterpret_cast<const char*>(ArenaId.Get());
	Options.p1Cpu = P1Cpu;
	Options.p2Cpu = P2Cpu;
	Options.p1Simple = bP1Simple ? 1 : 0;
	Options.p2Simple = bP2Simple ? 1 : 0;
	Options.skipIntros = bSkipIntros ? 1 : 0;

	Fight = Native->Create(&Options);
	if (Fight == 0)
	{
		Fail(FString::Printf(TEXT("Couldn't start %s vs %s: %s"), *P1Fighter, *P2Fighter, *Native->LastErrorText()));
		return false;
	}

	Error.Reset();
	P1Names.Reset();
	P2Names.Reset();
	Unspent = 0.0;
	MatchOverFor = 0.f;
	UE_LOG(LogCherryForge, Log, TEXT("Fight %d: %s vs %s on %s"), Fight, *P1Fighter, *P2Fighter, *Arena);
	return true;
}

void ACFFightDirector::StopFight()
{
	if (Fight != 0)
	{
		if (const FCFNative* Native = FCFNative::Get())
		{
			Native->Destroy(Fight);
		}
		Fight = 0;
	}
}

void ACFFightDirector::Fail(const FString& Why)
{
	Error = Why;
	UE_LOG(LogCherryForge, Error, TEXT("%s"), *Why);
}

void ACFFightDirector::Tick(float DeltaSeconds)
{
	Super::Tick(DeltaSeconds);

	// anything that grabs the view (a pawn turning up, the controller resetting) gets it put back
	APlayerController* Controller = LocalController();
	if (Controller != nullptr && Controller->GetViewTarget() != this)
	{
		Controller->SetViewTarget(this);
	}

	CalloutAge += DeltaSeconds;
	if (Fight == 0)
	{
		return;
	}

	Unspent += FMath::Min(static_cast<double>(DeltaSeconds), 0.25);
	int32 Ticks = 0;
	while (Unspent >= TickSeconds && Ticks < MostTicksPerFrame)
	{
		Step();
		if (Fight == 0)
		{
			return;
		}
		Unspent -= TickSeconds;
		++Ticks;
	}
	if (Ticks == MostTicksPerFrame)
	{
		Unspent = 0.0;
	}

	ReadViews();
	ShowProjectiles();
	MoveCamera(DeltaSeconds, false);

	// a fresh match a few seconds after the last one's won
	if (Match.phase == CF_PHASE_MATCH_OVER)
	{
		MatchOverFor += DeltaSeconds;
		if (MatchOverFor >= RestartAfterSeconds)
		{
			StopFight();
			StartFight();
		}
	}
}

void ACFFightDirector::Step()
{
	const FCFNative* Native = FCFNative::Get();
	const APlayerController* Controller = LocalController();
	const uint16 P1Buttons = P1Cpu < 0 ? ReadPlayerOne(Controller) : static_cast<uint16>(0);
	const uint16 P2Buttons = P2Cpu < 0 ? ReadPlayerTwo(Controller) : static_cast<uint16>(0);

	if (Native->Tick(Fight, P1Buttons, P2Buttons) == 0)
	{
		Fail(FString::Printf(TEXT("The fight stopped: %s"), *Native->LastErrorText()));
		StopFight();
		return;
	}

	CfEvent Events[32];
	const int32 Count = Native->Events(Fight, Events, static_cast<int32>(UE_ARRAY_COUNT(Events)));
	for (int32 i = 0; i < Count; ++i)
	{
		React(Events[i]);
	}
}

void ACFFightDirector::ReadViews()
{
	const FCFNative* Native = FCFNative::Get();
	Native->Match(Fight, &Match);
	Native->Fighter(Fight, 1, &P1View);
	Native->Fighter(Fight, 2, &P2View);
	P1->Show(P1View, AnimationName(1, P1View.anim), Match.frame, ToWorld(P1View.x, P1View.y));
	P2->Show(P2View, AnimationName(2, P2View.anim), Match.frame, ToWorld(P2View.x, P2View.y));
}

void ACFFightDirector::React(const CfEvent& Event)
{
	auto Call = [this](const TCHAR* Text)
	{
		Callout = Text;
		CalloutAge = 0.f;
	};

	switch (Event.kind)
	{
	case CF_EVENT_HEAVY_HIT:
	case CF_EVENT_WALL_BOUNCE:
		Shake = FMath::Max(Shake, 0.8f);
		break;
	case CF_EVENT_FLOOR_IMPACT:
	case CF_EVENT_CINEMATIC_IMPACT:
		Shake = FMath::Max(Shake, 1.f);
		break;
	case CF_EVENT_KNOCK_OUT:
		Shake = 1.5f;
		Call(TEXT("K.O."));
		break;
	case CF_EVENT_COUNTER:
		Call(TEXT("COUNTER"));
		break;
	case CF_EVENT_STRIKE_WHILE_HOT:
		Call(TEXT("STRIKE WHILE HOT"));
		break;
	case CF_EVENT_OVERHEAT:
		Call(TEXT("OVERHEAT"));
		break;
	case CF_EVENT_THROW_ESCAPE:
		Call(TEXT("ESCAPE"));
		break;
	case CF_EVENT_ARMOUR:
		Call(TEXT("ARMOUR"));
		break;
	case CF_EVENT_PROJECTILE_CLASH:
		Shake = FMath::Max(Shake, 0.6f);
		Call(TEXT("CLASH"));
		break;
	case CF_EVENT_MELTDOWN_FINISH:
		Shake = 2.f;
		Call(TEXT("MELTDOWN"));
		break;
	default:
		break;
	}
}

void ACFFightDirector::ShowProjectiles()
{
	CfProjectileView Views[MostProjectiles];
	const int32 Count = FCFNative::Get()->Projectiles(Fight, Views, MostProjectiles);

	while (Blasts.Num() < Count)
	{
		UStaticMeshComponent* Blast = NewObject<UStaticMeshComponent>(this);
		Blast->SetMobility(EComponentMobility::Movable);
		Blast->SetStaticMesh(SphereShape);
		Blast->SetCollisionEnabled(ECollisionEnabled::NoCollision);
		Blast->SetCastShadow(false);
		Blast->SetupAttachment(GetRootComponent());
		Blast->SetUsingAbsoluteLocation(true);
		Blast->SetUsingAbsoluteScale(true);
		Blast->RegisterComponent();
		if (BlastPaint == nullptr && Blast->GetMaterial(0) != nullptr)
		{
			BlastPaint = UMaterialInstanceDynamic::Create(Blast->GetMaterial(0), this);
			BlastPaint->SetVectorParameterValue(TEXT("Color"), FLinearColor(1.f, 0.55f, 0.08f));
		}
		Blast->SetMaterial(0, BlastPaint);
		Blasts.Add(Blast);
	}

	for (int32 i = 0; i < Blasts.Num(); ++i)
	{
		UStaticMeshComponent* Blast = Blasts[i];
		Blast->SetVisibility(i < Count);
		if (i >= Count)
		{
			continue;
		}

		const CfProjectileView& View = Views[i];
		if (View.beam != 0)
		{
			// a beam stretches from where it was fired to its head
			const FVector From = ToWorld(View.startX, View.startY);
			const FVector To = ToWorld(View.x, View.y);
			Blast->SetWorldLocation((From + To) * 0.5f);
			Blast->SetWorldScale3D(FVector(0.45f, FMath::Max(FVector::Dist(From, To), 40.f) / 100.f, 0.45f));
		}
		else
		{
			Blast->SetWorldLocation(ToWorld(View.x, View.y));
			Blast->SetWorldScale3D(FVector(0.5f));
		}
	}
}

void ACFFightDirector::MoveCamera(float DeltaSeconds, bool bSnap)
{
	// wide enough for both fighters with room either side, and never closer than ClosestCamera
	const float Gap = FMath::Abs(P1View.x - P2View.x) * CentimetresPerUnit;
	const float Width = Gap + 380.f;
	const float Distance = FMath::Max(ClosestCamera, Width * 0.5f / FMath::Tan(FMath::DegreesToRadians(FieldOfView * 0.5f)));

	// follow the fight's own camera sideways, and rise a little with anyone in the air
	const float Across = Match.cameraX * CentimetresPerUnit;
	const float Highest = FMath::Max(-FMath::Min(P1View.y, P2View.y) * CentimetresPerUnit, 0.f);
	const float Lift = Highest * 0.4f;

	FVector Where(-Distance, Across, CameraHeight + Lift);
	const FVector LookAt(0.f, Across, 100.f + Lift);

	if (!bSnap)
	{
		Where = FMath::VInterpTo(Camera->GetComponentLocation(), Where, DeltaSeconds, 6.f);
	}
	FRotator Facing = (LookAt - Where).Rotation();

	// a short rattle on the big hits
	if (Shake > 0.f)
	{
		const float Strength = Shake * Shake;
		Where += FVector(0.f, FMath::FRandRange(-1.f, 1.f), FMath::FRandRange(-1.f, 1.f)) * 7.f * Strength;
		Facing.Roll = FMath::FRandRange(-0.4f, 0.4f) * Strength;
		Shake = FMath::Max(0.f, Shake - DeltaSeconds * 4.f);
	}

	Camera->SetWorldLocationAndRotation(Where, Facing);
}

void ACFFightDirector::BuildPlaceholderStage()
{
	// a big dark floor
	UStaticMeshComponent* Floor = NewObject<UStaticMeshComponent>(this, TEXT("PlaceholderFloor"));
	Floor->SetMobility(EComponentMobility::Movable);
	Floor->SetStaticMesh(PlaneShape);
	Floor->SetupAttachment(GetRootComponent());
	Floor->SetUsingAbsoluteLocation(true);
	Floor->SetUsingAbsoluteScale(true);
	Floor->SetWorldLocation(FVector(400.f, 0.f, 0.f));
	Floor->SetWorldScale3D(FVector(40.f, 60.f, 1.f));
	Floor->RegisterComponent();
	if (Floor->GetMaterial(0) != nullptr)
	{
		UMaterialInstanceDynamic* Paint = UMaterialInstanceDynamic::Create(Floor->GetMaterial(0), this);
		Paint->SetVectorParameterValue(TEXT("Color"), FLinearColor(0.05f, 0.045f, 0.04f));
		Floor->SetMaterial(0, Paint);
	}

	// light, unless the level brought its own
	if (TActorIterator<ALight>(GetWorld()))
	{
		return;
	}

	FActorSpawnParameters Spawn;
	Spawn.SpawnCollisionHandlingOverride = ESpawnActorCollisionHandlingMethod::AlwaysSpawn;

	// a warm key light from the front left, like forge-glow
	ADirectionalLight* Key = GetWorld()->SpawnActor<ADirectionalLight>(FVector::ZeroVector, FRotator(-35.f, 35.f, 0.f), Spawn);
	if (Key != nullptr)
	{
		UDirectionalLightComponent* Light = Cast<UDirectionalLightComponent>(Key->GetLightComponent());
		Light->SetMobility(EComponentMobility::Movable);
		Light->SetIntensity(6.f);
		Light->SetLightColor(FLinearColor(1.f, 0.82f, 0.65f));
	}

	// a cool fill from behind the camera so the shadow side isn't black
	ADirectionalLight* Fill = GetWorld()->SpawnActor<ADirectionalLight>(FVector::ZeroVector, FRotator(-15.f, -20.f, 0.f), Spawn);
	if (Fill != nullptr)
	{
		UDirectionalLightComponent* Light = Cast<UDirectionalLightComponent>(Fill->GetLightComponent());
		Light->SetMobility(EComponentMobility::Movable);
		Light->SetIntensity(1.5f);
		Light->SetLightColor(FLinearColor(0.55f, 0.65f, 1.f));
		Light->SetCastShadows(false);
	}
}

UCFFighterLook* ACFFightDirector::FindLook(const FString& Id) const
{
	if (const TObjectPtr<UCFFighterLook>* Picked = Looks.Find(Id); Picked != nullptr && *Picked != nullptr)
	{
		return *Picked;
	}
	// quietly - a fighter with no Look yet is just the stand-in
	const FString Path = FString::Printf(TEXT("/Game/Fighters/%s/Look.Look"), *Id);
	return LoadObject<UCFFighterLook>(nullptr, *Path, {}, LOAD_NoWarn | LOAD_Quiet);
}

FName ACFFightDirector::AnimationName(int32 Player, int32 Anim)
{
	TMap<int32, FName>& Names = Player == 1 ? P1Names : P2Names;
	if (const FName* Known = Names.Find(Anim))
	{
		return *Known;
	}
	const FName Found(*FCFNative::Get()->NameOfAnimation(Fight, Player, Anim));
	Names.Add(Anim, Found);
	return Found;
}

APlayerController* ACFFightDirector::LocalController() const
{
	return GetWorld() != nullptr ? GetWorld()->GetFirstPlayerController() : nullptr;
}

uint16 ACFFightDirector::ReadPlayerOne(const APlayerController* Controller) const
{
	if (Controller == nullptr)
	{
		return 0;
	}
	auto Down = [Controller](const FKey& Key) { return Controller->IsInputKeyDown(Key); };
	const float StickX = Controller->GetInputAnalogKeyState(EKeys::Gamepad_LeftX);
	const float StickY = Controller->GetInputAnalogKeyState(EKeys::Gamepad_LeftY);

	// keyboard: WASD to move, U I O punches, J K L kicks, Space start, H forge
	// pad: face buttons punch/kick like an arcade layout, shoulders the heavies, triggers forge
	int32 Buttons = 0;
	if (Down(EKeys::W) || Down(EKeys::Gamepad_DPad_Up) || StickY > 0.5f) Buttons |= CF_BUTTON_UP;
	if (Down(EKeys::S) || Down(EKeys::Gamepad_DPad_Down) || StickY < -0.5f) Buttons |= CF_BUTTON_DOWN;
	if (Down(EKeys::A) || Down(EKeys::Gamepad_DPad_Left) || StickX < -0.5f) Buttons |= CF_BUTTON_LEFT;
	if (Down(EKeys::D) || Down(EKeys::Gamepad_DPad_Right) || StickX > 0.5f) Buttons |= CF_BUTTON_RIGHT;
	if (Down(EKeys::U) || Down(EKeys::Gamepad_FaceButton_Left)) Buttons |= CF_BUTTON_X;
	if (Down(EKeys::I) || Down(EKeys::Gamepad_FaceButton_Top)) Buttons |= CF_BUTTON_Y;
	if (Down(EKeys::O) || Down(EKeys::Gamepad_RightShoulder)) Buttons |= CF_BUTTON_Z;
	if (Down(EKeys::J) || Down(EKeys::Gamepad_FaceButton_Bottom)) Buttons |= CF_BUTTON_A;
	if (Down(EKeys::K) || Down(EKeys::Gamepad_FaceButton_Right)) Buttons |= CF_BUTTON_B;
	if (Down(EKeys::L) || Down(EKeys::Gamepad_LeftShoulder)) Buttons |= CF_BUTTON_C;
	if (Down(EKeys::SpaceBar) || Down(EKeys::Gamepad_Special_Right)) Buttons |= CF_BUTTON_START;
	if (Down(EKeys::H) || Down(EKeys::Gamepad_RightTrigger) || Down(EKeys::Gamepad_LeftTrigger)) Buttons |= CF_BUTTON_FORGE;

	// left and right together cancel out
	if ((Buttons & CF_BUTTON_LEFT) && (Buttons & CF_BUTTON_RIGHT))
	{
		Buttons &= ~(CF_BUTTON_LEFT | CF_BUTTON_RIGHT);
	}
	return static_cast<uint16>(Buttons);
}

uint16 ACFFightDirector::ReadPlayerTwo(const APlayerController* Controller) const
{
	if (Controller == nullptr)
	{
		return 0;
	}
	auto Down = [Controller](const FKey& Key) { return Controller->IsInputKeyDown(Key); };

	// arrows to move, numpad 4 5 6 punches, 1 2 3 kicks, Enter start, numpad 0 forge
	int32 Buttons = 0;
	if (Down(EKeys::Up)) Buttons |= CF_BUTTON_UP;
	if (Down(EKeys::Down)) Buttons |= CF_BUTTON_DOWN;
	if (Down(EKeys::Left)) Buttons |= CF_BUTTON_LEFT;
	if (Down(EKeys::Right)) Buttons |= CF_BUTTON_RIGHT;
	if (Down(EKeys::NumPadFour)) Buttons |= CF_BUTTON_X;
	if (Down(EKeys::NumPadFive)) Buttons |= CF_BUTTON_Y;
	if (Down(EKeys::NumPadSix)) Buttons |= CF_BUTTON_Z;
	if (Down(EKeys::NumPadOne)) Buttons |= CF_BUTTON_A;
	if (Down(EKeys::NumPadTwo)) Buttons |= CF_BUTTON_B;
	if (Down(EKeys::NumPadThree)) Buttons |= CF_BUTTON_C;
	if (Down(EKeys::Enter)) Buttons |= CF_BUTTON_START;
	if (Down(EKeys::NumPadZero)) Buttons |= CF_BUTTON_FORGE;

	if ((Buttons & CF_BUTTON_LEFT) && (Buttons & CF_BUTTON_RIGHT))
	{
		Buttons &= ~(CF_BUTTON_LEFT | CF_BUTTON_RIGHT);
	}
	return static_cast<uint16>(Buttons);
}

FVector ACFFightDirector::ToWorld(float X, float Y) const
{
	// the fight's left-right runs along world Y (screen right, with the camera looking down +X);
	// its up is negative y, Unreal's is +Z
	return FVector(0.f, X * CentimetresPerUnit, -Y * CentimetresPerUnit);
}
