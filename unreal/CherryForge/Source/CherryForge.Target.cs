using UnrealBuildTool;

public class CherryForgeTarget : TargetRules
{
	public CherryForgeTarget(TargetInfo Target) : base(Target)
	{
		Type = TargetType.Game;
		DefaultBuildSettings = BuildSettingsVersion.Latest;
		IncludeOrderVersion = EngineIncludeOrderVersion.Latest;
		ExtraModuleNames.Add("CherryForge");
	}
}
