using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using AmongUs.GameOptions;
using BepInEx.Configuration;
using EvenMoreRoles.Roles;
using HarmonyLib;
using UnityEngine;

namespace EvenMoreRoles.Settings;

/// <summary>
/// Réglages imposés en Ranked, les mêmes à chaque partie. Ceux du mod remplacent la valeur de l'hôte sans l'effacer (<see cref="Setting.Value"/>).
/// Ceux du jeu sont vraiment changés, pour que les joueurs sans le mod les reçoivent : l'hôte retrouve les siens quand il décoche Ranked.
/// </summary>
[HarmonyPatch]
internal static class RankedSettings
{
    private const float JudgeTasks = 50f; // En pourcentage.
    private const byte Polus = 2;
    private const float Yes = 1f;
    private const float No = 0f;

    /// <summary>Réglages du jeu, par nom d'option.</summary>
    private static readonly Dictionary<object, float> Game = new()
    {
        [ByteOptionNames.MapId] = Polus,
        [Int32OptionNames.NumImpostors] = 2f,
        [FloatOptionNames.KillCooldown] = 21f,
        [Int32OptionNames.KillDistance] = 0f, // Courte.
        [FloatOptionNames.ImpostorLightMod] = 1.5f,
        [FloatOptionNames.PlayerSpeedMod] = 1f,
        [FloatOptionNames.CrewLightMod] = 0.4f,
        [Int32OptionNames.NumEmergencyMeetings] = 1f,
        [Int32OptionNames.EmergencyCooldown] = 17f,
        [Int32OptionNames.DiscussionTime] = 0f,
        [Int32OptionNames.VotingTime] = 180f,
        [BoolOptionNames.AnonymousVotes] = Yes,
        [BoolOptionNames.ConfirmImpostor] = No,
        [Int32OptionNames.TaskBarMode] = 1f, // Pendant les réunions.
        [BoolOptionNames.VisualTasks] = No,
        [Int32OptionNames.NumCommonTasks] = 0f,
        [Int32OptionNames.NumLongTasks] = 2f,
        [Int32OptionNames.NumShortTasks] = 8f,
        [FloatOptionNames.JudgeTaskRequirementPercentage] = JudgeTasks
    };

