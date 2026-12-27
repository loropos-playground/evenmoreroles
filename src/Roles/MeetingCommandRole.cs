using System.Collections.Generic;
using System.Linq;
using EvenMoreRoles.Chat;

namespace EvenMoreRoles.Roles;

/// <summary>
/// Rôle dont le pouvoir est une commande du chat en réunion, comme « /cmd guess 4 shérif » : elle marche aussi sans le mod.
/// Pendant la réunion, lui seul voit un numéro devant chaque pseudo. Avec le mod, il a aussi un bouton sur chaque joueur (MeetingButtons).
/// </summary>
internal abstract class MeetingCommandRole : CustomRole
{
    /// <summary>Vrai chez l'hôte tant que ce joueur doit voir les numéros.</summary>
    public bool ShowsNumbers { get; private set; }

    /// <summary>Le numéro d'un joueur ne change pas pendant la partie.</summary>
    public static int NumberOf(byte playerId) => playerId + 1;

    /// <summary>Mot de la commande, comme « guess ».</summary>
    public abstract string Command { get; }

    /// <summary>Vrai s'il peut encore utiliser son pouvoir dans la partie.</summary>
    protected abstract bool HasUsesLeft { get; }

    /// <summary>Appelé chez l'hôte, pour un joueur vivant, pendant une réunion. Renvoie la réponse, ou null si le pouvoir répond lui-même.</summary>
    protected abstract string? Use(PlayerControl player, PlayerControl target, string text);

    /// <summary>Dessin de son bouton avec le mod, dans assets/buttons/.</summary>
    public abstract string ButtonImage { get; }

    /// <summary>Ce qu'il choisit après avoir cliqué sur un joueur avec le mod. Vide si le clic suffit.</summary>
    public virtual IEnumerable<(string Name, Team Team)> Choices() => Enumerable.Empty<(string, Team)>();

    /// <summary>Le joueur déjà choisi à cette réunion, s'il peut encore changer.</summary>
    public virtual byte? Chosen => null;

    /// <summary>Faux s'il doit attendre la prochaine réunion.</summary>
    protected virtual bool CanUseNow => HasUsesLeft;

    public override void OnMeetingStart(PlayerControl player) => SendButtons(player);

    private void SendButtons(PlayerControl player) => MeetingButtons.Send(player, KillPower.IsAlive(player) && CanUseNow ? this : null);

    public override void OnGameStart() => ShowsNumbers = false;

    // Avant l'annonce : la réunion garde les pseudos connus à ce moment.
    public override void BeforeMeeting()
    {
        if (!HasUsesLeft || CustomRoles.OwnerOf(this) is not { } player || !KillPower.IsAlive(player)) return;
        ShowsNumbers = true;
        RoleDisplay.Refresh(player);
    }

    public override void OnUpdate(PlayerControl player) => HideNumbers();

    public override void OnOwnerDied() => HideNumbers();

    private void HideNumbers()
    {
        if (!ShowsNumbers) return;
        ShowsNumbers = false;
        if (CustomRoles.OwnerOf(this) is not { } player) return;
        RoleDisplay.Refresh(player);
        MeetingButtons.Send(player, null);
    }

    /// <summary>Commande reçue du chat. Une erreur de frappe n'utilise jamais le pouvoir.</summary>
    public static void Run(PlayerControl player, string command, string arguments)
    {
        if (CustomRoles.Of(player.PlayerId) is not MeetingCommandRole role || role.Command != command)
        {
            ModMessage.SendPrivate(player, "Commande", "Ton rôle ne peut pas utiliser cette commande.");
            return;
        }

        if (role.Answer(player, arguments) is { } answer) ModMessage.SendPrivate(player, Highlight.Paint(role.Name, role.Team), answer);
        if (MeetingHud.Instance != null) role.SendButtons(player);
    }

    private string? Answer(PlayerControl player, string arguments)
    {
        if (!KillPower.IsAlive(player)) return "Tu es mort : ton pouvoir ne marche plus.";
        var meeting = MeetingHud.Instance;
        if (meeting == null || meeting.CurrentState is MeetingHud.MeetingStates.Results or MeetingHud.MeetingStates.Proceeding)
            return "Cette commande marche seulement pendant une réunion, avant la fin du vote.";
        if (!HasUsesLeft) return "Tu as déjà utilisé tout ton pouvoir pour cette partie.";

        var parts = arguments.Split(' ', 2, System.StringSplitOptions.RemoveEmptyEntries | System.StringSplitOptions.TrimEntries);
        if (parts.Length == 0 || !int.TryParse(parts[0], out var number)) return $"Il manque le numéro du joueur. {Example}";
        var target = number is < 1 or > 255 ? null : VotePower.FindAlive((byte)(number - 1));
        if (target == null) return $"Aucun joueur vivant n'a le numéro {number}.";
        if (target.PlayerId == player.PlayerId) return "Tu ne peux pas te choisir toi-même.";
        return Use(player, target, parts.Length > 1 ? parts[1] : "");
    }

    /// <summary>Exemple de commande, pour les messages d'aide.</summary>
    protected abstract string Example { get; }
}
