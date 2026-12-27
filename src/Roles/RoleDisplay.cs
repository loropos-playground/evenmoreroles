using HarmonyLib;

namespace EvenMoreRoles.Roles;

/// <summary>
/// Annonce son rôle à chaque joueur : écran de début avec le mod, et le rôle à côté de son propre pseudo
/// que l'hôte n'envoie qu'à lui, donc visible aussi sans le mod.
/// </summary>
[HarmonyPatch]
internal static class RoleDisplay
{
    // Sert aussi à retrouver la fin du pseudo : un pseudo ne peut pas contenir de balise.
    private const string Separator = " <size=70%>";

    /// <summary>Pseudo suivi du rôle, sur une seule ligne : en dessous, il toucherait le nom de la couleur (mode daltonien).</summary>
    public static string WithRole(string name, string role, Team team) =>
        $"{name}{Separator}<color=#{UnityEngine.ColorUtility.ToHtmlStringRGB(CustomRole.ColorOf(team))}>{role}</color></size>";

    public static string WithoutRole(string name)
    {
        var end = name.IndexOf(Separator, System.StringComparison.Ordinal);
        return end < 0 ? name : name[..end];
    }

    /// <summary>Le pseudo d'un joueur tel qu'un autre doit le voir.</summary>
    public static string NameSeenBy(PlayerControl player, PlayerControl viewer)
    {
        var name = player.Data.PlayerName;
        var role = player.PlayerId == viewer.PlayerId ? CustomRoles.Of(player.PlayerId) : null;
        return role == null ? name : WithRole(name, role.Name, role.Team);
    }

    [HarmonyPostfix, HarmonyPatch(typeof(HudManager), nameof(HudManager.Update))]
    private static void UpdateIntro()
    {
        var intro = IntroCutscene.Instance;
        if (intro == null || intro.RoleText == null || !intro.RoleText.gameObject.activeInHierarchy) return;
        var role = CustomRoles.OfLocalPlayer;
        if (role == null || intro.RoleText.text == role.Name) return;

        intro.RoleText.SetText(role.Name);
        intro.RoleBlurbText.SetText(role.Blurb);
    }

    [HarmonyPostfix, HarmonyPatch(typeof(HudManager), nameof(HudManager.OnGameStart))]
    private static void OnIntroEnded()
    {
        if (!GameState.AmHost || !GameState.InGame) return;
        foreach (var player in PlayerControl.AllPlayerControls) Show(player);
    }

    // Un pseudo renvoyé à tout le monde, par exemple par le bouclier anti T1, effacerait le rôle.
    [HarmonyPostfix, HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.RpcSetName))]
    private static void OnNameChanged(PlayerControl __instance)
    {
        if (GameState.AmHost && GameState.InGame) Show(__instance);
    }

    // L'hôte garde son vrai pseudo, qui sert à tout le lobby : son rôle est affiché par DeadRoleInfo.
    private static void Show(PlayerControl player)
    {
        if (player == null || player.AmOwner || CustomRoles.Of(player.PlayerId) == null) return;
        Later.Run(0.5f, () =>
        {
            if (player != null && player.Data != null && !player.Data.Disconnected)
                Chat.ModMessage.SendName(player, player, NameSeenBy(player, player));
        });
    }
}
