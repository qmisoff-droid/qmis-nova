namespace NovaOS.Presentation;

public enum SettingGroup { All, Performance, Gaming, Privacy, Appearance, Startup, Cleanup, Power }

public static class SettingGroups
{
    public static SettingGroup For(string key)=>key switch
    {
        "DragContents" or "MenuMotion" or "ComboMotion" or "TooltipMotion"=>SettingGroup.Performance,
        "GameMode"=>SettingGroup.Gaming,
        "HideComputer"=>SettingGroup.Privacy,
        "NovaStartup"=>SettingGroup.Startup,
        "ShowExtensions" or "ShowHidden" or "Transparency" or "TaskbarAnimations"=>SettingGroup.Appearance,
        "PowerPlan"=>SettingGroup.Power,
        _=>throw new ArgumentOutOfRangeException(nameof(key))
    };
    public static bool InProfile(string key)=>For(key) is SettingGroup.Performance or SettingGroup.Appearance or SettingGroup.Gaming;
}
