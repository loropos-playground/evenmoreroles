using System.Collections.Generic;
using System.Linq;
using EvenMoreRoles.Chat;
using EvenMoreRoles.Settings;
using UnityEngine;

namespace EvenMoreRoles.Roles;

/// <summary>
/// Traqueur : en réunion, son vote est annulé et désigne un joueur à suivre jusqu'à la fin de la partie. Il revote ensuite.
/// Dès la manche suivante, il voit ce joueur sur sa carte avec le mod, ou lit sa salle sans le mod, avec une mise à jour par à-coups.
/// </summary>
internal sealed class Tracker : CustomRole
{
    private readonly Setting _perGame = Setting.Count("tracker.personnes-suivies-partie", "Personnes suivies par partie", 1f, 1f, 5f);
    private readonly Setting _delay = Setting.Seconds("tracker.delai-entre-deux-mises-jour", "Délai entre deux mises à jour", 3f, 1f, 10f, 1f);

    // Dernière salle connue de chaque joueur suivi, dans l'ordre des choix.
    private readonly List<(byte Player, string Color, string Room)> _tracked = new();
    private bool _usedThisMeeting;
    private float _nextUpdate;

    public Tracker()
    {
        Options.Add(_perGame);
        Options.Add(_delay);
    }

    public override string Id => "tracker";
    public override string Name => "Traqueur";
    public override string Blurb => "Vote en réunion pour suivre un joueur";

    public override string Description => "En réunion, il choisit un joueur à suivre en votant pour lui. Son vote est annulé, puis il revote. " +
        "Il sait ensuite dans quelle salle ce joueur se trouve, jusqu'à la fin de la partie.";

    public override Team Team => Team.Crewmate;

    public override void OnGameStart()
    {
        _tracked.Clear();
        _usedThisMeeting = false;
        _nextUpdate = 0f;
    }

    public override void OnMeetingStart(PlayerControl player) => _usedThisMeeting = false;

    public override bool UsesVote(PlayerControl voter, PlayerControl target)
    {
        if (target.PlayerId == voter.PlayerId || _usedThisMeeting || _tracked.Count >= (int)_perGame.Value) return false;
        if (_tracked.Any(tracked => tracked.Player == target.PlayerId)) return false;
        _usedThisMeeting = true;
        _tracked.Add((target.PlayerId, ColorName(target), ""));
        _nextUpdate = 0f;

        MeetingNotes.Send(voter, target.PlayerId, Highlight.Bold("suivi"));
        var left = (int)_perGame.Value - _tracked.Count;
        ModMessage.SendPrivate(voter, Highlight.Paint(Name, Team),
            $"Tu suis {Highlight.Bold(ModMessage.PlainName(target))} jusqu'à la fin de la partie. Après la réunion, tu verras sa salle au-dessus de ton pseudo, ou sa position sur ta carte si tu as le mod. " +
            $"{Highlight.Bold("Ton vote est annulé : revote")} pour qu'il compte." +
            (left > 0 ? $" Personnes que tu peux encore suivre : {Highlight.Bold($"{left}")}." : ""));
        return true;
    }

    public override void OnUpdate(PlayerControl player)
    {
        if (_tracked.Count == 0 || Time.time < _nextUpdate) return;
        _nextUpdate = Time.time + _delay.Value;

        for (var i = 0; i < _tracked.Count; i++)
        {
            // La position d'un joueur mort ou parti ne change plus : le Traqueur ne doit pas l'apprendre ainsi.
            var target = VotePower.FindAlive(_tracked[i].Player);
            if (target == null) continue;
            _tracked[i] = _tracked[i] with { Room = RoomOf(target) };
            MapPoints.Send(player, target);
        }

        StatusLine.Set(player, string.Join("\n", _tracked.Where(tracked => tracked.Room != "").Select(tracked => $"{tracked.Color} : {tracked.Room}")), onScreen: false);
    }

    private static string RoomOf(PlayerControl player)
    {
        var position = player.GetTruePosition();
        foreach (var room in ShipStatus.Instance.AllRooms)
            if (room != null && room.roomArea != null && room.RoomId != SystemTypes.Hallway && room.roomArea.OverlapPoint(position))
                return TranslationController.Instance.GetString(room.RoomId);
        return "hors d'une salle";
    }

    // « ROUGE » ou « rouge » selon la langue du jeu.
    private static string ColorName(PlayerControl player)
    {
        var name = Palette.GetColorName(player.Data.DefaultOutfit.ColorId);
        return name.Length == 0 ? ModMessage.PlainName(player) : char.ToUpperInvariant(name[0]) + name[1..].ToLowerInvariant();
    }
}
