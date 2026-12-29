using System.Linq;
using System.Text.RegularExpressions;
using HarmonyLib;

namespace EvenMoreRoles.Roles;

/// <summary>
/// Annonce son rôle à chaque joueur, et aux Imposteurs celui de leurs alliés : écran de début avec le mod,
/// et le rôle à côté du pseudo, que l'hôte n'envoie qu'à eux, donc visible aussi sans le mod.
/// </summary>
[HarmonyPatch]
internal static class RoleDisplay
{
    // Sert aussi à retrouver la fin du pseudo : un pseudo ne peut pas contenir de balise.
    private const string Separator = " <size=70%>";

    private static readonly Regex Number = new(@"^<b>\d+</b> ");

    // Le bleu du jeu est presque blanc : à côté d'un pseudo blanc, on ne verrait pas la couleur du camp.
    private const string CrewmateBlue = "4DA6FF";

    /// <summary>Pseudo suivi du rôle, sur une seule ligne : en dessous, il toucherait le nom de la couleur (mode daltonien).</summary>
    public static string WithRole(string name, string role, Team team) => WithNote(name, PaintRole(role, team));

    /// <summary>Rôle à la couleur de son camp : rouge, bleu ou orange.</summary>
    public static string PaintRole(string role, Team team) =>
        $"<color=#{(team == Team.Crewmate ? CrewmateBlue : UnityEngine.ColorUtility.ToHtmlStringRGB(CustomRole.ColorOf(team)))}>{role}</color>";

    /// <summary>Pseudo suivi d'un texte déjà coloré.</summary>
    public static string WithNote(string name, string note) => $"{name}{Separator}{note}</size>";

    public static string WithoutRole(string name)
    {
        // La ligne d'un pouvoir est au-dessus du pseudo, avec autant de lignes vides en dessous.
        var lines = name.Split('\n');
        name = lines[lines.Length / 2];
        var end = name.IndexOf(Separator, System.StringComparison.Ordinal);
        return Number.Replace(end < 0 ? name : name[..end], "");
    }

    /// <summary>Le pseudo d'un joueur tel qu'un autre doit le voir.</summary>
    public static string NameSeenBy(PlayerControl player, PlayerControl viewer)
    {
        if (player.PlayerId != viewer.PlayerId && Camouflager.HidesNames) return Camouflager.HiddenName;
        var name = NameWithRole(player, viewer);
        if (player.PlayerId != viewer.PlayerId && CustomRoles.Of(viewer.PlayerId) is MeetingCommandRole { ShowsNumbers: true }) name = WithNumber(name, player.PlayerId);
        return NameMarks.Add(name, player.PlayerId, viewer.PlayerId);
    }

    /// <summary>Pseudo précédé du numéro à écrire dans une commande.</summary>
    public static string WithNumber(string name, byte playerId) => $"<b>{MeetingCommandRole.NumberOf(playerId)}</b> {name}";

    private static string NameWithRole(PlayerControl player, PlayerControl viewer)
    {
        var name = player.Data.PlayerName;
        if (viewer.Data.IsDead && GameState.InGame && Features.DeadRoleInfo.ForDead(player.Data) is { } info)
        {
            name = WithNote(NameMarks.Paint(name, player.PlayerId, viewer.PlayerId), Fit(info, Chat.ModMessage.PlainName(player)));
            return player.PlayerId == viewer.PlayerId && StatusLine.Of(player.PlayerId) is { } line ? WithStatus(name, line) : name;
        }

        var role = CustomRoles.Of(player.PlayerId);
        if (player.PlayerId == viewer.PlayerId)
        {
            name = NameMarks.Paint(name, player.PlayerId, viewer.PlayerId);
            if (role != null) name = WithRole(name, role.Name, role.Team);
            else if (ShowsOwnBaseRole(player.Data)) name = WithRole(name, Features.DeadRoleInfo.KnownName(player.PlayerId) ?? BaseRole.Crewmate.Name, CustomRoles.TeamOf(player.Data));
            return StatusLine.Of(player.PlayerId) is { } status ? WithStatus(name, status) : name;
        }

        name = NameMarks.Paint(name, player.PlayerId, viewer.PlayerId);
        if (DoubleAgent.Fools(player.Data, viewer.Data))
            return !KnowsAllyRoles(viewer.PlayerId) ? DoubleAgent.PaintRed(name) : WithRole(DoubleAgent.PaintRed(name), DoubleAgent.FakeRole(player.PlayerId, viewer.PlayerId), Team.Impostor);
        if (IsConvertedAlly(player.Data, viewer.Data)) name = DoubleAgent.PaintRed(name);
        return AreAllies(player.Data, viewer.Data) && KnowsAllyRoles(viewer.PlayerId) ? WithRole(name, Features.DeadRoleInfo.KnownName(player.PlayerId) ?? BaseRole.Impostor.Name, Team.Impostor) : name;
    }

