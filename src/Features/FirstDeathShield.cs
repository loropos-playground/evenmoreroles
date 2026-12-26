using EvenMoreRoles.Settings;
using HarmonyLib;
using UnityEngine;

namespace EvenMoreRoles.Features;

/// <summary>
/// Le premier joueur tué d'une partie est protégé au début de la suivante, pendant la durée réglée.
/// Son pseudo est cyan pour tout le monde tant que le bouclier tient.
/// L'hôte valide chaque kill : la protection marche donc aussi pour les joueurs sans mod.
/// </summary>
[HarmonyPatch]
internal static class FirstDeathShield
{
    private const string Cyan = "#00FFFF";

    private static string? _firstVictim;
    private static PlayerControl? _protected;
    private static string _realName = "";
    private static float _endTime;

    [HarmonyPostfix, HarmonyPatch(typeof(ShipStatus), nameof(ShipStatus.Start))]
    private static void OnMapLoaded()
    {
        var previousVictim = _firstVictim;
        _firstVictim = null;
        _protected = null;
        _endTime = float.MaxValue;
        if (!GameState.AmHost || !GameSettings.Shield.Enabled || previousVictim == null) return;

        foreach (var player in PlayerControl.AllPlayerControls)
            if (player != null && player.Data != null && Identify(player.Data) == previousVictim) _protected = player;
    }

    // Fin de l'écran des rôles : le bouclier ne s'use pas avant que la partie commence vraiment.
    [HarmonyPostfix, HarmonyPatch(typeof(HudManager), nameof(HudManager.OnGameStart))]
    private static void OnIntroEnded()
    {
        if (_endTime < float.MaxValue || !GameState.InGame || !IsProtected(_protected)) return;
        _endTime = Time.time + GameSettings.ShieldDuration.Value;
        _realName = _protected!.Data.PlayerName;
        _protected.RpcSetName($"<color={Cyan}>{_realName}</color>");
    }

    [HarmonyPostfix, HarmonyPatch(typeof(HudManager), nameof(HudManager.Update))]
    private static void EndShield()
    {
        if (Time.time < _endTime) return;
        _endTime = float.MaxValue;
        if (_protected != null && _protected.Data != null && !_protected.Data.Disconnected) _protected.RpcSetName(_realName);
        _protected = null;
    }

    public static bool IsProtected(PlayerControl? target) =>
        target != null && target.Data != null && _protected != null && _protected.PlayerId == target.PlayerId;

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
