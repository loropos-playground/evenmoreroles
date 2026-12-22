using System.Collections.Generic;
using System.Linq;
using EHR.Modules;
using EHR.Roles;
using Hazel;

namespace EHR;

public static class NameColorManager
{
    public static string ApplyNameColorData(this string name, PlayerControl seer, PlayerControl target, bool isMeeting)
    {
        if (!AmongUsClient.Instance.IsGameStarted) return name;

        if (!TryGetData(seer, target, out string colorCode))
        {
            if (KnowTargetRoleColor(seer, target, isMeeting, out string color))
                colorCode = color == "" ? Utils.ToHexRGB(Utils.GetRoleText(seer.PlayerId, target.PlayerId, seeTargetBetrayalAddons: seer.PlayerId == target.PlayerId || seer.Is(Team.Impostor) && target.Is(Team.Impostor)).Item2) : color;
        }

        string openTag = "", closeTag = "";

        if (colorCode != "")
        {
            if (!colorCode.StartsWith('#')) colorCode = "#" + colorCode;

            openTag = $"<{colorCode}>";
            closeTag = "</color>";
        }

        return openTag + name + closeTag;
    }

    private static bool KnowTargetRoleColor(PlayerControl seer, PlayerControl target, bool isMeeting, out string color)
    {
        color = "";

        switch (Options.CurrentGameMode)
        {
            case CustomGameMode.Snowdown:
            case CustomGameMode.DoomTag:
            case CustomGameMode.Mingle:
            case CustomGameMode.RoomRush:
            case CustomGameMode.NaturalDisasters:
            case CustomGameMode.StopAndGo:
            case CustomGameMode.TheMindGame:
                color = "#ffffff";
                return true;
        }

        RoleBase seerRoleClass = Main.PlayerStates[seer.PlayerId].Role;
        RoleBase targetRoleClass = Main.PlayerStates[target.PlayerId].Role;

        // Global (low priority)
        if (false && false && !isMeeting) color = "#ff00ff";

        // Coven
        if (seer.Is(CustomRoleTypes.Coven) && target.Is(CustomRoleTypes.Coven)) color = Main.CovenColor;

        // Impostors and Madmates
        if (seer.Is(CustomRoleTypes.Impostor) && target.Is(CustomRoleTypes.Impostor) && CustomTeamManager.ArentInCustomTeam(seer.PlayerId, target.PlayerId)) color = target.Is(CustomRoles.Egoist) && Options.ImpEgoistVisibalToAllies.GetBool() && seer != target ? Utils.GetRoleColorCode(CustomRoles.Egoist) : Main.ImpostorColor;
        if (seer.Is(CustomRoleTypes.Impostor) && target.Is(CustomRoles.DoubleAgent)) color = Main.ImpostorColor;
        if (seer.IsMadmate() && target.Is(CustomRoleTypes.Impostor) && Options.MadmateKnowWhosImp.GetBool()) color = Main.ImpostorColor;
        if (seer.Is(CustomRoleTypes.Impostor) && target.IsMadmate() && Options.ImpKnowWhosMadmate.GetBool()) color = Utils.GetRoleColorCode(CustomRoles.Madmate);
        if (seer.IsMadmate() && target.IsMadmate() && Options.MadmateKnowWhosMadmate.GetBool()) color = Utils.GetRoleColorCode(CustomRoles.Madmate);
        if (false && false && false) color = Utils.GetRoleColorCode(CustomRoles.BloodKnight);

        if (false && seer.Is(Team.Impostor))
        {
        }

        // Custom Teams
        if (CustomTeamManager.AreInSameCustomTeam(seer.PlayerId, target.PlayerId) && CustomTeamManager.IsSettingEnabledForPlayerTeam(seer.PlayerId, CTAOption.KnowRoles))
            color = Utils.GetRoleColorCode(target.GetCustomRole());

        // Add-ons
        if (target.Is(CustomRoles.Glow) && Utils.IsActive(SystemTypes.Electrical)) color = Utils.GetRoleColorCode(CustomRoles.Glow);
        if (target.Is(CustomRoles.Mare) && Utils.IsActive(SystemTypes.Electrical) && !isMeeting) color = Utils.GetRoleColorCode(CustomRoles.Mare);
        if (seer.Is(CustomRoles.Contagious) && target.Is(CustomRoles.Contagious) && false) color = Utils.GetRoleColorCode(CustomRoles.Virus);
        if (seer.Is(CustomRoles.Charmed) && target.Is(CustomRoles.Charmed) && false) color = Utils.GetRoleColorCode(CustomRoles.Charmed);
        if (seer.Is(CustomRoles.Entranced) && target.Is(CustomRoles.Entranced) && false) color = Utils.GetRoleColorCode(CustomRoles.Siren);
        if (seer.Is(CustomRoleTypes.Coven) && target.Is(CustomRoles.Entranced) && false) color = Utils.GetRoleColorCode(CustomRoles.Entranced);
        if (target.Is(CustomRoleTypes.Coven) && seer.Is(CustomRoles.Entranced) && false) color = Utils.GetRoleColorCode(CustomRoles.Entranced);
        if (seer.Is(CustomRoles.Undead) && target.Is(CustomRoles.Undead)) color = Utils.GetRoleColorCode(CustomRoles.Undead);

        // Ghost roles
        if (GhostRolesManager.AssignedGhostRoles.TryGetValue(target.PlayerId, out (CustomRoles Role, IGhostRole Instance) ghostRole) && seer.GetTeam() == ghostRole.Instance.Team)
            color = ghostRole.Instance.Team.GetTextColor();

        if (isMeeting && false) color = Main.ImpostorColor;

        CustomRoles seerRole = seer.GetCustomRole();
        CustomRoles targetRole = target.GetCustomRole();

        // If 2 players have the same role and that role is a NK role, they can see each other's name color
        if (seerRole.IsNK() && seerRole == targetRole) color = Utils.GetRoleColorCode(seerRole);

        // Specific seer-target role combinations (excluding NK roles)
        color = (seerRole, targetRole) switch
        {
            (CustomRoles.Necromancer, CustomRoles.Deathknight) => Utils.GetRoleColorCode(CustomRoles.Deathknight),
            (CustomRoles.Deathknight, CustomRoles.Necromancer) => Utils.GetRoleColorCode(CustomRoles.Necromancer),
            (CustomRoles.Deathknight, CustomRoles.Deathknight) => Utils.GetRoleColorCode(CustomRoles.Deathknight),
            _ => color
        };

        // Check if the seer can see the target's role color
        color = seerRole switch
        {
            CustomRoles.Transporter when target.IsImpostor() => "ffffff",
            CustomRoles.Executioner when false && false => "000000",
            CustomRoles.Lawyer when false && false => "000000",
            CustomRoles.Gangster when target.Is(CustomRoles.Madmate) => Utils.GetRoleColorCode(CustomRoles.Madmate),
            CustomRoles.Crewpostor when target.Is(CustomRoleTypes.Impostor) && Options.CrewpostorKnowsAllies.GetBool() => Main.ImpostorColor,
            CustomRoles.Hypocrite when target.Is(CustomRoleTypes.Impostor) && false => Main.ImpostorColor,
            CustomRoles.Cultist when target.Is(CustomRoles.Charmed) => Utils.GetRoleColorCode(CustomRoles.Charmed),
            CustomRoles.Siren when target.Is(CustomRoles.Entranced) => Utils.GetRoleColorCode(CustomRoles.Siren),
            CustomRoles.Necromancer or CustomRoles.Deathknight when target.Is(CustomRoles.Undead) => Utils.GetRoleColorCode(CustomRoles.Undead),
            CustomRoles.Virus when target.Is(CustomRoles.Contagious) => Utils.GetRoleColorCode(CustomRoles.Contagious),
            CustomRoles.Monarch when target.Is(CustomRoles.Knighted) => Utils.GetRoleColorCode(CustomRoles.Knighted),
            CustomRoles.Spiritcaller when target.Is(CustomRoles.EvilSpirit) => Utils.GetRoleColorCode(CustomRoles.EvilSpirit),
            CustomRoles.Renegade when target.Is(CustomRoleTypes.Impostor) => Utils.GetRoleColorCode(CustomRoles.ImpostorEHR),
            CustomRoles.BountyHunter when (seerRoleClass as BountyHunter)?.GetTarget(seer) == target.PlayerId => "000000",
            CustomRoles.Glitch when target.IsRoleBlocked() => Utils.GetRoleColorCode(seerRole),
            CustomRoles.Spy when false && false => "#BA4A00",
            CustomRoles.Postman when (seerRoleClass as Postman)?.Target == target.PlayerId => Utils.GetRoleColorCode(CustomRoles.Postman),
            CustomRoles.Wasp when false && (false || false) => "000000",
            CustomRoles.Poache when false && false => "000000",
            CustomRoles.Dreamweaver when false || target.Is(CustomRoles.Insane) => "000000",
            CustomRoles.Seamstress when false || false => "000000",
            CustomRoles.Spirit when false || false => "000000",
            CustomRoles.Snitch when Snitch.IsComplete != null && Snitch.IsComplete.GetValueOrDefault(seer.PlayerId) && Snitch.IsSnitchTarget(target) => Utils.GetRoleColorCode(targetRole),
            CustomRoles.Psychic when (GameStates.IsMeeting || ReportDeadBodyPatch.MeetingStarted) && false => Main.ImpostorColor,
            _ => color
        };

        // Check if the role color can be seen based on the target's role
        color = targetRole switch
        {
            CustomRoles.Virus when seer.Is(CustomRoles.Contagious) => Utils.GetRoleColorCode(CustomRoles.Virus),
            CustomRoles.Renegade when seer.Is(CustomRoleTypes.Impostor) => Utils.GetRoleColorCode(CustomRoles.Renegade),
            CustomRoles.Speedrunner when !seer.Is(Team.Crewmate) && false && false => Utils.GetRoleColorCode(CustomRoles.Speedrunner),
            CustomRoles.Necromancer or CustomRoles.Deathknight when seer.Is(CustomRoles.Undead) => Utils.GetRoleColorCode(targetRole),
            CustomRoles.Cultist when seer.Is(CustomRoles.Charmed) => Utils.GetRoleColorCode(CustomRoles.Cultist),
            CustomRoles.Siren when seer.Is(CustomRoles.Entranced) => Utils.GetRoleColorCode(CustomRoles.Siren),
            CustomRoles.Crewpostor when seer.Is(CustomRoleTypes.Impostor) && Options.AlliesKnowCrewpostor.GetBool() => Utils.GetRoleColorCode(CustomRoles.Madmate),
            CustomRoles.Hypocrite when seer.Is(CustomRoleTypes.Impostor) && false => Utils.GetRoleColorCode(CustomRoles.Madmate),
            _ => color
        };

        // Visionary and Necroview
        if ((seer.Is(CustomRoles.Necroview) && target.Data.IsDead && !target.IsAlive() ||
             false && false && target.IsAlive() && !target.Data.IsDead)
            && seer.IsAlive())
        {
            color = target.GetTeam().GetTextColor();

            if (target.IsMadmate()) color = Main.ImpostorColor;

            if (target.Is(CustomRoles.Madmate)) color = Main.ImpostorColor;
            if (target.Is(CustomRoles.Rascal)) color = Main.ImpostorColor;
            if (target.Is(CustomRoles.Charmed)) color = Main.NeutralColor;
            if (target.Is(CustomRoles.Contagious)) color = Main.NeutralColor;
            if (target.Is(CustomRoles.Egoist)) color = Main.NeutralColor;
            if (target.Is(CustomRoles.Entranced)) color = Main.CovenColor;
        }

        // Global (important)
        if (false && (false || seer.Is(CustomRoles.Bubble))) color = Utils.GetRoleColorCode(CustomRoles.Bubble);

        // If the color was determined, return true, else, check if the seer can see the target's role color without knowing the color
        if (color != "") return true;

        if (seer == target
            || Main.GodMode.Value && seer.AmOwner
            || Options.CurrentGameMode is CustomGameMode.FFA or CustomGameMode.StopAndGo
            || seer.Data.IsDead && !seer.IsAlive() && Options.GhostCanSeeOtherRoles.GetBool() && (!Utils.IsRevivingRoleAlive() || !Main.DiedThisRound.Contains(seer.PlayerId))
            || seer.Is(CustomRoles.Mimic) && target.Data.IsDead && !target.IsAlive() && Options.MimicCanSeeDeadRoles.GetBool()
            || target.Is(CustomRoles.GM)
            || seer.Is(CustomRoles.GM)
            || seer.Is(CustomRoles.God) && false
            || seer.Is(CustomRoles.Revenant) && false
            || seer.Is(CustomRoleTypes.Coven) && target.Is(CustomRoleTypes.Coven)
            || seer.Is(CustomRoleTypes.Impostor) && target.Is(CustomRoleTypes.Impostor) && CustomTeamManager.ArentInCustomTeam(seer.PlayerId, target.PlayerId)
            || seer.Is(CustomRoles.Traitor) && target.Is(Team.Impostor)
            || seer.Is(CustomRoles.Jackal) && target.Is(CustomRoles.Sidekick)
            || seer.Is(CustomRoles.Sidekick) && target.Is(CustomRoles.Sidekick)
            || seer.Is(CustomRoles.Sidekick) && target.Is(CustomRoles.Jackal)
            || seer.Is(CustomRoles.Madmate) && target.Is(CustomRoleTypes.Impostor) && Options.MadmateKnowWhosImp.GetBool()
            || seer.Is(CustomRoleTypes.Impostor) && target.Is(CustomRoles.Madmate) && Options.ImpKnowWhosMadmate.GetBool()
            || seer.Is(CustomRoles.Madmate) && target.Is(CustomRoles.Madmate) && Options.MadmateKnowWhosMadmate.GetBool()
            || target.Is(CustomRoles.SuperStar) && Options.EveryOneKnowSuperStar.GetBool()
            || target.Is(CustomRoles.Workaholic) && false
            || target.Is(CustomRoles.Doctor) && !target.HasEvilAddon() && Options.DoctorVisibleToEveryone.GetBool()
            || target.Is(CustomRoles.Gravestone) && Main.PlayerStates[target.Data.PlayerId].IsDead
            || target.Is(CustomRoles.Mayor) && Mayor.MayorRevealWhenDoneTasks.GetBool() && target.GetTaskState().IsTaskFinished
            || seer.Is(CustomRoleTypes.Crewmate) && target.Is(CustomRoles.Marshall) && target.GetTaskState().IsTaskFinished
            || Main.PlayerStates.Values.Any(x => x.Role.KnowRole(seer, target)))
            return true;
        
        color = "#ffffff";
        return true;
    }

