using System.Collections.Generic;
using AmongUs.GameOptions;
using EvenMoreRoles.Features;
using HarmonyLib;
using Hazel;

namespace EvenMoreRoles.Roles;

/// <summary>
/// Agent double : un Coéquipier que les Imposteurs prennent pour l'un des leurs. Ils voient son pseudo en rouge, un rôle Imposteur à côté,
/// et le voient dans leur équipe sur l'écran de début. Il peut être tué normalement, et ne sait pas qui sont les Imposteurs.
/// </summary>
[HarmonyPatch]
internal sealed class DoubleAgent : CustomRole
{
    // Les joueurs les plus lents finissent l'écran de début après l'hôte.
    private const float IntroMargin = 4f;
    private const string Red = "<color=#FF1919>";

    public override string Id => "double-agent";
    public override string Name => "Agent double";
    public override string Blurb => "Les Imposteurs te prennent pour l'un des leurs";

    public override string Description => "Les Imposteurs voient son pseudo en rouge et le prennent pour l'un des leurs. " +
        "Lui ne sait pas qui sont les Imposteurs, et ils peuvent le tuer.";

    public override Team Team => Team.Crewmate;

    /// <summary>
    /// Vrai pour l'Agent double s'il ne peut pas être dans la partie : l'Imposteur est seul et sait qu'il n'a pas d'allié,
    /// ou le Méchant Devin est sûr d'être tiré. Ces deux rôles ne jouent jamais ensemble.
    /// </summary>
    public static bool IsUseless(ILobbyRole role, int impostors) => role is DoubleAgent && (impostors < 2 || EvilGuesser.IsSureToPlay(impostors));

    /// <summary>Vrai si ce joueur trompe celui qui regarde.</summary>
    public static bool Fools(NetworkedPlayerInfo player, NetworkedPlayerInfo viewer) => GameState.InGame && player.PlayerId != viewer.PlayerId
        && CustomRoles.Of(player.PlayerId) is DoubleAgent && viewer.Role != null && CustomRoles.TeamOf(viewer) == Team.Impostor;

    /// <summary>
    /// Le rôle d'un vrai allié de celui qui regarde : il voit alors deux fois le même et ne sait pas lequel est faux.
    /// Le choix ne change pas pendant la partie.
    /// </summary>
    public static string FakeRole(byte agent, byte viewer)
    {
        var allies = DeadRoleInfo.ImpostorRoles(viewer);
        return allies.Count == 0 ? BaseRole.Impostor.Name : allies[(agent + viewer) % allies.Count];
    }

    public static string PaintRed(string name) => name.StartsWith(Red, System.StringComparison.Ordinal) ? name : $"{Red}{name}</color>";

    // ---------------------------------------------------------------- écran de début

    /// <summary>Le temps de l'écran de début, les Imposteurs sans le mod reçoivent un faux rôle pour l'Agent double.</summary>
    public static void JoinImpostorIntro() => TellImpostors(RoleTypes.Impostor);

    [HarmonyPostfix, HarmonyPatch(typeof(HudManager), nameof(HudManager.OnGameStart))]
    private static void OnIntroEnded()
    {
        // Sans ce retour, leur bouton Kill l'ignorerait toute la partie.
        if (GameState.AmHost && GameState.InGame) Later.Run(IntroMargin, () => TellImpostors(RoleTypes.Crewmate));
    }

    private static void TellImpostors(RoleTypes role)
    {
        var agent = FindAgent();
        if (agent == null) return;
        foreach (var viewer in PlayerControl.AllPlayerControls)
        {
            if (viewer == null || viewer.AmOwner || viewer.Data == null || viewer.Data.Disconnected || !Fools(agent.Data, viewer.Data)) continue;
            var writer = AmongUsClient.Instance.StartRpcImmediately(agent.NetId, (byte)RpcCalls.SetRole, SendOption.Reliable, viewer.OwnerId);
            writer.Write((ushort)role);
            writer.Write(true); // Remplace le rôle déjà reçu.
            AmongUsClient.Instance.FinishRpcImmediately(writer);
        }
    }

    // L'hôte garde les vrais rôles : chez lui, on ajoute seulement l'Agent double à l'image.
    [HarmonyPrefix, HarmonyPatch(typeof(IntroCutscene), nameof(IntroCutscene.BeginImpostor))]
    private static void AddToTeam(Il2CppSystem.Collections.Generic.List<PlayerControl> yourTeam)
    {
        var agent = FindAgent();
        if (agent == null || PlayerControl.LocalPlayer == null || !Fools(agent.Data, PlayerControl.LocalPlayer.Data)) return;
        foreach (var player in yourTeam)
            if (player != null && player.PlayerId == agent.PlayerId) return;
        yourTeam.Add(agent);
    }

    private static PlayerControl? FindAgent()
    {
        foreach (var player in PlayerControl.AllPlayerControls)
            if (player != null && CustomRoles.Of(player.PlayerId) is DoubleAgent) return VotePower.FindAlive(player.PlayerId);
        return null;
    }
}
