#include "CFFighterLook.h"
#include "Animation/AnimSequence.h"
#include "Misc/PackageName.h"
#include "UObject/Package.h"

UCFFighterLook::UCFFighterLook()
{
	// a missing animation shows the closest one there is. Chains are fine (hit-high-hard -> hit-high-medium ->
	// hit-high-light), so the first few animations made cover everything.
	struct FClosest { const TCHAR* Name; const TCHAR* Instead; };
	const FClosest Closest[] = {
		{ TEXT("turn"), TEXT("stand") },
		{ TEXT("crouch-turn"), TEXT("crouch") },
		{ TEXT("stand-to-crouch"), TEXT("crouch") },
		{ TEXT("crouch-to-stand"), TEXT("stand") },
		{ TEXT("walk-back"), TEXT("walk-forward") },
		{ TEXT("run"), TEXT("walk-forward") },
		{ TEXT("hop-back"), TEXT("jump-back") },
		{ TEXT("jump-start"), TEXT("crouch") },
		{ TEXT("jump-forward"), TEXT("jump-up") },
		{ TEXT("jump-back"), TEXT("jump-up") },
		{ TEXT("land"), TEXT("crouch") },
		{ TEXT("guard-crouch"), TEXT("guard-stand") },
		{ TEXT("guard-air"), TEXT("guard-stand") },
		{ TEXT("guard-hit-stand"), TEXT("guard-stand") },
		{ TEXT("guard-hit-crouch"), TEXT("guard-crouch") },
		{ TEXT("guard-hit-air"), TEXT("guard-air") },
		{ TEXT("hit-high-medium"), TEXT("hit-high-light") },
		{ TEXT("hit-high-hard"), TEXT("hit-high-medium") },
		{ TEXT("hit-low-light"), TEXT("hit-high-light") },
		{ TEXT("hit-low-medium"), TEXT("hit-low-light") },
		{ TEXT("hit-low-hard"), TEXT("hit-high-hard") },
		{ TEXT("hit-crouch-light"), TEXT("hit-high-light") },
		{ TEXT("hit-crouch-medium"), TEXT("hit-crouch-light") },
		{ TEXT("hit-crouch-hard"), TEXT("hit-crouch-medium") },
		{ TEXT("fall"), TEXT("hit-high-hard") },
		{ TEXT("bounce"), TEXT("fall") },
		{ TEXT("lie-down"), TEXT("fall") },
		{ TEXT("get-up"), TEXT("stand") },
		{ TEXT("dazed"), TEXT("hit-high-light") },
		{ TEXT("thrown"), TEXT("hit-high-hard") },
		{ TEXT("intro"), TEXT("taunt") },
		{ TEXT("taunt"), TEXT("win") },
		{ TEXT("win"), TEXT("stand") },
		{ TEXT("lose-time-over"), TEXT("stand") },
		{ TEXT("charge"), TEXT("stand") },
		{ TEXT("crouch-punch"), TEXT("punch") },
		{ TEXT("crouch-kick"), TEXT("kick") },
		{ TEXT("air-punch"), TEXT("punch") },
		{ TEXT("air-kick"), TEXT("kick") },
		{ TEXT("throw"), TEXT("punch") },
		{ TEXT("special"), TEXT("punch") },
		{ TEXT("kick"), TEXT("punch") },
	};
	for (const FClosest& Pair : Closest)
	{
		Substitutes.Add(FName(Pair.Name), FName(Pair.Instead));
	}

	// loops that look wrong sped up or slowed down to a 2D animation's length
	const TCHAR* Loops[] = {
		TEXT("stand"), TEXT("crouch"), TEXT("walk-forward"), TEXT("walk-back"), TEXT("run"),
		TEXT("guard-stand"), TEXT("guard-crouch"), TEXT("guard-air"),
		TEXT("jump-up"), TEXT("jump-forward"), TEXT("jump-back"),
		TEXT("dazed"), TEXT("charge"), TEXT("win"), TEXT("lie-down")
	};
	for (const TCHAR* Loop : Loops)
	{
		OwnSpeed.Add(FName(Loop));
	}
}

FString UCFFighterLook::AnimationPath() const
{
	FString Path = AnimationFolder.Path;
	if (Path.IsEmpty())
	{
		// the Animations folder beside this asset
		Path = FPackageName::GetLongPackagePath(GetPackage()->GetName()) / TEXT("Animations");
	}
	Path.RemoveFromEnd(TEXT("/"));
	return Path;
}

FName UCFFighterLook::GeneralName(int32 Move)
{
	// the fight numbers its normal moves the way MUGEN does: x/y/z punches then a/b/c kicks, standing in the
	// 200s, crouching in the 400s, in the air in the 600s. Throws are 800s. Specials and supers are 1000-4999
	// or numbered from 20000 when a fighter loads; 5000s are getting hit, which isn't a move.
	if (Move >= 200 && Move < 230) return TEXT("punch");
	if (Move >= 230 && Move < 260) return TEXT("kick");
	if (Move >= 400 && Move < 430) return TEXT("crouch-punch");
	if (Move >= 430 && Move < 460) return TEXT("crouch-kick");
	if (Move >= 600 && Move < 630) return TEXT("air-punch");
	if (Move >= 630 && Move < 660) return TEXT("air-kick");
	if (Move >= 800 && Move < 820) return TEXT("throw");
	if ((Move >= 1000 && Move < 5000) || Move >= 20000) return TEXT("special");
	return NAME_None;
}