    private static bool TryGetData(PlayerControl seer, PlayerControl target, out string colorCode)
    {
        colorCode = "";
        PlayerState state = Main.PlayerStates[seer.PlayerId];
        if (!state.TargetColorData.TryGetValue(target.PlayerId, out string value)) return false;

        colorCode = value;
        return true;
    }

    public static void Add(byte seerId, byte targetId, string colorCode = "")
    {
        if (colorCode == "")
        {
            PlayerControl target = Utils.GetPlayerById(targetId);
            if (target == null) return;

            colorCode = target.GetRoleColorCode();
        }

        PlayerState state = Main.PlayerStates[seerId];
        if (state.TargetColorData.TryGetValue(targetId, out string value) && colorCode == value) return;

        state.TargetColorData[targetId] = colorCode;

        SendRPC(seerId, targetId, colorCode);
    }

    private static void Remove(byte seerId, byte targetId)
    {
        PlayerState state = Main.PlayerStates[seerId];
        if (!state.TargetColorData.Remove(targetId)) return;

        SendRPC(seerId, targetId);
    }

    private static void RemoveAll(byte seerId)
    {
        Main.PlayerStates[seerId].TargetColorData.Clear();

        SendRPC(seerId);
    }

    private static void SendRPC(byte seerId, byte targetId = byte.MaxValue, string colorCode = "")
    {
        if (!AmongUsClient.Instance.AmHost) return;

        MessageWriter writer = AmongUsClient.Instance.StartRpcImmediately(PlayerControl.LocalPlayer.NetId, (byte)CustomRPC.SetNameColorData, SendOption.Reliable);
        writer.Write(seerId);
        writer.Write(targetId);
        writer.Write(colorCode);
        AmongUsClient.Instance.FinishRpcImmediately(writer);
    }

    public static void ReceiveRPC(MessageReader reader)
    {
        byte seerId = reader.ReadByte();
        byte targetId = reader.ReadByte();
        string colorCode = reader.ReadString();

        if (targetId == byte.MaxValue)
            RemoveAll(seerId);
        else if (colorCode == "")
            Remove(seerId, targetId);
        else
            Add(seerId, targetId, colorCode);
    }
}