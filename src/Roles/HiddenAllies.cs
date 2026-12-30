using System.Collections.Generic;
using AmongUs.GameOptions;
using HarmonyLib;
using Hazel;

namespace EvenMoreRoles.Roles;

/// <summary>
/// Écran de début : chaque Imposteur se voit seul, sinon il saurait qui est l'Agent double. Il découvre ses alliés juste après, en rouge.
/// L'écran est composé avec les rôles reçus, dès que le dernier arrive : un changement envoyé ensuite viendrait trop tard.
/// Les rôles des Imposteurs partent donc après tous les autres, et leurs alliés les reçoivent d'abord comme Coéquipiers.
/// </summary>
[HarmonyPatch]
internal static class HiddenAllies
{
    // Les joueurs les plus lents finissent l'écran de début après l'hôte. Personne ne peut encore tuer.
    private const float IntroMargin = 4f;

    // Chez l'hôte : les rôles gardés pendant le tirage, puis les joueurs qui attendent le vrai rôle d'un allié.
    private static readonly List<(PlayerControl Player, RoleTypes Role, bool CanOverride)> Waiting = new();
    private static readonly List<(PlayerControl Viewer, PlayerControl Ally)> Fooled = new();

    public static void Clear()
    {
        Waiting.Clear();
        Fooled.Clear();
    }

    /// <summary>Remplace l'envoi du jeu : l'hôte connaît ce rôle tout de suite, les autres joueurs à la fin du tirage.</summary>
    public static void Hold(PlayerControl player, RoleTypes role, bool canOverride)
    {
        player.StartCoroutine(player.CoSetRole(role, canOverride));
        Waiting.Add((player, role, canOverride));
    }

    /// <summary>À la fin du tirage, envoie à chaque joueur les rôles gardés, comme il doit les voir sur l'écran de début.</summary>
    public static void SendAll()
    {
        foreach (var (player, role, canOverride) in Waiting)
            foreach (var viewer in PlayerControl.AllPlayerControls)
            {
                if (viewer == null || viewer.AmOwner || viewer.Data == null || viewer.Data.Disconnected) continue;
                var isAlly = viewer.PlayerId != player.PlayerId && Waiting.Exists(other => other.Player.PlayerId == viewer.PlayerId);
                if (isAlly) Fooled.Add((viewer, player));
                Send(viewer, player, isAlly ? RoleTypes.Crewmate : role, canOverride);
            }

        Plugin.Logger.LogInfo($"Écran de début : {Waiting.Count} Imposteur(s), {Fooled.Count} allié(s) caché(s)");
        Waiting.Clear();
    }

    // Sans le vrai rôle, le bouton Kill s'allumerait près d'un allié et l'écran de fin serait faux.
    [HarmonyPostfix, HarmonyPatch(typeof(HudManager), nameof(HudManager.OnGameStart))]
    private static void OnIntroEnded()
    {
        if (!GameState.AmHost || !GameState.InGame || Fooled.Count == 0) return;
        Later.Run(IntroMargin, () =>
        {
            if (!GameState.InGame) return;
            foreach (var (viewer, ally) in Fooled)
                if (viewer != null && viewer.Data is { Disconnected: false } && KillPower.IsAlive(ally)) Send(viewer, ally, ally.Data.Role.Role, true);
            if (Fooled.Count > 0) Plugin.Logger.LogInfo($"Écran de début fini : {Fooled.Count} allié(s) rendu(s)");
            Fooled.Clear();
        });
    }

    private static void Send(PlayerControl viewer, PlayerControl player, RoleTypes role, bool canOverride)
    {
        var writer = AmongUsClient.Instance.StartRpcImmediately(player.NetId, (byte)RpcCalls.SetRole, SendOption.Reliable, viewer.OwnerId);
        writer.Write((ushort)role);
        writer.Write(canOverride); // Vrai pour remplacer le rôle déjà reçu.
        AmongUsClient.Instance.FinishRpcImmediately(writer);
    }

    // L'hôte garde les vrais rôles : chez lui, c'est l'image qui change.
    [HarmonyPrefix, HarmonyPatch(typeof(IntroCutscene), nameof(IntroCutscene.BeginImpostor))]
    private static void ShowAlone(Il2CppSystem.Collections.Generic.List<PlayerControl> yourTeam)
    {
        for (var i = yourTeam.Count - 1; i >= 0; i--)
            if (yourTeam[i] == null || !yourTeam[i].AmOwner) yourTeam.RemoveAt(i);
    }
}