    /// <summary>Réglages du mod, par clé. Zéro veut dire « illimité » ou « à chaque réunion » pour ceux qui affichent ∞.</summary>
    private static readonly Dictionary<string, float> Mod = new()
    {
        ["VotesEnTempsReel"] = Yes,
        ["CacherPetDesMorts"] = Yes,
        ["PetPourTous"] = No, // Aucun rôle jouable n'a besoin d'un pet.
        ["ReacteursPolus"] = 30f,
        ["BouclierAntiT1"] = Yes,
        ["DureeBouclier"] = 60f,
        ["CommunesNonCommunes"] = Yes,
        ["FilsAleatoires"] = Yes,
        ["ScannerAPlusieurs"] = Yes,
        ["TaskActif"] = Yes,

        ["camouflager.duree-camouflage"] = 15f,
        ["camouflager.cooldown-camouflage"] = 30f,
        ["camouflager.pseudos-caches-pendant-camouflage"] = Yes,
        ["bounty-hunter.temps-nouvelle-cible"] = 25f,
        ["bounty-hunter.kill-cooldown-tue-cible"] = 8.5f,
        ["bounty-hunter.kill-cooldown-tue-autre-joueur"] = 32.5f,
        ["bounty-hunter.fleche-vers-cible"] = Yes,
        ["consigliere.per-game"] = 2f,
        ["consigliere.per-meeting"] = 1f,
        ["deathtask.temps-finir-tache"] = 40f,
        ["deathtask.cooldown-pouvoir"] = 25f,
        ["deathtask.delay-min"] = 2f,
        ["deathtask.delay-max"] = 10f,
        ["deathtask.distance"] = 3f,
        ["inhibitor.kill-cooldown"] = 12.5f,
        ["inhibitor.temps-tuer-reparation"] = 5f,
        ["inhibitor.kill-cooldown-descend-aussi-hors"] = Yes,
        ["evil-guesser.tentatives-reunion"] = 1f,
        ["evil-guesser.tentatives-partie"] = 3f,
        ["mercenary.kill-cooldown"] = 17.5f,
        ["mercenary.temps-retuer"] = 45f,
        ["penguin.temps-mort-victime"] = 6f,
        ["witch.marques-round"] = 2f,
        ["witch.cooldown-marque"] = 17.5f,
        ["witch.joueurs-marques-visibles-tous-reunion"] = Yes,
        ["witch.marques-annulees-si-meurt-sans"] = Yes,
        ["vampire.temps-mort"] = 4f,
        ["vampire.cooldown-morsure"] = 22.5f,

        ["jester.peut-signaler-corps"] = Yes,
        ["jester.peut-utiliser-bouton-urgence"] = Yes,
        ["jester.crewmate-at"] = 4f,
        ["jester.taches-recues-quand-devient-coequipier"] = 5f,
        ["hitman.crewmate-at"] = 4f,
        ["hitman.taches-recues-quand-devient-coequipier"] = 5f,
        ["arsonist.duree-huiler-joueur"] = 2.5f,
        ["arsonist.cooldown-huilage"] = 10f,
        ["arsonist.distance"] = 1f,
        ["taskito.taches-plus-celles-coequipiers"] = 5f,
        ["taskito.dont-taches-longues"] = 0f,
        ["cupid.temps-immobile-choisir-amoureux"] = 3f,
        ["cupid.attente-debut-manche"] = 10f,
        ["cupid.attente-entre-deux-choix"] = 3f,
        ["cupid.distance"] = 1f,
        ["cupid.crewmate-at"] = 5f,
        ["cupid.taches-recues-devient-coequipier"] = 5f,
        ["cupid.couple-hasard-avec-cupidon"] = 30f,
        ["cupid.couple-hasard-partie-sans-cupidon"] = 20f, // 50 % en amicale.

        ["snitch.tasks-left"] = 1f,
        ["snitch.fleches-aussi-vers-neutres"] = No,
        ["doctor.decalage-maximum-temps-affiche"] = 3f,
        ["nice-guesser.tentatives-reunion"] = 1f,
        ["nice-guesser.tentatives-partie"] = 3f,
        ["nice-guesser.peut-deviner-role-coequipier"] = No,
        ["hacker.readings"] = 0f,
        ["hacker.bloque-pendant-sabotage-communications"] = Yes,
        ["journalist.duos-notes-manche-maximum"] = 3f,
        ["journalist.duos-reveles-reunion"] = 3f,
        ["journalist.distance"] = 3f,
        ["journalist.attente-debut-partie"] = 10f,
        ["judge.jugements-partie"] = 1f,
        ["judge.neutre-compte-comme-coupable"] = Yes,
        ["judge.role-accuse-revele-tous"] = No,
        ["mayor.taches-finir-debloquer-vote-double"] = 4f,
        ["mayor.voix-vote"] = 2f,
        ["sniffeur.distance"] = 3f,
        ["sniffeur.dire-aussi-combien-imposteurs-croises"] = No,
        ["sniffeur.pause-sans-detection-debut-chaque"] = 15f,
        ["tosseur.comparisons"] = 2f,
        ["tosseur.tasks"] = 4f,
        ["tracker.personnes-suivies-partie"] = 1f,
        ["tracker.delai-entre-deux-mises-jour"] = 3f,
        ["voyante.visions-partie-reunion"] = 2f,
        ["voyante.tasks"] = 4f,
        ["voyante.chance-etre-bavarde-tiree-chaque"] = 30f,

        ["bait.delai-min"] = 1f,
        ["bait.delai-max"] = 5f,
        ["bait.tueur-prevenu-kill"] = No,
        ["tiebreaker.egalite-tranchee-annoncee-tous"] = No,
        ["tiebreaker.doit-vote-joueur-egalite"] = Yes,
        ["tiebreaker.autoriser-imposteurs"] = No
    };

    private static readonly HashSet<object> Refused = new();
    private static ConfigEntry<string>? _hostValues; // Dans la configuration : un jeu fermé en Ranked ne fait pas perdre les réglages de l'hôte.

    public static void Bind(ConfigFile config)
    {
        _hostValues = config.Bind("Ranked", "ReglagesDeLHote", "", "Réglages du jeu à remettre quand Ranked est décoché. Rempli par le mod.");
        foreach (var (key, value) in Mod)
        {
            if (Array.Find(GameSettings.All, setting => setting.Key == key) is { } setting) setting.Impose(value);
            else Plugin.Logger.LogError($"Ranked : réglage inconnu « {key} »");
        }
    }

    // ---------------------------------------------------------------- réglages du jeu

    /// <summary>Met les réglages du jeu à leur valeur Ranked, si l'un d'eux en a une autre.</summary>
    public static void Apply()
    {
        var options = GameOptionsManager.Instance.CurrentGameOptions;
        if (RankedMode.Current == null || options.GameMode != GameModes.Normal) return;
        if (_hostValues is { Value: "" }) _hostValues.Value = string.Join(";", Game.Keys.Select(option => $"{NameOf(option)}={Read(options, option).ToString(CultureInfo.InvariantCulture)}"));

        var changed = new List<string>();
        foreach (var option in Game.Keys.Where(option => !Refused.Contains(option)))
        {
            var value = ValueOf(option);
            if (Mathf.Approximately(Read(options, option), value)) continue;
            Write(options, option, value);
            if (Mathf.Abs(Read(options, option) - value) < 0.01f)
            {
                changed.Add($"{option} {value.ToString(CultureInfo.InvariantCulture)}");
                continue;
            }

            // Sans cela, le lobby serait renvoyé à tous deux fois par seconde.
            Refused.Add(option);
            Plugin.Logger.LogError($"Ranked : le jeu garde {option} à {Read(options, option)} au lieu de {value}");
        }

        if (changed.Count == 0) return;
        Plugin.Logger.LogInfo($"Ranked : réglages du jeu imposés ({string.Join(", ", changed)})");
        Sync();
    }

