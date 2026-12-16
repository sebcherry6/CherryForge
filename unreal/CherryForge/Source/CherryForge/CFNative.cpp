#include "CFNative.h"
#include "CherryForge.h"
#include "HAL/PlatformProcess.h"
#include "Misc/Paths.h"

namespace
{
	FString GLoadError;

	// next to the game first (the build copies it into Binaries/Win64), then straight from the repo's build
	// folder, so it works whether or not the project's been rebuilt since the DLL was
	FString FindDll()
	{
		const FString NextToGame = FPaths::Combine(FPaths::ProjectDir(), TEXT("Binaries"), TEXT("Win64"), TEXT("CherryForgeNative.dll"));
		if (FPaths::FileExists(NextToGame))
		{
			return NextToGame;
		}
		return FPaths::Combine(FString(CF_REPO_ROOT), TEXT("build"), TEXT("native"), TEXT("CherryForgeNative.dll"));
	}

	template <typename T>
	bool BindExport(void* Dll, const TCHAR* Name, T& Function)
	{
		Function = reinterpret_cast<T>(FPlatformProcess::GetDllExport(Dll, Name));
		if (Function == nullptr)
		{
			GLoadError = FString::Printf(TEXT("CherryForgeNative.dll has no %s - rebuild it with tools/publish-native.ps1"), Name);
		}
		return Function != nullptr;
	}

	FCFNative* LoadOnce()
	{
		const FString Path = FindDll();
		void* Dll = FPlatformProcess::GetDllHandle(*Path);
		if (Dll == nullptr)
		{
			GLoadError = FString::Printf(TEXT("Couldn't load %s - run tools/publish-native.ps1"), *Path);
			return nullptr;
		}

		static FCFNative Native;
		const bool bAll =
			BindExport(Dll, TEXT("cf_api_version"), Native.ApiVersion) &&
			BindExport(Dll, TEXT("cf_open_content"), Native.OpenContent) &&
			BindExport(Dll, TEXT("cf_create"), Native.Create) &&
			BindExport(Dll, TEXT("cf_destroy"), Native.Destroy) &&
			BindExport(Dll, TEXT("cf_tick"), Native.Tick) &&
			BindExport(Dll, TEXT("cf_match"), Native.Match) &&
			BindExport(Dll, TEXT("cf_fighter"), Native.Fighter) &&
			BindExport(Dll, TEXT("cf_projectiles"), Native.Projectiles) &&
			BindExport(Dll, TEXT("cf_events"), Native.Events) &&
			BindExport(Dll, TEXT("cf_checksum"), Native.Checksum) &&
			BindExport(Dll, TEXT("cf_save"), Native.Save) &&
			BindExport(Dll, TEXT("cf_restore"), Native.Restore) &&
			BindExport(Dll, TEXT("cf_forget"), Native.Forget) &&
			BindExport(Dll, TEXT("cf_animation_name"), Native.AnimationName) &&
			BindExport(Dll, TEXT("cf_last_error"), Native.LastError);
		if (!bAll)
		{
			return nullptr;
		}

		// the DLL and this header have to agree on every struct, or the views come back as rubbish
		if (Native.ApiVersion() != CF_API_VERSION)
		{
			GLoadError = FString::Printf(TEXT("CherryForgeNative.dll is API version %d but the game expects %d - rebuild one of them"),
				Native.ApiVersion(), CF_API_VERSION);
			return nullptr;
		}

		UE_LOG(LogCherryForge, Log, TEXT("Loaded the fight library from %s"), *Path);
		return &Native;
	}
}

const FCFNative* FCFNative::Get()
{
	static FCFNative* Loaded = LoadOnce();
	return Loaded;
}

const FString& FCFNative::LoadError()
{
	return GLoadError;
}

FString FCFNative::LastErrorText() const
{
	ANSICHAR Buffer[512] = {};
	LastError(Buffer, static_cast<int32>(UE_ARRAY_COUNT(Buffer)));
	const FUTF8ToTCHAR Text(Buffer);
	return FString::ConstructFromPtrSize(Text.Get(), Text.Length());
}

FString FCFNative::NameOfAnimation(int32 Fight, int32 Player, int32 Anim) const
{
	ANSICHAR Buffer[128] = {};
	if (AnimationName(Fight, Player, Anim, Buffer, static_cast<int32>(UE_ARRAY_COUNT(Buffer))) <= 0)
	{
		return FString();
	}
	const FUTF8ToTCHAR Text(Buffer);
	return FString::ConstructFromPtrSize(Text.Get(), Text.Length());
}