    /// <summary>Un rôle sans pouvoir du mod qu'il faut pourtant lui écrire : le Juge, ou l'Imposteur qu'il est devenu.</summary>
    public static bool ShowsOwnBaseRole(NetworkedPlayerInfo data) =>
        GameState.InGame && (CustomRoles.IsConverted(data.PlayerId) || data.Role != null && data.Role.Role == AmongUs.GameOptions.RoleTypes.Judge);

    // Sans le mod, le texte ne rétrécit pas tout seul : trop long, il passerait à la ligne et toucherait le nom de la couleur.
    private static string Fit(string info, string plainName)
    {
        const float lineLength = 17f; // En lettres du pseudo, mesuré sur une case de réunion.
        var length = Regex.Replace(info, "<[^>]*>", "").Length;
        var size = System.Math.Clamp((int)(100f * (lineLength - plainName.Length) / length), 40, 70);
        return size == 70 ? info : $"<size={size}%>{info}</size>";
    }

    /// <summary>Vrai si l'un des deux est devenu Imposteur en cours de partie : leur jeu ne colore pas leur pseudo en rouge.</summary>
    public static bool IsConvertedAlly(NetworkedPlayerInfo a, NetworkedPlayerInfo b) =>
        AreAllies(a, b) && (CustomRoles.IsConverted(a.PlayerId) || CustomRoles.IsConverted(b.PlayerId));

    // Le jeu centre tout le texte : les lignes vides gardent le pseudo à sa place, au-dessus du nom de la couleur.
    private static string WithStatus(string name, string status)
    {
        var lines = status.Split('\n');
        return string.Concat(lines.Select(line => $"<size=70%>{line}</size>\n")) + name + string.Concat(lines.Select(_ => "\n<size=70%>\u00A0</size>"));
    }

    /// <summary>
    /// Faux pour le Méchant Devin : il voit ses alliés et l'Agent double en rouge, sans rôle. Sinon, deux fois le même rôle
    /// lui montrerait qu'un des deux est l'Agent double, et il pourrait le deviner.
    /// </summary>
    public static bool KnowsAllyRoles(byte viewer) => CustomRoles.Of(viewer) is not EvilGuesser;

    /// <summary>Vrai pour deux Imposteurs différents.</summary>
    public static bool AreAllies(NetworkedPlayerInfo a, NetworkedPlayerInfo b) =>
        GameState.InGame && a.PlayerId != b.PlayerId && a.Role != null && b.Role != null
        && CustomRoles.TeamOf(a) == Team.Impostor && CustomRoles.TeamOf(b) == Team.Impostor;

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

    /// <summary>Envoie le pseudo d'un joueur à ceux qui doivent lire son rôle. L'hôte n'en a pas besoin : DeadRoleInfo le lui affiche.</summary>
    private static void Show(PlayerControl player) => Later.Run(0.5f, () =>
    {
        if (!IsHere(player)) return;
        foreach (var viewer in PlayerControl.AllPlayerControls)
        {
            if (!IsHere(viewer) || viewer.AmOwner) continue;
            var name = NameSeenBy(player, viewer);
            if (name != player.Data.PlayerName || Chat.ModMessage.MayShowTitle(viewer, player)) Chat.ModMessage.SendName(viewer, player, name);
        }
    });

    // Les cases de la réunion reprennent le pseudo gardé par le jeu. Il redevient normal dès que l'hôte renvoie la fiche d'un joueur,
    // par exemple après une tâche ou un camouflage : tout est renvoyé juste avant l'annonce, les fiches en premier.
    [HarmonyPrefix, HarmonyPriority(Priority.Last), HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.StartMeeting))]
    private static void BeforeMeeting()
    {
        if (!GameState.AmHost || !GameState.InGame) return;
        Chat.ModMessage.SendPendingData();
        foreach (var viewer in PlayerControl.AllPlayerControls)
        {
            if (!IsHere(viewer) || viewer.AmOwner) continue;
            var names = new System.Collections.Generic.List<(PlayerControl, string)>();
            foreach (var player in PlayerControl.AllPlayerControls)
                if (IsHere(player) && NameSeenBy(player, viewer) is var name && (name != player.Data.PlayerName || Chat.ModMessage.MayShowTitle(viewer, player))) names.Add((player, name));
            Chat.ModMessage.SendNames(viewer, names);
        }
    }

    /// <summary>Renvoie à un joueur les pseudos tels qu'il doit les voir, tous ou seulement quelques-uns.</summary>
    public static void Refresh(PlayerControl? viewer, System.Collections.Generic.List<byte>? only = null)
    {
        if (!IsHere(viewer) || viewer!.AmOwner) return;
        var names = new System.Collections.Generic.List<(PlayerControl, string)>();
        foreach (var player in PlayerControl.AllPlayerControls)
            if (IsHere(player) && only?.Contains(player.PlayerId) != false) names.Add((player, NameSeenBy(player, viewer)));
        Chat.ModMessage.SendNames(viewer, names);
    }

    private static bool IsHere(PlayerControl? player) => player != null && player.Data != null && !player.Data.Disconnected;
}
