#pragma once

#include "CoreMinimal.h"
#include "include/cherryforge.h"

// The fight library (CherryForgeNative.dll). Loaded once, the first time anything asks for it, and kept for
// the whole run - a .NET native library can't be unloaded and loaded again in the same process.
//
// Each member is one of the cf_ functions from cherryforge.h. Get() is null if the DLL couldn't be found
// or doesn't match the header; LoadError() says why.
struct CHERRYFORGE_API FCFNative
{
	decltype(&cf_api_version) ApiVersion = nullptr;
	decltype(&cf_open_content) OpenContent = nullptr;
	decltype(&cf_create) Create = nullptr;
	decltype(&cf_destroy) Destroy = nullptr;
	decltype(&cf_tick) Tick = nullptr;
	decltype(&cf_match) Match = nullptr;
	decltype(&cf_fighter) Fighter = nullptr;
	decltype(&cf_projectiles) Projectiles = nullptr;
	decltype(&cf_events) Events = nullptr;
	decltype(&cf_checksum) Checksum = nullptr;
	decltype(&cf_save) Save = nullptr;
	decltype(&cf_restore) Restore = nullptr;
	decltype(&cf_forget) Forget = nullptr;
	decltype(&cf_animation_name) AnimationName = nullptr;
	decltype(&cf_last_error) LastError = nullptr;

	static const FCFNative* Get();
	static const FString& LoadError();

	// why the last call into the library failed
	FString LastErrorText() const;

	// the fighter.json name of one of a player's animations ("stand", "jab"), empty if there's no such one
	FString NameOfAnimation(int32 Fight, int32 Player, int32 Anim) const;
};
