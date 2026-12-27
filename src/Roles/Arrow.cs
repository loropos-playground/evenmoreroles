using UnityEngine;

namespace EvenMoreRoles.Roles;

/// <summary>Flèche en texte, dans 8 directions : elle est lisible aussi sans le mod.</summary>
internal static class Arrow
{
    private static readonly string[] Arrows = { "→", "↗", "↑", "↖", "←", "↙", "↓", "↘" };

    public static string To(PlayerControl from, Vector2 target)
    {
        var way = target - from.GetTruePosition();
        var eighth = Mathf.RoundToInt(Mathf.Atan2(way.y, way.x) / (Mathf.PI / 4f));
        return Arrows[(eighth + 8) % 8];
    }
}
