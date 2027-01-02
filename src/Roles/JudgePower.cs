using System.Collections.Generic;
using System.Linq;
using AmongUs.GameOptions;
using EvenMoreRoles.Chat;
using EvenMoreRoles.Settings;
using HarmonyLib;

namespace EvenMoreRoles.Roles;

/// <summary>Juge du jeu, avec les réglages que le mod lui ajoute. Son bouton et ses règles restent ceux du jeu.</summary>
[HarmonyPatch]
internal static class JudgePower
{
    private const float ExileMargin = 2f; // Une fois le texte de l'éjection calculé partout : son bouton est choisi à la fin de l'éjection.

    private static readonly Setting Uses = Setting.Count("judge.jugements-partie", "Jugements par partie", 1f, 1f, 5f);
    private static readonly Setting NeutralIsGuilty = Setting.Toggle("judge.neutre-compte-comme-coupable", "Un Neutre compte comme coupable", true);
    private static readonly Setting RevealsRole = Setting.Toggle("judge.role-accuse-revele-tous", "Rôle de l'accusé révélé à tous");

    public const string Id = "judge";
    public const string Name = "Juge";

    public const string Description = "Après avoir fait une partie de ses tâches, il peut juger un joueur pendant une réunion, quel que soit le résultat du vote. " +
        "Si l'accusé est Imposteur ou Neutre, il est éjecté. Sinon, c'est le Juge qui est éjecté.";

    public static readonly Setting[] Options = { Uses, NeutralIsGuilty, RevealsRole };

    private static readonly Dictionary<byte, int> Used = new();
    private static readonly List<(byte Judge, byte Target)> Verdicts = new();
    private static readonly List<RoleBehaviour> MadeGuilty = new();
    private static byte? _winner; // Le Juge dont le verdict a compté.
    private static bool _resultSeen;

    [HarmonyPostfix, HarmonyPatch(typeof(ShipStatus), nameof(ShipStatus.Start))]
    private static void OnGameStart()
    {
        Used.Clear();
        Verdicts.Clear();
        _winner = null;
    }

    [HarmonyPostfix, HarmonyPatch(typeof(MeetingHud), nameof(MeetingHud.Start))]
    private static void OnMeetingStart()
    {
        Verdicts.Clear();
        _winner = null;
        _resultSeen = false;
    }

    // Pour le jeu, un Neutre est un Coéquipier : le temps du verdict, l'hôte le compte comme Imposteur.
    [HarmonyPrefix, HarmonyPatch(typeof(MeetingHud), nameof(MeetingHud.CheckForEndVoting))]
    private static void BeforeVerdict(MeetingHud __instance)
    {
        if (!GameState.AmHost || __instance.judgeOverrulesQueue is not { Count: > 0 } queue) return;
        Verdicts.Clear();
        foreach (var verdict in queue)
        {
            var target = verdict.OverruledPlayerId.Value;
            Verdicts.Add((verdict.JudgePlayerId.Value, target));
            if (!CustomRoles.IsConverted(target) && (!NeutralIsGuilty.Enabled || CustomRoles.Of(target)?.Team != Team.Neutral)) continue;
            if (GameData.Instance.GetPlayerById(target)?.Role is not { TeamType: RoleTeamTypes.Crewmate } role) continue;
            role.TeamType = RoleTeamTypes.Impostor;
            MadeGuilty.Add(role);
        }
    }

    /// <summary>Le Juge et l'accusé du verdict qui a éjecté ce joueur, s'il y en a un.</summary>
    public static (byte Judge, byte Target)? VerdictOn(byte exiled)
    {
        var index = Verdicts.FindIndex(verdict => verdict.Target == exiled || verdict.Judge == exiled);
        return index < 0 ? null : Verdicts[index];
    }

    [HarmonyFinalizer, HarmonyPatch(typeof(MeetingHud), nameof(MeetingHud.CheckForEndVoting))]
    private static void AfterVerdict()
    {
        foreach (var role in MadeGuilty) role.TeamType = RoleTeamTypes.Crewmate;
        MadeGuilty.Clear();
    }

    [HarmonyPostfix, HarmonyPatch(typeof(MeetingHud), nameof(MeetingHud.Update))]
    private static void OnResult(MeetingHud __instance)
    {
        if (_resultSeen || !GameState.AmHost || __instance.state is not (MeetingHud.MeetingStates.Results or MeetingHud.MeetingStates.Proceeding)) return;
        _resultSeen = true;
        if (!__instance.wasOverruled || __instance.exiledPlayer == null) return;
        var exiled = __instance.exiledPlayer.PlayerId;
        if (VerdictOn(exiled) is not var (judge, target)) return;
        _winner = judge;
        Used[judge] = Used.GetValueOrDefault(judge) + 1;
        Plugin.Logger.LogInfo($"Pouvoir : {Id} {judge} accuse {target}, {(exiled == target ? "coupable" : "innocent")}, jugement {Used[judge]}");
        if (!RevealsRole.Enabled || GameData.Instance.GetPlayerById(target) is not { Role: not null } data) return;
        var name = System.Text.RegularExpressions.Regex.Replace(data.PlayerName ?? "", "<[^>]*>", "");
        ModMessage.SendPublic(Highlight.Paint(Name, Team.Crewmate),
            $"L'accusé, {Highlight.Bold(name)}, est {Highlight.Paint(RoleGuide.ExactName(data), CustomRoles.TeamOf(data))}.");
    }

    // Le jeu du Juge ne connaît qu'un jugement par partie. Recevoir de nouveau son rôle lui en rend un.
    [HarmonyPostfix, HarmonyPatch(typeof(HudManager), nameof(HudManager.Update))]
    private static void DuringEjection()
    {
        if (_winner is not { } judge || !GameState.AmHost || !GameState.InGame || MeetingHud.Instance != null || ExileController.Instance == null) return;
        _winner = null;
        if (Used.GetValueOrDefault(judge) >= (int)Uses.Value) return;
        Later.Run(ExileMargin, () =>
        {
            if (VotePower.FindAlive(judge) is not { } player || player.Data.Role.Role != RoleTypes.Judge) return;
            RoleChange.Apply(player, RoleTypes.Judge);
            Plugin.Logger.LogInfo($"Pouvoir : {Id} {judge} retrouve un jugement");
        });
    }
}
