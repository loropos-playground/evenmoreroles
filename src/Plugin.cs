using System;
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
    public const string Version = "0.8.4";

    internal static ManualLogSource Logger { get; private set; } = null!;

    public override void Load()
    {
        Logger = Log;
        Settings.GameSettings.Bind(Config);
        Stats.LadderConfig.Bind(Config);

        // Une classe à la fois : si l'une échoue, le reste du mod fonctionne et le journal dit laquelle.
        var harmony = new Harmony(Id);
        var failures = 0;
        foreach (var type in AccessTools.GetTypesFromAssembly(typeof(Plugin).Assembly))
        {
            try
            {
                harmony.CreateClassProcessor(type).Patch();
            }
            catch (Exception e)
            {
                failures++;
                Logger.LogError($"{type.Name} n'a pas pu être activé : {e}");
            }
        }

        AddComponent<Features.DeadZoomCamera>();
        Logger.LogInfo($"{Name} {Version} chargé, {failures} élément(s) en échec");
    }
}
