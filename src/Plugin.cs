using BepInEx;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;

namespace EvenMoreRoles;

[BepInPlugin(Id, Name, Version)]
[BepInProcess("Among Us.exe")]
public sealed class Plugin : BasePlugin
{
    public const string Id = "fr.evenmoreroles.mod";
    public const string Name = "Even More Roles";
    public const string Version = "0.2.1";

    internal static ManualLogSource Logger { get; private set; } = null!;

    public override void Load()
    {
        Logger = Log;
        Settings.GameSettings.Bind(Config);
        new Harmony(Id).PatchAll();
        Logger.LogInfo($"{Name} {Version} chargé");
    }
}
