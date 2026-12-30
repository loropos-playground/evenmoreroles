using System.Collections.Generic;
using System.Linq;
using AmongUs.GameOptions;
using EvenMoreRoles.Chat;
using EvenMoreRoles.Settings;
using HarmonyLib;
using UnityEngine;

namespace EvenMoreRoles.Roles;

/// <summary>
/// Solitaire : seul Imposteur au début, il peut recruter un joueur pendant une réunion. Le recruté devient Imposteur sans pouvoir pendant l'éjection,
/// avant que son jeu ne choisisse les boutons à afficher. Reporté à la V2 : hors de CustomRoles.All, son menu est dans PlannedRole.
/// </summary>
[HarmonyPatch]
internal sealed class Loner : MeetingCommandRole
{
    private const float ExileMargin = 2f; // Le texte de l'éjection est alors calculé chez les joueurs les plus lents.

    private readonly Setting _perGame = Setting.Count("loner.conversions-partie", "Conversions par partie", 1f, 1f, 3f);
    private readonly Setting _neutrals = Setting.Toggle("loner.peut-convertir-neutre", "Peut convertir un Neutre", true);
    private readonly Setting _bonus = Setting.Number("loner.kill-cooldown-reduit-tant-est", "Kill cooldown réduit tant qu'il est seul", 20f, 0f, 50f, 5f, " %");

    private static readonly List<string> Shown = new();

    private int _used;
    private bool _hasRecruited;
    private byte? _chosen;       // Pendant la réunion.
    private byte? _recruit;      // Prévenu, il change de camp pendant l'éjection.
    private bool _resultsSeen;

    public Loner()
    {
        Options.Add(_perGame);
        Options.Add(_neutrals);
        Options.Add(_bonus);
    }

    public override string Id => "loner";
    public override string Name => "Solitaire";
    public override string Blurb => "Seul Imposteur, recrute un joueur en réunion";

    public override string Description => "Il commence la partie comme seul Imposteur. Pendant une réunion, il peut choisir un joueur et le convertir en Imposteur sans pouvoir." +
        (_bonus.Enabled ? $" Tant qu'il est seul, son kill cooldown est {_bonus.NumberText} % plus court." : "");

    public override Team Team => Team.Impostor;
    public override string Command => "recruit";
    public override string ButtonImage => "recruit";
    public override byte? Chosen => _chosen;
    protected override bool HasUsesLeft => _used < (int)_perGame.Value;
    protected override string Example => $"Exemple : {Highlight.Bold("/cmd recruit 4")}.";

    public override float? KillCooldown => _hasRecruited || !_bonus.Enabled ? null
        : GameManager.Instance.LogicOptions.currentGameOptions.GetFloat(FloatOptionNames.KillCooldown) * (1f - _bonus.Value / 100f);

    /// <summary>Vrai si l'hôte l'a activé.</summary>
    public static bool IsChosen => CustomRoles.All.OfType<Loner>().Any(role => role.IsActive);

    /// <summary>
    /// Les deux rôles Imposteur annoncés à la table quand il est activé : la vraie liste le trahirait.
    /// L'hôte les retire au sort à chaque retour dans le lobby. Le chat et l'écran « Voir » montrent les mêmes.
    /// </summary>
    public static List<string> ShownImpostors()
    {
        if (Shown.Count == 0)
            Shown.AddRange(CustomRoles.All.Where(role => role.Team == Team.Impostor && role is not Loner).OrderBy(_ => Random.value).Take(2).Select(role => role.Name));
        return Shown;
    }

    /// <param name="names">Vide pour un nouveau tirage au prochain affichage.</param>
    public static void SetShownImpostors(IEnumerable<string> names)
    {
        Shown.Clear();
        Shown.AddRange(names);
    }

    public override void OnGameStart()
    {
        base.OnGameStart();
        _used = 0;
        _hasRecruited = _resultsSeen = false;
        _chosen = _recruit = null;
    }

    // ---------------------------------------------------------------- réunion

