using BepInEx;
using BepInEx.Unity.IL2CPP;

[BepInPlugin(PluginGuid, PluginName, PluginVersion)]
public sealed class MobileKeyboardFixPlugin : BasePlugin
{
    public const string PluginGuid = "com.eouser.mobilekeyboardfix";
    public const string PluginName = "Mobile Keyboard Fix";
    public const string PluginVersion = "0.3.1-isolation";

    public override void Load()
    {
        Log.LogInfo("[MobileKeyboardFix] Minimal isolation build loaded. No Harmony patches, Unity input polling, Android device scans, reflection scans, or custom GUI are active.");
    }

    public override bool Unload()
    {
        Log.LogInfo("[MobileKeyboardFix] Minimal isolation build unloaded.");
        return true;
    }
}
