using System.Collections.Generic;
using EvenMoreRoles.Settings;
using HarmonyLib;
using UnityEngine;

namespace EvenMoreRoles.Roles;

/// <summary>
/// Camoufleur : pendant quelques secondes, tous les joueurs sont gris et sans cosmétique. L'hôte change leur apparence pour tout le monde, puis la rend.
/// Un corps garde l'apparence du moment de la mort, donc il reste gris jusqu'au report.
/// </summary>
[HarmonyPatch]
internal sealed class Camouflager : MenuRole
{
    /// <summary>Pseudo caché. Un texte vide serait remplacé par « ??? ».</summary>
    public const string HiddenName = " ";

    private const byte Gray = 15;
    private const float TimeBetweenPlayers = 0.05f; // Pour ne pas tout envoyer d'un coup dans une partie pleine.

    private sealed record Look(int Color, string Hat, string Skin, string Visor, string Pet);

    private readonly Setting _duration = Setting.Seconds("camouflager.duree-camouflage", "Durée du camouflage", 10f, 1f, 60f, 1f);
    private readonly Setting _cooldown = Setting.Seconds("camouflager.cooldown-camouflage", "Cooldown du camouflage", 30f, 1f, 120f, 0.5f);
    private readonly Setting _hidesNames = Setting.Toggle("camouflager.pseudos-caches-pendant-camouflage", "Pseudos cachés pendant le camouflage", true);

    private readonly Dictionary<byte, Look> _looks = new();
    private bool _active;
    private float _endAt;
    private int _use;
    private static bool _repaintsMeeting;

    public Camouflager()
    {
        Options.Add(_duration);
        Options.Add(_cooldown);
        Options.Add(_hidesNames);
    }

    public override string Id => "camouflager";
    public override string Name => "Camoufleur";
    public override string Blurb => "Rends tous les joueurs gris";

    public override string Description => "Avec le bouton du Métamorphe, il rend tout le monde gris pendant quelques secondes : plus personne ne sait qui est qui. " +
        "Si un menu s'ouvre, il clique sur n'importe quel joueur. Son pouvoir compte comme un sabotage. Il ne se transforme jamais.";

    public override float? AbilityCooldown => _cooldown.Value;
    protected override string ButtonLabel => "Camoufler";
    protected override bool NeedsTarget => false;

    /// <summary>Vrai chez l'hôte quand les pseudos des autres joueurs sont cachés.</summary>
    public static bool HidesNames => GameState.AmHost && GameState.InGame && CustomRoles.Get<Camouflager>() is { _active: true } role && role._hidesNames.Enabled;

    public override void OnGameStart()
    {
        base.OnGameStart();
        _looks.Clear();
        _active = false;
        _use++;
    }

    protected override bool Choose(PlayerControl player, PlayerControl target)
    {
        if (_active || Sabotages.IsAnyActive())
        {
            Plugin.Logger.LogInfo($"Pouvoir : {Id} {player.PlayerId} refusé, {(_active ? "camouflage" : "sabotage")} en cours");
            return false;
        }

        _active = true;
        _endAt = Time.time + _duration.Value;
        var use = ++_use;
        Plugin.Logger.LogInfo($"{Time.time:0.0} s : pouvoir {Id}, {player.PlayerId} camoufle tout le monde");

        var delay = 0f;
        foreach (var other in PlayerControl.AllPlayerControls)
        {
            if (!KillPower.IsAlive(other)) continue;
            var hidden = other;
            Later.Run(delay, () => { if (_active && _use == use && KillPower.IsAlive(hidden)) Hide(hidden); });
            delay += TimeBetweenPlayers;
        }

        RefreshNames();
        return true;
    }

    private void Hide(PlayerControl player)
    {
        var outfit = player.Data.DefaultOutfit;
        _looks[player.PlayerId] = new Look(outfit.ColorId, outfit.HatId, outfit.SkinId, outfit.VisorId, outfit.PetId);
        Wear(player, new Look(Gray, HatData.EmptyId, SkinData.EmptyId, VisorData.EmptyId, PetData.EmptyId), true);
    }

