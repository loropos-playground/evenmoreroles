using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace EvenMoreRoles.Roles;

/// <summary>Un joueur qu'un pouvoir vise en restant immobile près de lui quelques secondes : Pyromane et Cupidon.</summary>
internal sealed class NearbyTarget
{
    private const float StillDistance = 0.1f; // La position reçue d'un autre joueur tremble un peu.

    private byte? _target;
    private float _started;
    private Vector2 _place; // Où il se trouvait au début.

    public void Reset() => _target = null;

    /// <summary>À appeler plusieurs fois par seconde. Renvoie le joueur visé quand la durée est passée, une seule fois.</summary>
    public PlayerControl? Track(PlayerControl player, IEnumerable<PlayerControl> choices, float reach, float duration)
    {
        var position = player.GetTruePosition();
        bool IsClose(PlayerControl other) => !other.inVent && Vector2.Distance(position, other.GetTruePosition()) <= reach
            && !PhysicsHelpers.AnythingBetween(position, other.GetTruePosition(), Constants.ShipAndObjectsMask, false);

        var target = _target is { } id ? VotePower.FindAlive(id) : null;
        if (target == null || !IsClose(target))
        {
            target = choices.Where(IsClose).OrderBy(other => Vector2.Distance(position, other.GetTruePosition())).FirstOrDefault();
            _target = target?.PlayerId;
            _started = Time.time;
            _place = position;
        }
        else if (Vector2.Distance(position, _place) > StillDistance)
        {
            // Il doit rester immobile. Sa cible peut bouger, tant qu'elle reste à portée.
            _started = Time.time;
            _place = position;
        }

        if (target == null || Time.time < _started + duration) return null;
        _target = null;
        return target;
    }
}
