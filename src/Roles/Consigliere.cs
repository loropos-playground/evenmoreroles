using System.Collections.Generic;
using EvenMoreRoles.Chat;
using EvenMoreRoles.Settings;

namespace EvenMoreRoles.Roles;

/// <summary>
/// Conseillère : en réunion, son vote est annulé et révèle à tous les Imposteurs le rôle exact du joueur visé.
/// Elle revote ensuite. Sans révélation restante, sur un allié ou sur un joueur déjà révélé, son vote compte tout de suite.
/// </summary>
internal sealed class Consigliere : CustomRole
{
    private readonly Setting _perGame = Setting.Count("consigliere.per-game", "Révélations par partie", 2f, 1f, 5f);
    private readonly Setting _perMeeting = Setting.Count("consigliere.per-meeting", "Révélations par réunion", 1f, 1f, 5f);

    private readonly HashSet<byte> _revealed = new();
    private int _usedThisMeeting;

    public Consigliere()
    {
        Options.Add(_perGame);
        Options.Add(_perMeeting);
    }

    public override string Id => "consigliere";
    public override string Name => "Conseillère";
    public override string Blurb => "Vote en réunion pour révéler un rôle à ton équipe";

    public override string Description => "Pendant une réunion, elle découvre le rôle exact d'un joueur en votant pour lui, " +
        "et son équipe l'apprend aussi. Son vote est annulé, puis elle revote. En jeu, elle tue normalement.";

    public override Team Team => Team.Impostor;

    public override void OnGameStart()
    {
        _revealed.Clear();
        _usedThisMeeting = 0;
    }

    public override void OnMeetingStart(PlayerControl player) => _usedThisMeeting = 0;

    public override bool UsesVote(PlayerControl voter, PlayerControl target)
    {
        // Elle-même, ou un allié dont elle connaît déjà le rôle. Une révélation sur l'Agent double le trahirait : il compte comme un allié.
        if (target.Data.Role.IsImpostor || DoubleAgent.Fools(target.Data, voter.Data)) return false;
        if (_revealed.Count >= (int)_perGame.Value || _usedThisMeeting >= (int)_perMeeting.Value) return false;
        if (!_revealed.Add(target.PlayerId)) return false;
        _usedThisMeeting++;

        var reveal = $"{Highlight.Bold(ModMessage.PlainName(target))} est {Highlight.RoleOf(target.Data)}.";
        var left = (int)_perGame.Value - _revealed.Count;
        foreach (var player in PlayerControl.AllPlayerControls)
        {
            if (player == null || player.Data == null || player.Data.Disconnected) continue;
            if (player.Data.Role == null || !player.Data.Role.IsImpostor) continue;

            ModMessage.SendPrivate(player, Highlight.Paint(Name, Team), player.PlayerId == voter.PlayerId
                ? $"{reveal} {Highlight.Bold("Ton vote est annulé : revote")} pour qu'il compte. Révélations restantes : {Highlight.Bold($"{left}")}."
                : reveal);
        }

        // Dans un second message, pour que la consigne de revoter reste bien visible. Ses alliés la reçoivent aussi.
        var (title, text) = RoleGuide.DescribeRoleOf(target.Data);
        Later.Run(1f, () =>
        {
            foreach (var player in PlayerControl.AllPlayerControls)
                if (player != null && player.Data != null && !player.Data.Disconnected && player.Data.Role != null && player.Data.Role.IsImpostor)
                    ModMessage.SendPrivate(player, title, text);
        });

        return true;
    }
}
