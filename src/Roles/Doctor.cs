using System.Collections.Generic;
using EvenMoreRoles.Chat;
using EvenMoreRoles.Settings;
using HarmonyLib;
using UnityEngine;

namespace EvenMoreRoles.Roles;

/// <summary>
/// Docteur : quand un corps est signalé, toute la table apprend depuis combien de temps environ ce joueur est mort.
/// Une fois mort, il ne donne plus rien, même pour son propre corps.
/// </summary>
[HarmonyPatch]
internal sealed class Doctor : CustomRole
{
    private static readonly Dictionary<byte, float> DeathTimes = new();

    private readonly Setting _error = Setting.Seconds("doctor.decalage-maximum-temps-affiche", "Décalage maximum du temps affiché", 2f, 0f, 5f, 1f);

    public Doctor() => Options.Add(_error);

    public override string Id => "doctor";
    public override string Name => "Docteur";
    public override string Blurb => "La table apprend depuis quand un corps signalé est mort";
    public override string Description => $"Grâce à lui, toute la table apprend le timing approximatif d'un corps signalé{ErrorText()}. " +
        "Si les communications sont sabotées, le timing n'est pas donné.";

    private string ErrorText() => (int)_error.Value switch
    {
        0 => "",
        1 => " avec 1 seconde d'écart",
        var most => $" avec entre 1 et {most} secondes d'écart"
    };

    public override Team Team => Team.Crewmate;

    public override void OnGameStart() => DeathTimes.Clear();

    [HarmonyPostfix, HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.Die))]
    private static void RememberDeath(PlayerControl __instance)
    {
        if (GameState.AmHost && GameState.InGame) DeathTimes[__instance.PlayerId] = Time.time;
    }

    [HarmonyPrefix, HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.StartMeeting))]
    private static void OnReport(NetworkedPlayerInfo target)
    {
        // Sans corps, c'est le bouton d'urgence.
        if (!GameState.AmHost || !GameState.InGame || target == null || !DeathTimes.Remove(target.PlayerId, out var time)) return;
        if (Find() is not { } role) return;

        if (Sabotages.AreCommsActive())
        {
            Plugin.Logger.LogInfo($"Pouvoir : {role.Id}, relevé bloqué par les Communications");
            Later.Run(RoleBriefing.Duration, () => ModMessage.SendPublic(Highlight.Paint(role.Name, role.Team), "Pas de relevé : les Communications étaient sabotées."));
            return;
        }

        // Jamais exact, en plus ou en moins, sauf si le réglage est à zéro.
        var most = (int)role._error.Value;
        var error = most == 0 ? 0 : Random.Range(1, most + 1) * (Random.value < 0.5f ? -1 : 1);
        var seconds = Mathf.Max(0, Mathf.RoundToInt(Time.time - time) + error);
        var name = Highlight.Bold(System.Text.RegularExpressions.Regex.Replace(target.PlayerName ?? "", "<[^>]*>", ""));
        Plugin.Logger.LogInfo($"Pouvoir : {role.Id}, corps de {target.PlayerId}, {seconds} s annoncées, décalage {error}");
        Later.Run(RoleBriefing.Duration, () => ModMessage.SendPublic(Highlight.Paint(role.Name, role.Team),
            $"{name} est mort il y a approximativement {Highlight.Bold($"{seconds} seconde{(seconds > 1 ? "s" : "")}")}."));
    }

    private static Doctor? Find()
    {
        foreach (var data in GameData.Instance.AllPlayers)
            if (data != null && CustomRoles.Of(data.PlayerId) is Doctor role && VotePower.FindAlive(data.PlayerId) != null) return role;
        return null;
    }
}