    public override void OnMeetingStart(PlayerControl player)
    {
        _chosen = null;
        _resultsSeen = false;
        base.OnMeetingStart(player);
        if (!HasUsesLeft) return;
        Later.Run(RoleBriefing.Duration, () =>
        {
            if (KillPower.IsAlive(player))
                ModMessage.SendPrivate(player, Highlight.Paint(Name, Team), $"Pour convertir un joueur en Imposteur, écris /cmd recruit et son numéro. {Example} " +
                    $"Conversions restantes : {Highlight.Bold($"{(int)_perGame.Value - _used}")}.");
        });
    }

    protected override string? Use(PlayerControl player, PlayerControl target, string text)
    {
        var team = CustomRoles.TeamOf(target.Data);
        if (team == Team.Impostor) return "Ce joueur est déjà Imposteur.";
        if (team == Team.Neutral && !_neutrals.Enabled) return "Tu ne peux pas convertir ce joueur."; // Le dire Neutre donnerait une information.
        _chosen = target.PlayerId;
        return $"Tu recrutes {Highlight.Bold(ModMessage.PlainName(target))} à la fin de cette réunion. Tu peux encore changer avec un autre numéro.";
    }

    // Le résultat du vote est affiché : le chat marche encore, et on sait qui est éjecté.
    [HarmonyPostfix, HarmonyPatch(typeof(MeetingHud), nameof(MeetingHud.Update))]
    private static void OnResults(MeetingHud __instance)
    {
        if (!GameState.AmHost || __instance.state is not (MeetingHud.MeetingStates.Results or MeetingHud.MeetingStates.Proceeding)) return;
        if (CustomRoles.Get<Loner>() is not { _resultsSeen: false } role) return;
        role._resultsSeen = true;
        if (role._chosen is not { } id) return;
        role._chosen = null;

        var exiled = __instance.exiledPlayer;
        var loner = CustomRoles.OwnerOf(role);
        var target = VotePower.FindAlive(id);
        if (target == null || !KillPower.IsAlive(loner) || exiled != null && (exiled.PlayerId == id || exiled.PlayerId == loner!.PlayerId)) return;

        role._used++;
        role._recruit = id;
        Plugin.Logger.LogInfo($"Pouvoir : {role.Id} {loner!.PlayerId} recrute {id}, qui était {CustomRoles.RoleName(target.Data)}");
        // Après les autres pouvoirs qui réagissent au résultat, comme le Shérif, qui doit d'abord retrouver les vrais rôles.
        Later.Run(1f, () =>
        {
            if (!KillPower.IsAlive(target)) return;
            ModMessage.SendPrivate(target, Highlight.Paint(role.Name, role.Team), Highlight.PaintNames(
                $"{ModMessage.PlainName(loner!)} est Solitaire et t'a recruté. Dès la prochaine manche, tu es Imposteur : tu perds ton rôle et tu gagnes avec les Imposteurs. Sans le mod, caresse ton pet pour tuer le joueur le plus proche."));
            CustomRoles.Remove(id);
        });
    }

    [HarmonyPostfix, HarmonyPatch(typeof(HudManager), nameof(HudManager.Update))]
    private static void DuringEjection()
    {
        if (!GameState.AmHost || !GameState.InGame || MeetingHud.Instance != null || ExileController.Instance == null) return;
        if (CustomRoles.Get<Loner>() is not { _recruit: { } id } role) return;
        role._recruit = null;
        Later.Run(ExileMargin, () => role.Convert(id));
    }

    private void Convert(byte id)
    {
        if (VotePower.FindAlive(id) is not { } recruit) return;
        CustomRoles.Remove(id);
        _hasRecruited = true;
        KillPower.SendOptions(recruit); // Son ancien rôle avait peut-être son propre cooldown ou sa propre vision.
        CustomRoles.Convert(recruit);
        KillPower.SetLabel(recruit, "");
        Plugin.Logger.LogInfo($"{Time.time:0.0} s : {id} devient Imposteur");

        if (CustomRoles.OwnerOf(this) is { } loner && KillPower.IsAlive(loner)) KillPower.SendOptions(loner); // Il perd son bonus.
        Later.Run(0.5f, () =>
        {
            foreach (var viewer in PlayerControl.AllPlayerControls)
                if (KillPower.IsAlive(viewer) && CustomRoles.TeamOf(viewer.Data) == Team.Impostor) RoleDisplay.Refresh(viewer);
        });
    }
}
