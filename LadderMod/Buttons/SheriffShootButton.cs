using LadderMod.Options.Roles;
using LadderMod.Roles;
using MiraAPI.GameOptions;
using MiraAPI.Hud;
using MiraAPI.Keybinds;
using MiraAPI.Networking;
using MiraAPI.Utilities;
using MiraAPI.Utilities.Assets;
using UnityEngine;

namespace LadderMod.Buttons;

public class SheriffShootButton : CustomActionButton<PlayerControl>
{
    private static SheriffOptions Options => OptionGroupSingleton<SheriffOptions>.Instance;

    public override string Name => "LadderMod.Button.Shoot";
    public override float Cooldown => Options.ShootCooldown;
    public override int MaxUses => (int)Options.MaxShots;
    public override LoadableAsset<Sprite> Sprite => LadderAssets.SheriffButton;
    public override MiraKeybind? Keybind => MiraGlobalKeybinds.PrimaryAbility;

    public override bool Enabled(RoleBehaviour? role) => role is SheriffRole;

    public override PlayerControl? GetTarget()
    {
        return PlayerControl.LocalPlayer.GetClosestPlayer(true, Distance);
    }

    public override void SetOutline(bool active)
    {
        Target?.cosmetics.SetOutline(active, new Il2CppSystem.Nullable<Color>(new Color32(248, 205, 70, 255)));
    }

    public override bool CanUse()
    {
        return base.CanUse() && SheriffRole.CanShootThisRound();
    }

    protected override void OnClick()
    {
        if (Target == null)
        {
            return;
        }

        var sheriff = PlayerControl.LocalPlayer;
        var target = Target;
        var misfire = SheriffRole.IsInnocent(target)
            || (!Options.CanShootNeutrals && target.Data.Role is MiraAPI.Roles.ICustomRole { Team: MiraAPI.Roles.ModdedRoleTeams.Custom });

        sheriff.RpcCustomMurder(target, MeetingCheck.OutsideMeeting);

        if (misfire)
        {
            // Règle du draft : si la cible est Crewmate, le Sheriff meurt avec elle.
            sheriff.RpcCustomMurder(sheriff, MeetingCheck.OutsideMeeting, teleportMurderer: false, showKillAnim: false);
        }
    }
}
