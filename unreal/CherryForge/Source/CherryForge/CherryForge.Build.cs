using System.IO;
using UnrealBuildTool;

// The game module. The fight itself is CherryForgeNative.dll, built from the C# in src/CherryForge.Native by
// tools/publish-native.ps1 - this picks up its header from the repo and copies the DLL in next to the game.
public class CherryForge : ModuleRules
{
	public CherryForge(ReadOnlyTargetRules Target) : base(Target)
	{
		PCHUsage = PCHUsageMode.UseExplicitOrSharedPCHs;

		PublicDependencyModuleNames.AddRange(new[] { "Core", "CoreUObject", "Engine", "InputCore" });
		// finding each fighter's animations by folder
		PrivateDependencyModuleNames.Add("AssetRegistry");

		// unreal/CherryForge/Source/CherryForge -> the repo
		string repo = Path.GetFullPath(Path.Combine(ModuleDirectory, "..", "..", "..", ".."));
		// the header goes in as "include/cherryforge.h" - Windows doesn't care about case, so a plain
		// "cherryforge.h" finds this module's own CherryForge.h first
		PublicIncludePaths.Add(Path.Combine(repo, "src", "CherryForge.Native"));
		PublicDefinitions.Add("CF_REPO_ROOT=TEXT(\"" + repo.Replace("\\", "/") + "\")");

		string dll = Path.Combine(repo, "build", "native", "CherryForgeNative.dll");
		if (File.Exists(dll))
		{
			RuntimeDependencies.Add("$(BinaryOutputDir)/CherryForgeNative.dll", dll);
		}
		else
		{
			System.Console.WriteLine("CherryForge: build/native/CherryForgeNative.dll isn't there yet - run tools/publish-native.ps1");
		}
	}
}
