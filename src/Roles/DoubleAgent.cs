using EvenMoreRoles.Features;

namespace EvenMoreRoles.Roles;

/// <summary>
/// Agent double : un Coéquipier que les Imposteurs prennent pour l'un des leurs. Ils voient son pseudo en rouge, un rôle Imposteur à côté.
/// L'écran de début ne le trahit pas : chaque Imposteur s'y voit seul (HiddenAllies). Il peut être tué normalement, et ne sait pas qui sont les Imposteurs.
/// </summary>
internal sealed class DoubleAgent : CustomRole
{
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
}