    /// <summary>Rend à l'hôte ses réglages du jeu.</summary>
    public static void Restore()
    {
        Refused.Clear();
        if (_hostValues == null) return;
        if (_hostValues.Value != "" && GameOptionsManager.Instance.CurrentGameOptions is { GameMode: GameModes.Normal } options)
        {
            Write(options, _hostValues.Value);
            // Ceux que le jeu garde pour les prochains lobbies.
            if (GameOptionsManager.Instance.GameHostOptions is { GameMode: GameModes.Normal } saved)
            {
                Write(saved, _hostValues.Value);
                GameOptionsManager.Instance.SaveNormalHostOptions();
            }

            _hostValues.Value = "";
            Plugin.Logger.LogInfo("Ranked : l'hôte retrouve ses réglages du jeu");
            Sync();
        }
        else SettingsMenu.Refresh(); // Ceux du mod.
    }

    private static void Write(IGameOptions options, string values)
    {
        foreach (var pair in values.Split(';').Select(text => text.Split('=')))
            if (pair.Length == 2 && Game.Keys.FirstOrDefault(option => NameOf(option) == pair[0]) is { } option
                && float.TryParse(pair[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var value) && !float.IsNaN(value)) Write(options, option, value);
    }

    private static void Sync()
    {
        if (GameManager.Instance != null && GameManager.Instance.LogicOptions != null) GameManager.Instance.LogicOptions.SyncOptions();
        SettingsMenu.Refresh();
    }

    private static string NameOf(object option) => $"{option.GetType().Name}.{option}";

    private static float ValueOf(object option) => option is FloatOptionNames.JudgeTaskRequirementPercentage && !IsJudgeInPercent() ? JudgeTasks / 100f : Game[option];

    // Selon la version, le jeu compte de 0 à 100 ou de 0 à 1 : son menu le dit.
    private static bool IsJudgeInPercent()
    {
        foreach (var role in VanillaRoles.KeptRoles())
            foreach (var data in role.AllGameSettings)
                if (data != null && data.TryCast<FloatGameSetting>() is { OptionName: FloatOptionNames.JudgeTaskRequirementPercentage } setting) return setting.ValidRange.max > 1f;
        return true;
    }

    private static float Read(IGameOptions options, object option) => option switch
    {
        FloatOptionNames name => options.TryGetFloat(name, out var value) ? value : float.NaN,
        Int32OptionNames name => options.GetInt(name),
        BoolOptionNames name => options.GetBool(name) ? Yes : No,
        ByteOptionNames name => options.GetByte(name),
        _ => 0f
    };

    private static void Write(IGameOptions options, object option, float value)
    {
        switch (option)
        {
            case FloatOptionNames name:
                try { options.SetFloat(name, value); }
                catch (Exception error) { Plugin.Logger.LogError($"Ranked : {name} refusé par le jeu, {error.Message}"); }
                break;
            case Int32OptionNames name: options.SetInt(name, (int)value); break;
            case BoolOptionNames name: options.SetBool(name, value > 0f); break;
            case ByteOptionNames name: options.SetByte(name, (byte)value); break;
        }
    }

    // ---------------------------------------------------------------- menu de l'hôte

    /// <summary>Vrai si l'hôte ne peut pas changer cette ligne du menu. Un message lui dit pourquoi.</summary>
    public static bool Locks(OptionBehaviour option)
    {
        if (RankedMode.Current == null || !IsImposed(option)) return false;
        RankedMode.Tell("Ce réglage est imposé en Ranked.");
        return true;
    }

    private static bool IsImposed(OptionBehaviour option)
    {
        if (SettingsMenu.Find(option) is { } setting) return setting.IsImposed;
        if (option.TryCast<NumberOption>() is { } number) return Game.ContainsKey(number.floatOptionName) || Game.ContainsKey(number.intOptionName);
        if (option.TryCast<ToggleOption>() is { } toggle) return Game.ContainsKey(toggle.boolOptionName);
        return option.TryCast<StringOption>() is { } text && Game.ContainsKey(text.stringOptionName);
    }

    // Les nombres passent par FineSettings.

    [HarmonyPrefix, HarmonyPatch(typeof(ToggleOption), nameof(ToggleOption.Toggle))]
    private static bool OnToggle(ToggleOption __instance) => !Locks(__instance);

    [HarmonyPrefix, HarmonyPatch(typeof(StringOption), nameof(StringOption.Increase))]
    private static bool OnNext(StringOption __instance) => !Locks(__instance);

    [HarmonyPrefix, HarmonyPatch(typeof(StringOption), nameof(StringOption.Decrease))]
    private static bool OnPrevious(StringOption __instance) => !Locks(__instance);
}
