using UnrealBuildTool;

public class CherryForgeEditorTarget : TargetRules
{
	public CherryForgeEditorTarget(TargetInfo Target) : base(Target)
	{
		Type = TargetType.Editor;
		DefaultBuildSettings = BuildSettingsVersion.Latest;
		IncludeOrderVersion = EngineIncludeOrderVersion.Latest;
		ExtraModuleNames.Add("CherryForge");
	}
}
