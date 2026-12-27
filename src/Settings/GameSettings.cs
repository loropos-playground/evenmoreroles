using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using EvenMoreRoles.Roles;
using HarmonyLib;
using Hazel;

namespace EvenMoreRoles.Settings;

/// <summary>Liste des réglages ajoutés par le mod, et leur envoi aux joueurs qui ont aussi le mod.</summary>
[HarmonyPatch]
internal static class GameSettings
{
    public static readonly Setting LiveVotes = Setting.Toggle("VotesEnTempsReel", "Votes en temps réel");
    public static readonly Setting HideDeadPets = Setting.Toggle("CacherPetDesMorts", "Cacher le pet des morts");
    public static readonly Setting PolusReactor = Setting.Seconds("ReacteursPolus", "Réacteurs Polus", 60f, 15f, 120f, 0.5f);
    public static readonly Setting Shield = Setting.Toggle("BouclierAntiT1", "Bouclier anti T1");
    public static readonly Setting ShieldDuration = Setting.Seconds("DureeBouclier", "Durée du bouclier", 30f, 1f, 300f, 1f);
    public static readonly Setting MixCommonTasks = Setting.Toggle("CommunesNonCommunes", "Communes en non communes");
    public static readonly Setting ShuffleWires = Setting.Toggle("FilsAleatoires", "Fils en ordre aléatoire");
    public static readonly Setting SharedScan = Setting.Toggle("ScannerAPlusieurs", "Scanner à plusieurs");
    public static readonly Setting TestMode = Setting.Toggle("ModeTest", "Mode test (seul)");

    /// <summary>Les catégories du menu du lobby, dans l'ordre : le mod, puis une par rôle.</summary>
    public static readonly (string Title, IReadOnlyList<Setting> Settings)[] Sections =
        new (string, IReadOnlyList<Setting>)[]
        {
            ("Even More Roles", new[]
            {
                LiveVotes, HideDeadPets, PolusReactor, Shield, ShieldDuration, MixCommonTasks, ShuffleWires, SharedScan, TestMode
            })
        }.Concat(CustomRoles.All.Select(role => (role.Name, (IReadOnlyList<Setting>)role.Settings))).ToArray();

    public static readonly Setting[] All = Sections.SelectMany(section => section.Settings).ToArray();

    public static void Bind(ConfigFile config)
    {
        foreach (var setting in All) setting.Bind(config);
    }

    public static void Send()
    {
        ModRpc.SendFromHost(ModRpc.Kind.Settings, writer =>
        {
            writer.Write((byte)All.Length);
            foreach (var setting in All) writer.Write(setting.Value);
        });
    }

    public static void Read(MessageReader reader)
    {
        // Une version différente du mod peut avoir plus ou moins de réglages : on lit ceux en commun.
        var count = reader.ReadByte();
        for (var i = 0; i < count && i < All.Length; i++) All[i].Receive(reader.ReadSingle());
    }

    [HarmonyPostfix, HarmonyPatch(typeof(AmongUsClient), nameof(AmongUsClient.OnGameJoined))]
    private static void OnGameJoined()
    {
        foreach (var setting in All) setting.ForgetReceived();
    }

    // Le nouveau venu doit d'abord avoir créé le personnage de l'hôte, sinon le message se perd.
    [HarmonyPostfix, HarmonyPatch(typeof(AmongUsClient), nameof(AmongUsClient.OnPlayerJoined))]
    private static void OnPlayerJoined() => Later.Run(3f, Send);

    [HarmonyPostfix, HarmonyPatch(typeof(GameStartManager), nameof(GameStartManager.ReallyBegin))]
    private static void OnCountdown() => Send();
}
