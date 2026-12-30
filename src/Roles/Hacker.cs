using System.Collections.Generic;
using System.Linq;
using EvenMoreRoles.Chat;
using EvenMoreRoles.Settings;

namespace EvenMoreRoles.Roles;

/// <summary>Hackeur : à chaque réunion, il apprend combien de joueurs vivants étaient dans chaque salle juste avant.</summary>
internal sealed class Hacker : CustomRole
{
    private readonly Setting _perGame = Setting.OrInfinite("hacker.readings", "Relevés par partie (∞ = un par réunion)", 0f, 15f, 1f, "");
    private readonly Setting _blocked = Setting.Toggle("hacker.bloque-pendant-sabotage-communications", "Bloqué pendant un sabotage des Communications", true);

    private int _used;
    private string? _reading; // Null si les Communications étaient sabotées.

    public Hacker()
    {
        Options.Add(_perGame);
        Options.Add(_blocked);
    }

    public override string Id => "hacker";
    public override string Name => "Hackeur";
    public override string Blurb => "Apprends en réunion combien de joueurs étaient dans chaque salle";
    public override string Description => "Au début de chaque réunion, il apprend en privé combien de joueurs vivants se trouvaient dans chaque salle au moment du report/buzz." +
        (_blocked.Enabled ? " Si les communications sont sabotées, il n'apprend rien." : "");
    public override Team Team => Team.Crewmate;

    public override void OnGameStart() => _used = 0;

    // Avant que la réunion rassemble tout le monde autour de la table.
    public override void BeforeMeeting() => _reading = _blocked.Enabled && Sabotages.AreCommsActive() ? null : ReadRooms();

    private static string ReadRooms()
    {
        var counts = new Dictionary<SystemTypes, int>();
        foreach (var player in PlayerControl.AllPlayerControls)
        {
            if (!KillPower.IsAlive(player)) continue;
            var position = player.GetTruePosition();
            foreach (var room in ShipStatus.Instance.AllRooms)
            {
                if (room == null || room.roomArea == null || room.RoomId is SystemTypes.Hallway or SystemTypes.Outside || !room.roomArea.OverlapPoint(position)) continue;
                counts[room.RoomId] = counts.GetValueOrDefault(room.RoomId) + 1;
                break;
            }
        }

        return string.Join(" · ", counts.OrderByDescending(room => room.Value)
            .Select(room => $"{TranslationController.Instance.GetString(room.Key)} {Highlight.Bold($"{room.Value}")}"));
    }

    public override void OnMeetingStart(PlayerControl player)
    {
        if (_perGame.Enabled && _used >= (int)_perGame.Value) return;
        if (_reading != null) _used++;
        var text = _reading switch
        {
            null => "Pas de relevé : les Communications étaient sabotées.",
            "" => "Il n'y avait personne dans les salles juste avant cette réunion.",
            _ => $"Juste avant cette réunion, les points à l'admin : {_reading}."
        };
        if (_perGame.Enabled) text += $" Relevés restants : {Highlight.Bold($"{(int)_perGame.Value - _used}")}.";
        Plugin.Logger.LogInfo($"Pouvoir : {Id} {player.PlayerId}, relevé {(_reading == null ? "bloqué" : "envoyé")}");
        Later.Run(RoleBriefing.Duration, () =>
        {
            if (player != null && player.Data != null && !player.Data.Disconnected) ModMessage.SendPrivate(player, Highlight.Paint(Name, Team), text);
        });
    }
}
