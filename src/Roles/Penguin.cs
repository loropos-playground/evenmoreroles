using EvenMoreRoles.Settings;
using HarmonyLib;
using UnityEngine;

namespace EvenMoreRoles.Roles;

/// <summary>
/// Pingouin : son premier clic sur le Kill Button attrape un joueur, qui le suit. Il meurt au second clic ou à la fin du temps.
/// Une réunion le libère. Sans le mod, la victime est téléportée par à-coups. Avec le mod, elle suit sans à-coups.
/// </summary>
[HarmonyPatch]
internal sealed class Penguin : CustomRole
{
    private const byte Nobody = byte.MaxValue;
    private const float MinDistance = 0.3f;
    private const float DoubleClick = 0.5f;

    private readonly Setting _delay = Setting.Seconds("penguin.temps-mort-victime", "Temps avant la mort de la victime", 6f, 1f, 30f, 1f);

    private PlayerControl? _victim;
    private float _grabTime;

    // Chez le joueur attrapé, s'il a le mod : le Pingouin qu'il suit.
    private static byte _followed = Nobody;

    public Penguin() => Options.Add(_delay);

    public override string Id => "penguin";
    public override string Name => "Pingouin";
    public override string Blurb => "Attrape un joueur et emmène-le où tu veux";

    public override string Description => $"Il attrape un joueur et le déplace où il veut pendant {_delay.InSeconds}. Au bout des {_delay.InSeconds}, sa victime meurt. " +
        "Il peut aussi cliquer une seconde fois pendant qu'il déplace sa victime pour la tuer tout de suite. " +
        "Si un report/buzz a lieu pendant qu'il déplace quelqu'un, sa victime ne meurt pas.";

    public override Team Team => Team.Impostor;
    public override bool ReplacesKill => true;
    public override bool CanVent => _victim == null;

    public override void OnGameStart() => _victim = null;

    public override void OnKillClick(PlayerControl killer, PlayerControl target)
    {
        if (_victim != null)
        {
            // Un double clic ne doit pas tuer aussitôt. Ensuite, quel que soit le joueur visé, c'est sa victime qui meurt.
            if (Time.time < _grabTime + DoubleClick) KillPower.ReleaseButton(killer, target);
            else Kill(killer);
            return;
        }

        _victim = target;
        _grabTime = Time.time;
        KillPower.ReleaseButton(killer, target);
        SendFollowed(target, killer.PlayerId);
        StatusLine.SetAlert(target, "Tu as été attrapé !", Id);
        KillPower.SetLabel(killer, KillPower.NormalLabel);
        Plugin.Logger.LogInfo($"Pingouin : {killer.PlayerId} attrape {target.PlayerId}");
    }

    public override void OnUpdate(PlayerControl player)
    {
        if (_victim != null && !KillPower.IsAlive(_victim)) Release();
        if (_victim == null)
        {
            KillPower.SetLabel(player, "Attraper");
            return;
        }

        if (KillPower.IsInTransit(player) || KillPower.IsInTransit(_victim) || player.inVent) return;
        if (Time.time >= _grabTime + _delay.Value)
        {
            Kill(player);
            return;
        }

        Vector2 position = player.transform.position;
        if (!_victim.AmOwner && Vector2.Distance(_victim.transform.position, position) > MinDistance) _victim.NetTransform.RpcSnapTo(position);
    }

    private void Kill(PlayerControl killer)
    {
        var victim = _victim!;
        Release();
        if (KillPower.IsAlive(victim)) killer.RpcMurderPlayer(victim, true);
        else KillPower.ReleaseButton(killer, victim);
    }

    public override void BeforeMeeting() => Release();

    public override void OnOwnerDied() => Release();

    private void Release()
    {
        if (_victim != null && _victim.Data != null && !_victim.Data.Disconnected)
        {
            SendFollowed(_victim, Nobody);
            StatusLine.SetAlert(_victim, "", Id);
        }

        _victim = null;
    }

    // ---------------------------------------------------------------- chez la victime qui a le mod

    private static void SendFollowed(PlayerControl victim, byte penguin)
    {
        if (victim.AmOwner) Follow(penguin);
        else ModRpc.SendFromHost(ModRpc.Kind.Follow, writer => writer.Write(penguin), victim.OwnerId);
    }

    public static void Follow(byte penguin) => _followed = penguin;

    [HarmonyPostfix, HarmonyPatch(typeof(ShipStatus), nameof(ShipStatus.Start))]
    private static void OnMapLoaded() => _followed = Nobody;

    [HarmonyPostfix, HarmonyPatch(typeof(HudManager), nameof(HudManager.Update))]
    private static void FollowPenguin()
    {
        if (_followed == Nobody) return;
        var me = PlayerControl.LocalPlayer;
        var penguin = VotePower.FindAlive(_followed);
        if (!GameState.InGame || MeetingHud.Instance != null || !KillPower.IsAlive(me) || penguin == null)
        {
            _followed = Nobody;
            return;
        }

        if (KillPower.IsInTransit(me) || KillPower.IsInTransit(penguin) || penguin.inVent) return;
        var position = penguin.transform.position;
        me.transform.position = new Vector3(position.x, position.y, me.transform.position.z);
    }
}
