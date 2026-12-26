using EvenMoreRoles.Settings;
using HarmonyLib;
using UnityEngine;

namespace EvenMoreRoles.Features;

/// <summary>
/// Le premier joueur tué d'une partie est protégé au début de la suivante, pendant la durée réglée.
/// L'hôte valide chaque kill : la protection marche donc aussi pour les joueurs sans mod.
/// </summary>
[HarmonyPatch]
internal static class FirstDeathShield
{
    private static string? _firstVictim;
    private static string? _protected;
    private static float _endTime;

    [HarmonyPostfix, HarmonyPatch(typeof(ShipStatus), nameof(ShipStatus.Start))]
    private static void OnMapLoaded()
    {
        _protected = _firstVictim;
        _firstVictim = null;
        _endTime = float.MaxValue;
    }

    // Appelé après l'intro : le bouclier ne s'use pas pendant l'écran des rôles.
    [HarmonyPostfix, HarmonyPatch(typeof(HudManager), nameof(HudManager.OnGameStart))]
    private static void OnGameReallyStarted() => _endTime = Time.time + GameSettings.ShieldDuration.Value;

    public static bool IsProtected(PlayerControl? target) =>
        GameSettings.Shield.Enabled && _protected != null && Time.time < _endTime
        && target != null && target.Data != null && Identify(target.Data) == _protected;

    [HarmonyPrefix, HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.CheckMurder))]
    private static bool BlockKill(PlayerControl __instance, PlayerControl target)
    {
        if (!GameState.AmHost || !IsProtected(target)) return true;
        __instance.isKilling = false;
        __instance.RpcMurderPlayer(target, false);
        return false;
    }

    [HarmonyPostfix, HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.Die))]
    private static void RememberFirstVictim(PlayerControl __instance, DeathReason reason)
    {
        if (!GameState.AmHost || !GameState.InGame || reason != DeathReason.Kill) return;
        if (__instance.Data != null) _firstVictim ??= Identify(__instance.Data);
    }

    // Les numéros de joueur changent d'une partie à l'autre, pas le code ami (absent en partie locale).
    private static string Identify(NetworkedPlayerInfo data) =>
        string.IsNullOrEmpty(data.FriendCode) ? data.PlayerName : data.FriendCode;
}
