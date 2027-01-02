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
    public static readonly Setting Ranked = Setting.Toggle("Ranked", $"Ranked ({RankedMode.MinPlayers} à {RankedMode.MaxPlayers} joueurs, ou mode test)");
    public static readonly Setting NeutralCount = Setting.Count("NombreNeutres", "Nombre de Neutres", 2f, 1f, 3f);
    public static readonly Setting LiveVotes = Setting.Toggle("VotesEnTempsReel", "Votes en temps réel");
    public static readonly Setting HideDeadPets = Setting.Toggle("CacherPetDesMorts", "Cacher le pet des morts");
    public static readonly Setting PetForAll = Setting.Toggle("PetPourTous", "Ajouter un pet à tous les joueurs de la partie");
    public static readonly Setting PolusReactor = Setting.Seconds("ReacteursPolus", "Réacteurs Polus", 60f, 15f, 120f, 0.5f);
    public static readonly Setting Shield = Setting.Toggle("BouclierAntiT1", "Bouclier anti T1");
    public static readonly Setting ShieldDuration = Setting.Seconds("DureeBouclier", "Durée du bouclier", 30f, 1f, 300f, 1f);
    public static readonly Setting MixCommonTasks = Setting.Toggle("CommunesNonCommunes", "Communes en non communes");
    public static readonly Setting ShuffleWires = Setting.Toggle("FilsAleatoires", "Fils en ordre aléatoire");
    public static readonly Setting SharedScan = Setting.Toggle("ScannerAPlusieurs", "Scanner à plusieurs");
    public static readonly Setting TaskCommand = Setting.Toggle("TaskActif", "/task actif", true);
    public static readonly Setting TestMode = Setting.Toggle("ModeTest", "Mode test (1 à 3 joueurs, ou essai Ranked)");

    /// <summary>Réglages de l'onglet « Paramètres de jeu ». Ceux des rôles sont dans « Réglages des rôles ».</summary>
    public static readonly Setting[] General =
    {
        Ranked, NeutralCount, LiveVotes, PetForAll, HideDeadPets, PolusReactor, Shield, ShieldDuration, MixCommonTasks, ShuffleWires, SharedScan, TaskCommand, TestMode
    };

    /// <summary>Réglages utilisés en partie, envoyés aux joueurs qui ont le mod. Les plus récents à la fin : une ancienne version les lit dans l'ordre.</summary>
    public static readonly Setting[] All = General.Where(setting => setting != NeutralCount).Concat(CustomRoles.All.SelectMany(role => role.Settings))
        .Concat(AddOns.All.SelectMany(addOn => addOn.Settings)).Concat(JudgePower.Options).Append(NeutralCount).ToArray();

    /// <summary>Tous les réglages du menu, avec ceux des rôles pas encore codés : ils sont seulement enregistrés chez l'hôte.</summary>
    public static readonly Setting[] Saved = All.Concat(PlannedRole.All.SelectMany(role => role.Options)).ToArray();

    public static void Bind(ConfigFile config)
    {
        foreach (var setting in Saved) setting.Bind(config);
        RankedSettings.Bind(config);
    }

    public static void Send()
    {
        ModRpc.SendFromHost(ModRpc.Kind.Settings, writer =>
        {
            writer.Write((byte)All.Length);
            foreach (var setting in All) writer.Write(setting.Value);

            var shown = Loner.IsChosen ? Loner.ShownImpostors() : new();
            writer.Write((byte)shown.Count);
            foreach (var name in shown) writer.Write(name);
            writer.Write(RankedMode.Index);
        });
    }

    public static void Read(MessageReader reader)
    {
        // Une version différente du mod peut avoir plus ou moins de réglages : on lit ceux en commun.
        var count = reader.ReadByte();
        for (var i = 0; i < count; i++)
        {
            var value = reader.ReadSingle();
            if (i < All.Length) All[i].Receive(value);
        }

        var shown = new List<string>();
        if (reader.BytesRemaining > 0)
            for (var left = reader.ReadByte(); left > 0; left--) shown.Add(reader.ReadString());
        Loner.SetShownImpostors(shown);
        if (reader.BytesRemaining > 0) RankedMode.Receive(reader.ReadByte());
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