    private static void Wear(PlayerControl player, Look look, bool withPet)
    {
        var outfit = player.Data.DefaultOutfit;
        if (outfit.ColorId != look.Color) player.RpcSetColor((byte)look.Color);
        if (outfit.HatId != look.Hat) player.RpcSetHat(look.Hat);
        if (outfit.SkinId != look.Skin) player.RpcSetSkin(look.Skin);
        if (outfit.VisorId != look.Visor) player.RpcSetVisor(look.Visor);
        if (withPet && outfit.PetId != look.Pet) player.RpcSetPet(look.Pet);
    }

    /// <summary>Rend à chacun son apparence. Sans effet si personne n'est camouflé.</summary>
    /// <param name="atOnce">Vrai avant une réunion ou la fin : les couleurs doivent être justes dès que l'écran suivant est créé.</param>
    public void Stop(bool atOnce)
    {
        if (!_active) return;
        _active = false;
        Plugin.Logger.LogInfo($"{Time.time:0.0} s : pouvoir {Id}, fin du camouflage");
        var delay = 0f;
        foreach (var (id, look) in _looks)
        {
            if (atOnce) GiveBack(id, look);
            else Later.Run(delay, () => GiveBack(id, look));
            delay += TimeBetweenPlayers;
        }

        _looks.Clear();
        RefreshNames();
    }

    private static void GiveBack(byte id, Look look)
    {
        foreach (var player in PlayerControl.AllPlayerControls)
            if (player != null && player.PlayerId == id && player.Data is { Disconnected: false }) Wear(player, look, !player.Data.IsDead);
    }

    private void RefreshNames()
    {
        if (!_hidesNames.Enabled) return;
        foreach (var viewer in PlayerControl.AllPlayerControls) RoleDisplay.Refresh(viewer);
    }

    public override void BeforeMeeting()
    {
        base.BeforeMeeting();
        _repaintsMeeting = _active && MeetingHud.Instance != null;
        Stop(atOnce: true); // La réunion doit montrer les vraies couleurs.
    }

    // Chez l'hôte, le jeu ouvre l'écran de la réunion avant de l'annoncer : ses cases garderaient le gris jusqu'au bout.
    [HarmonyPrefix, HarmonyPatch(typeof(HudManager), nameof(HudManager.OpenMeetingRoom))]
    private static void OnMeetingOpening()
    {
        if (GameState.AmHost && GameState.InGame) CustomRoles.Get<Camouflager>()?.Stop(atOnce: true);
    }

    // Si l'écran était quand même déjà ouvert, ses cases sont refaites.
    [HarmonyPostfix, HarmonyPriority(Priority.Low), HarmonyPatch(typeof(MeetingHud), nameof(MeetingHud.Start))]
    private static void RepaintMeeting(MeetingHud __instance)
    {
        if (!_repaintsMeeting) return;
        _repaintsMeeting = false;
        Plugin.Logger.LogInfo("Camouflage : cases de la réunion refaites avec les vraies couleurs");
        foreach (var area in __instance.playerStates)
            if (area != null && GameData.Instance.GetPlayerById(area.PlayerId.Value) is { } data) area.SetCosmetics(data);
    }

    public override void OnUpdate(PlayerControl player)
    {
        base.OnUpdate(player);
        if (_active && Time.time >= _endAt) Stop(atOnce: false);
        StatusLine.Set(player, _active ? $"Camouflage : {Mathf.CeilToInt(_endAt - Time.time)} s" : "");
    }

    // Le camouflage finit normalement s'il meurt.
    public override void OnOwnerDied()
    {
        if (_active && Time.time >= _endAt) Stop(atOnce: false);
    }

    // Il compte comme un sabotage : pas deux en même temps. Les portes ne passent pas par ici.
    [HarmonyPrefix, HarmonyPatch(typeof(SabotageSystemType), nameof(SabotageSystemType.UpdateSystem))]
    private static bool BlockSabotage() => !GameState.AmHost || CustomRoles.Get<Camouflager>() is not { _active: true };
}
