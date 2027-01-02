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
    private const float DataDelay = 0.5f; // Le jeu envoie les fiches changées peu après.
    private const float TimeBetweenPlayers = 0.05f; // Pour ne pas tout envoyer d'un coup dans une partie pleine.
    private const float SecondPassDelay = 1f; // Tout est renvoyé une fois : des joueurs sans le mod voyaient parfois encore une tenue.
    private const float SecondPassTime = 0.1f; // Entre deux joueurs.

    private sealed record Look(int Color, string Hat, string Skin, string Visor, string Pet);

    private static Look Bare => new(Gray, HatData.EmptyId, SkinData.EmptyId, VisorData.EmptyId, PetData.EmptyId);

    private readonly Setting _duration = Setting.Seconds("camouflager.duree-camouflage", "Durée du camouflage", 10f, 1f, 60f, 1f);
    private readonly Setting _cooldown = Setting.Seconds("camouflager.cooldown-camouflage", "Cooldown du camouflage", 30f, 1f, 120f, 0.5f);
    private readonly Setting _hidesNames = Setting.Toggle("camouflager.pseudos-caches-pendant-camouflage", "Pseudos cachés pendant le camouflage", true);

    private readonly Dictionary<byte, Look> _looks = new();
    private bool _active;
    private float _endAt;
    private int _use;
    private const float MeetingDelay = 3f; // L'animation du buzz ou du corps cache alors les joueurs.
    private static bool _repaintsMeeting;
    private readonly Dictionary<byte, Look> _grayInMeeting = new();

    public Camouflager()
    {
        Options.Add(_duration);
        Options.Add(_cooldown);
        Options.Add(_hidesNames);
    }

    public override string Id => "camouflager";
    public override string Name => "Camoufleur";
    public override string Blurb => "Rends tous les joueurs gris";

    public override string Description => "Avec le bouton du Métamorphe, il clique sur n'importe quel joueur. Il rend tout le monde gris pendant quelques secondes : " +
        "plus personne ne sait qui est qui. Son pouvoir ne peut pas être utilisé pendant un sabotage.";

    public override float? AbilityCooldown => _cooldown.Value;
    protected override string ButtonLabel => "Camoufler";
    protected override bool NeedsTarget => false;

    /// <summary>Vrai chez l'hôte au tout début d'une réunion : les joueurs sont encore gris, mais plus leurs fiches.</summary>
    public static bool StillGrayInMeeting => GameState.AmHost && GameState.InGame && CustomRoles.Get<Camouflager>() is { _grayInMeeting.Count: > 0 } role && role._hidesNames.Enabled;

    /// <summary>Vrai chez l'hôte quand les pseudos des autres joueurs sont cachés.</summary>
    public static bool HidesNames => GameState.AmHost && GameState.InGame && CustomRoles.Get<Camouflager>() is { _active: true } role && role._hidesNames.Enabled;

    public override void OnGameStart()
    {
        base.OnGameStart();
        _looks.Clear();
        _grayInMeeting.Clear();
        _repaintsMeeting = false;
        _active = false;
        _use++;
    }

    protected override bool Choose(PlayerControl player, PlayerControl target)
    {
        if (_active || Sabotages.IsAnyActive())
        {
            Plugin.Logger.LogInfo($"Pouvoir : {Id} {player.PlayerId} refusé, {(_active ? "camouflage" : "sabotage")} en cours");
            StatusLine.Notify(player, _active ? "Camouflage déjà actif" : "Impossible pendant un sabotage", Id);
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

        StatusLine.Notify(player, "Camouflage actif", Id);
        RefreshNames();
        RefreshNamesAfter(delay);
        Later.Run(delay + SecondPassDelay, () => HideAgain(use));
        return true;
    }

    private void Hide(PlayerControl player)
    {
        var outfit = player.Data.DefaultOutfit;
        _looks[player.PlayerId] = new Look(outfit.ColorId, outfit.HatId, outfit.SkinId, outfit.VisorId, outfit.PetId);
        Wear(player, Bare, true);
    }

    private void HideAgain(int use)
    {
        if (!_active || _use != use) return;
        Plugin.Logger.LogInfo($"{Time.time:0.0} s : pouvoir {Id}, gris renvoyé à tous");
        var delay = 0f;
        foreach (var id in new List<byte>(_looks.Keys))
        {
            Later.Run(delay, () => { if (_active && _use == use && VotePower.FindAlive(id) is { } player) Wear(player, Bare, true, true); });
            delay += SecondPassTime;
        }

        RefreshNamesAfter(delay);
    }

    // Même chose à la fin : chacun doit retrouver sa tenue sur tous les écrans.
    private void GiveBackAgain(Dictionary<byte, Look> looks, float after)
    {
        var use = _use;
        Later.Run(after + SecondPassDelay, () =>
        {
            if (_active || _use != use || !GameState.InGame) return;
            Plugin.Logger.LogInfo($"{Time.time:0.0} s : pouvoir {Id}, apparences renvoyées à tous");
            var delay = 0f;
            foreach (var (id, look) in looks)
            {
                Later.Run(delay, () => { if (!_active && _use == use) GiveBack(id, look, true); });
                delay += SecondPassTime;
            }

            RefreshNamesAfter(delay);
        });
    }

    /// <param name="always">Vrai si la fiche du joueur est déjà juste, mais pas ce qu'on voit de lui.</param>
    private static void Wear(PlayerControl player, Look look, bool withPet, bool always = false)
    {
        var outfit = player.Data.DefaultOutfit;
        if (always || outfit.ColorId != look.Color) player.RpcSetColor((byte)look.Color);
        if (always || outfit.HatId != look.Hat) player.RpcSetHat(look.Hat);
        if (always || outfit.SkinId != look.Skin) player.RpcSetSkin(look.Skin);
        if (always || outfit.VisorId != look.Visor) player.RpcSetVisor(look.Visor);
        if (withPet && (always || outfit.PetId != look.Pet)) player.RpcSetPet(look.Pet);
    }

    /// <summary>Rend à chacun son apparence. Sans effet si personne n'est camouflé.</summary>
    /// <param name="atOnce">Vrai avant la fin de la partie : les couleurs doivent être justes dès que l'écran suivant est créé.</param>
    public void Stop(bool atOnce)
    {
        if (atOnce) ShowRealLooks(atOnce: true);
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

        if (!atOnce) GiveBackAgain(new Dictionary<byte, Look>(_looks), delay);
        if (!atOnce) CustomRoles.OnCamouflageEnded();
        _looks.Clear();
        RefreshNames();
        if (!atOnce) RefreshNamesAfter(delay);
    }

    private static void GiveBack(byte id, Look look, bool always = false)
    {
        foreach (var player in PlayerControl.AllPlayerControls)
            if (player != null && player.PlayerId == id && player.Data is { Disconnected: false }) Wear(player, look, !player.Data.IsDead, always);
    }

    /// <summary>
    /// Les cases de la réunion lisent la fiche des joueurs : elle redevient juste tout de suite. Les joueurs sur la carte restent gris quelques secondes de plus,
    /// sinon on reconnaîtrait ceux qui sont autour de soi juste avant l'animation.
    /// </summary>
    private void StopForMeeting()
    {
        if (!_active) return;
        _active = false;
        Plugin.Logger.LogInfo($"{Time.time:0.0} s : pouvoir {Id}, fin du camouflage pour une réunion");
        foreach (var data in GameData.Instance.AllPlayers)
        {
            if (data == null) continue;
            if (_looks.TryGetValue(data.PlayerId, out var look))
            {
                var outfit = data.DefaultOutfit;
                outfit.ColorId = look.Color;
                outfit.HatId = look.Hat;
                outfit.SkinId = look.Skin;
                outfit.VisorId = look.Visor;
                if (!data.IsDead) outfit.PetId = look.Pet;
                _grayInMeeting[data.PlayerId] = look;
            }

            data.MarkDirty(); // Même sans camouflage : sa fiche rend aussi son pseudo aux autres.
        }

        _looks.Clear();
        Chat.ModMessage.SendPendingData();
        var use = _use;
        Later.Run(MeetingDelay, () => { if (_use == use) ShowRealLooks(atOnce: false); });
    }

    private void ShowRealLooks(bool atOnce)
    {
        if (_grayInMeeting.Count == 0) return;
        Plugin.Logger.LogInfo($"{Time.time:0.0} s : pouvoir {Id}, les joueurs retrouvent leurs couleurs");
        var delay = 0f;
        foreach (var (id, look) in _grayInMeeting)
        {
            if (atOnce) GiveBack(id, look, true);
            else Later.Run(delay, () => GiveBack(id, look, true));
            delay += TimeBetweenPlayers;
        }

        if (!atOnce) GiveBackAgain(new Dictionary<byte, Look>(_grayInMeeting), delay);
        _grayInMeeting.Clear();
        RefreshNames();
        if (!atOnce) RefreshNamesAfter(delay);
    }

    // Changer l'apparence d'un joueur renvoie sa fiche, avec son vrai pseudo. Sans le mod, il effacerait les pseudos cachés,
    // les rôles à côté des pseudos et le « Camouflage actif » du Camoufleur.
    private static void RefreshNamesAfter(float delay) => Later.Run(delay + DataDelay, () =>
    {
        if (!GameState.InGame) return;
        // Une fiche encore en attente partirait après les pseudos, et les effacerait jusqu'à la réunion suivante.
        if (MeetingHud.Instance == null) Chat.ModMessage.SendPendingData();
        foreach (var viewer in PlayerControl.AllPlayerControls) RoleDisplay.Refresh(viewer);
        PowerWait.Confirm();
    });

    private void RefreshNames()
    {
        if (!_hidesNames.Enabled) return;
        foreach (var viewer in PlayerControl.AllPlayerControls) RoleDisplay.Refresh(viewer);
    }

    public override void BeforeMeeting()
    {
        base.BeforeMeeting();
        _repaintsMeeting = _active && MeetingHud.Instance != null;
        StopForMeeting();
    }

    // Chez l'hôte, le jeu ouvre l'écran de la réunion avant de l'annoncer : ses cases garderaient le gris jusqu'au bout.
    [HarmonyPrefix, HarmonyPatch(typeof(HudManager), nameof(HudManager.OpenMeetingRoom))]
    private static void OnMeetingOpening()
    {
        if (GameState.AmHost && GameState.InGame) CustomRoles.Get<Camouflager>()?.StopForMeeting();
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
