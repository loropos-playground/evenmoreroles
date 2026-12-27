using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace EvenMoreRoles.Roles;

/// <summary>
/// Positions d'autres joueurs, dessinées sur la carte d'un joueur qui a le mod, avec le même point que le sien.
/// L'hôte les envoie au rythme du pouvoir : le point avance par à-coups.
/// </summary>
[HarmonyPatch]
internal static class MapPoints
{
    private static readonly Dictionary<byte, Vector2> Positions = new();
    private static readonly Dictionary<byte, SpriteRenderer> Points = new();

    public static void Send(PlayerControl receiver, PlayerControl shown)
    {
        var id = shown.PlayerId;
        var position = shown.GetTruePosition();
        if (receiver.AmOwner) Set(id, position);
        else ModRpc.SendFromHost(ModRpc.Kind.MapPoint, writer =>
        {
            writer.Write(id);
            writer.Write(position.x);
            writer.Write(position.y);
        }, receiver.OwnerId);
    }

    public static void Set(byte playerId, Vector2 position) => Positions[playerId] = position;

    [HarmonyPostfix, HarmonyPatch(typeof(ShipStatus), nameof(ShipStatus.Start))]
    private static void Clear()
    {
        Positions.Clear();
        Points.Clear(); // Les points sont détruits avec la carte.
    }

    [HarmonyPostfix, HarmonyPatch(typeof(HudManager), nameof(HudManager.Update))]
    private static void Draw()
    {
        var map = MapBehaviour.Instance;
        if (Positions.Count == 0 || map == null || !map.IsOpen || map.HerePoint == null || !GameState.InGame) return;

        var visible = !GameState.LocalPlayerIsDead && map.HerePoint.gameObject.activeSelf;
        foreach (var (id, position) in Positions)
        {
            if (!Points.TryGetValue(id, out var point) || point == null)
            {
                var data = GameData.Instance.GetPlayerById(id);
                if (!visible || data == null) continue;
                Points[id] = point = Object.Instantiate(map.HerePoint, map.HerePoint.transform.parent);
                point.gameObject.name = $"EMR_MapPoint_{id}";
                PlayerMaterial.SetColors(data.DefaultOutfit.ColorId, point);
            }

            if (point.gameObject.activeSelf != visible) point.gameObject.SetActive(visible);
            if (!visible) continue;

            // Même calcul que le jeu, qui retourne la carte quand le vaisseau est inversé.
            var ship = ShipStatus.Instance;
            var x = position.x / ship.MapScale * Mathf.Sign(ship.transform.localScale.x);
            point.transform.localPosition = new Vector3(x, position.y / ship.MapScale, -0.9f); // Juste derrière son propre point.
        }
    }
}
