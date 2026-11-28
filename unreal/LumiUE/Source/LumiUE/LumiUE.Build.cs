using UnrealBuildTool;

public class LumiUE : ModuleRules
{
	public LumiUE(ReadOnlyTargetRules Target) : base(Target)
	{
		PCHUsage = PCHUsageMode.UseExplicitOrSharedPCHs;
		PublicDependencyModuleNames.AddRange(new string[] {
			"Core", "CoreUObject", "Engine", "InputCore", "EnhancedInput",
			"Json", "JsonUtilities", "AssetRegistry", "RenderCore", "RHI", "Slate", "SlateCore"
		});
	}
}
