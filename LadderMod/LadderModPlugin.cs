using BepInEx;
using BepInEx.Configuration;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using LadderMod.Stats;
using MiraAPI;
using MiraAPI.PluginLoading;
using MiraAPI.Translation;
using Reactor;
using Reactor.Networking;
using Reactor.Networking.Attributes;

namespace LadderMod;

[BepInAutoPlugin("laddermod", "LadderMod")]
[BepInProcess("Among Us.exe")]
[BepInDependency(ReactorPlugin.Id)]
[BepInDependency(MiraApiPlugin.Id)]
[ReactorModFlags(ModFlags.RequireOnAllClients)]
public partial class LadderModPlugin : BasePlugin, IMiraPlugin
{
    public LadderModPlugin()
    {
        MiraLocaleManager.Register(Id, typeof(LadderModPlugin).Assembly);
    }

    public Harmony Harmony { get; } = new(Id);

    public string OptionsTitleText => "Ladder Mod";

    public bool ForceRegisterEvents => false;

    public ConfigFile GetConfigFile() => Config;

    public override void Load()
    {
        StatsConfig.Bind(Config);
        Harmony.PatchAll();
        Log.LogInfo($"LadderMod {Version} chargé.");
    }
}
