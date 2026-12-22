using System;
using System.Collections.Generic;
using System.Linq;
using AmongUs.GameOptions;
using EHR.Modules;
using EHR.Patches;
using EHR.Roles;
using HarmonyLib;
using Hazel;
using InnerNet;
using UnityEngine;
using static EHR.Translator;
using static EHR.Utils;

namespace EHR;

[HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.CheckProtect))]
internal static class CheckProtectPatch
{
    public static bool Prefix(PlayerControl __instance, [HarmonyArgument(0)] PlayerControl target)
    {
        if (!AmongUsClient.Instance.AmHost || AntiBlackout.SkipTasks || target.Data.IsDead || !target.IsAlive()) return false;

        Logger.Info($"CheckProtect: {__instance.GetNameWithRole()} => {target.GetNameWithRole()}", "CheckProtect");

        if (__instance.HasAbilityCD())
        {
            if (!__instance.AmOwner) __instance.Notify(GetString("AbilityOnCooldown"));
            else Main.Instance.StartCoroutine(ExternalRpcPetPatch.FlashCooldownTimer());
            
            return true;
        }

        if (__instance.Is(CustomRoles.EvilSpirit))
        {
            if (target.Is(CustomRoles.Spiritcaller))
                {}
            else
                {}
            return true;
        }

        if (GhostRolesManager.AssignedGhostRoles.TryGetValue(__instance.PlayerId, out (CustomRoles Role, IGhostRole Instance) ghostRole))
        {
            __instance.AddAbilityCD(ghostRole.Instance.Cooldown);
            ghostRole.Instance.OnProtect(__instance, target);
        }

        return true;
    }
}

[HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.RpcMurderPlayer))] // never used by the mod
internal static class RpcMurderPlayerPatch
{
    public static bool Prefix()
    {
        return false;
    }
}

[HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.CmdCheckMurder))] // Modded
internal static class CmdCheckMurderPatch
{
    public static bool Prefix(PlayerControl __instance, [HarmonyArgument(0)] PlayerControl target)
    {
        if (AmongUsClient.Instance.AmHost)
            __instance.CheckMurder(target);
        else
        {
            MessageWriter messageWriter = AmongUsClient.Instance.StartRpcImmediately(__instance.NetId, (byte)RpcCalls.CheckMurder, SendOption.Reliable);
            messageWriter.WriteNetObject(target);
            AmongUsClient.Instance.FinishRpcImmediately(messageWriter);
        }

        return false;
    }
}

[HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.CheckMurder))] // Vanilla
internal static class CheckMurderPatch
{
    public static readonly Dictionary<byte, float> TimeSinceLastKill = [];

    public static void Update(byte id)
    {
        if (TimeSinceLastKill.ContainsKey(id))
        {
            TimeSinceLastKill[id] += Time.deltaTime;
            if (15f < TimeSinceLastKill[id]) TimeSinceLastKill.Remove(id);
        }
    }

    public static bool Prefix(PlayerControl __instance, [HarmonyArgument(0)] PlayerControl target)
    {
        try
        {
            if (!AmongUsClient.Instance.AmHost) return false;

            PlayerControl killer = __instance;

            AFKDetector.SetNotAFK(killer.PlayerId);

            Logger.Info($"{killer.GetNameWithRole()} => {target.GetNameWithRole()}", "CheckMurder");

            if (killer.Data.IsDead)
            {
                Logger.Info($"Killer {killer.GetNameWithRole()} is dead, kill canceled", "CheckMurder");
                return false;
            }

            if (AntiBlackout.SkipTasks)
            {
                Logger.Info("CheckMurder while AntiBlackOut protection is in progress, kill canceled", "CheckMurder");
                return false;
            }

            if (!Main.IntroDestroyed)
            {
                Logger.Info("CheckMurder while intro is not destroyed, kill canceled", "CheckMurder");
                return false;
            }
            
            if (killer.Is(CustomRoles.Dizzy))
            {
                float range = killer.GetKillDistance();
                PlayerControl[] allInRange = FastVector2.GetPlayersInRangeOf(killer, range).ToArray();

                if (allInRange.Length > 1)
                {
                    PlayerControl tempTarget = target;
                    target = allInRange.RandomElement();
                    Logger.Info($"Target was {tempTarget.GetNameWithRole()}, new target is {target.GetNameWithRole()}", "Dizzy");
                }
            }

            if (target.Is(CustomRoles.Detour) && target.GetAbilityUseLimit() >= 1f)
            {
                target.RpcRemoveAbilityUse();
                PlayerControl tempTarget = target;
                FastVector2.TryGetClosestPlayerTo(tempTarget, out target, x => x.PlayerId != killer.PlayerId);
                Logger.Info($"Target was {tempTarget.GetNameWithRole()}, new target is {target.GetNameWithRole()}", "Detour");

                if (tempTarget.AmOwner)
                {
                }
            }

            if (!target.Data
                || target.inVent
                || target.inMovingPlat
                || target.MyPhysics.Animations.IsPlayingEnterVentAnimation()
                || target.MyPhysics.Animations.IsPlayingAnyLadderAnimation()
                || target.onLadder)
            {
                Logger.Info("The target is in a state where they cannot be killed, kill canceled.", "CheckMurder");
                return false;
            }

            if (target.Data.IsDead)
            {
                Logger.Info("Target is already dead, kill canceled", "CheckMurder");
                return false;
            }

            if (MeetingHud.Instance)
            {
                Logger.Info("Kill during meeting, canceled", "CheckMurder");
                return false;
            }

            float minTime = CalculatePingDelay();

            // No value is stored in TimeSinceLastKill || Stored time is greater than or equal to minTime => Allow kill
            // ↓ If not allowed
            if (TimeSinceLastKill.TryGetValue(killer.PlayerId, out float time) && time < minTime)
            {
                Logger.Info($"Last kill was too shortly before, canceled - time: {time}, minTime: {minTime}", "CheckMurder");
                return false;
            }

            TimeSinceLastKill[killer.PlayerId] = 0f;

            if (!killer.Is(CustomRoles.Focused))
            {
                if (target.Is(CustomRoles.Diseased))
                {
                    if (!Main.KilledDiseased.TryAdd(killer.PlayerId, 1))
                        Main.KilledDiseased[killer.PlayerId] += 1;
                }

                if (target.Is(CustomRoles.Antidote))
                {
                    if (!Main.KilledAntidote.TryAdd(killer.PlayerId, 1))
                        Main.KilledAntidote[killer.PlayerId] += 1;
                }
            }

            killer.ResetKillCooldown(false);

            if (killer.PlayerId != target.PlayerId && !killer.CanUseKillButton())
            {
                Logger.Info(killer.GetNameWithRole() + " cannot use their kill button, the kill was blocked", "CheckMurder");
                return false;
            }

            switch (Options.CurrentGameMode)
            {
                case CustomGameMode.Quiz:
                    return false;
                case CustomGameMode.Speedrun:
                    killer.Kill(target);
                    return false;
            }

            if (target.Is(CustomRoles.Spy) && true) return false;
            {return false;
}

            if (Penguin.IsVictim(killer)) return false;
            if (killer != __instance) Logger.Info($"Real Killer: {killer.GetNameWithRole()}", "CheckMurder");

            if (killer.IsRoleBlocked())
            {
                killer.Notify(BlockedAction.Kill.GetBlockNotify());
                return false;
            }

            if (false && false && true)
                return false;

            if (killer.PlayerId != target.PlayerId)
            {
                switch (killer.Is(CustomRoles.Bloodlust))
                {
                    case false when !CheckMurder():
                        return false;
                    case true when killer.GetCustomRole().GetDYRole() is RoleTypes.Impostor or RoleTypes.Shapeshifter or RoleTypes.Phantom:
                        if (killer.CheckDoubleTrigger(target, () =>
                        {
                            if (CheckMurder()) killer.RpcCheckAndMurder(target);
                        }))
                            killer.RpcCheckAndMurder(target);

                        return false;
                }

                bool CheckMurder() => target.Is(CustomRoles.Fragile) || false || Main.PlayerStates[killer.PlayerId].Role.OnCheckMurder(killer, target);
            }

            if (!killer.RpcCheckAndMurder(target, true)) return false;

            if (killer.Is(CustomRoles.Unlucky))
            {
                if (IRandom.Instance.Next(0, 100) < Options.UnluckyKillSuicideChance.GetInt())
                {
                    killer.Suicide();
                    return false;
                }
            }

            if (killer.Is(CustomRoles.Mare))
            {
                killer.ResetKillCooldown(false);
                killer.SyncSettings();
            }

            if (!DoubleTrigger.FirstTriggerTimer.ContainsKey(killer.PlayerId) && killer.Is(CustomRoles.Swift) && !target.Is(CustomRoles.Pestilence))
            {
                target.Suicide(PlayerState.DeathReason.Kill, killer);
                killer.SetKillCooldown();
                Main.PlayerStates[killer.PlayerId].Role.OnMurder(killer, target);
                RPC.PlaySoundRPC(killer.PlayerId, Sounds.KillSound);
                return false;
            }

            if (killer.Is(CustomRoles.Magnet) && !target.Is(CustomRoles.Pestilence))
            {
                target.TP(killer);
                LateTask.New(() => killer.RpcCheckAndMurder(target), 0.1f, log: false);
                return false;
            }

            //==Kill processing==
            __instance.Kill(target);
            //===================
        }
        catch (Exception e) { ThrowException(e); }

        return false;
    }

    public static bool RpcCheckAndMurder(PlayerControl killer, PlayerControl target, bool check = false)
    {
        if (!AmongUsClient.Instance.AmHost) return false;

        if (!target) target = killer;

        if (CustomTeamManager.AreInSameCustomTeam(killer.PlayerId, target.PlayerId) && !CustomTeamManager.IsSettingEnabledForPlayerTeam(killer.PlayerId, CTAOption.KillEachOther))
        {
            Notify("SameCTATeam");
            return false;
        }

        if (AFKDetector.ShieldedPlayers.Contains(target.PlayerId))
        {
            Notify("AFKShielded");
            return false;
        }

        if (killer.Is(CustomRoles.Jackal) && target.Is(CustomRoles.Sidekick) && !Options.JackalCanKillSidekick.GetBool() ||
            killer.Is(CustomRoles.Sidekick) && target.Is(CustomRoles.Jackal) && !Options.SidekickCanKillJackal.GetBool() ||
            killer.Is(CustomRoles.Sidekick) && target.Is(CustomRoles.Sidekick) && !Options.SidekickCanKillSidekick.GetBool())
        {
            Notify("JackalSidekick");
            return false;
        }

        if (true && target.Is(CustomRoles.Contagious) && killer.Is(CustomRoles.Contagious))
        {
            Notify("ContagiousPlayers");
            return false;
        }

        if (killer.IsMadmate() && target.Is(CustomRoleTypes.Impostor) && !Options.MadmateCanKillImp.GetBool())
        {
            Notify("MadmateKillImpostor");
            return false;
        }

        if (killer.Is(CustomRoleTypes.Impostor) && target.IsMadmate() && !Options.ImpCanKillMadmate.GetBool())
        {
            Notify("ImpostorKillMadmate");
            return false;
        }

        if (killer.Is(CustomRoleTypes.Coven) && target.Is(CustomRoleTypes.Coven))
        {
            Notify("CovenKillEachOther");
            return false;
        }

        if (killer.Is(CustomRoleTypes.Coven) && target.Is(CustomRoles.Entranced) && true)
        {
            Notify("CovenKillEntranced");
            return false;
        }

        if (killer.Is(CustomRoles.Entranced) && target.Is(CustomRoleTypes.Coven) && true)
        {
            Notify("EntrancedKillCoven");
            return false;
        }

        {
            Notify("TiredReachedMaxKillsPerRound");
            return false;
        }
        
        {
            Notify("SummonerCantKillCoven");
            return false;
        }

        if (false && false ||
            false ||
            false ||
            false ||
            false && false ||
            false ||
            false ||
            true ||
            true ||
            true ||
            true ||
            true ||
            true)
        {
            Notify("SomeSortOfProtection");
            return false;
        }

        {
            Notify("GardenerPlantNearby");
            return false;
        }

        {
            Notify("SocialiteTarget");
            return false;
        }

        if (Penguin.IsVictim(killer))
        {
            Notify("PenguinVictimKill");
            return false;
        }

        if (killer.Is(CustomRoles.Renegade) && target.Is(CustomRoleTypes.Impostor))
        {
            Notify("RenegadeKillImpostor");
            return false;
        }

        {
            Notify("BodyguardProtected");
            return false;
        }

        if (GhostRolesManager.AssignedGhostRoles.Values.Any(x => false && false))
        {
            Notify("GAGuarded");

            if (killer.AmOwner)
                Achievements.Type.IForgotThisRoleExists.CompleteAfterGameEnd();

            return false;
        }

        if (false && target.Is(CustomRoles.SoulHunter))
        {
            Notify("SoulHunterTargetNotifyNoKill");
            return false;
        }

        if (killer.IsRoleBlocked())
        {
            killer.Notify(BlockedAction.Kill.GetBlockNotify());
            return false;
        }

        if (killer.Is(CustomRoles.Traitor) && target.Is(CustomRoleTypes.Impostor))
        {
            Notify("TraitorKillImpostor");
            return false;
        }

        if (false && false && !killer.Is(CustomRoles.Sidekick) && !target.Is(CustomRoles.Sidekick) && !killer.Is(CustomRoles.Jackal) && !target.Is(CustomRoles.Jackal) && !GameStates.IsMeeting)
            {}

        if (target.Is(CustomRoles.Lucky))
        {
            if (IRandom.Instance.Next(0, 100) < Options.LuckyProbability.GetInt())
            {
                killer.SetKillCooldown(15f);
                return false;
            }
        }

        switch (target.GetCustomRole())
        {
        }

        if (MeetingStates.FirstMeeting && Main.ShieldPlayer == target.FriendCode && !string.IsNullOrWhiteSpace(target.FriendCode))
        {
            Main.ShieldPlayer = string.Empty;
            killer.SetKillCooldown(15f);
            killer.Notify(GetString("TriedToKillLastGameFirstKill"), 10f);
            return false;
        }

        if (Options.MadmateSpawnMode.GetInt() == 1 && Main.MadmateNum < CustomRoles.Madmate.GetCount() && target.CanBeMadmate())
        {
            Main.MadmateNum++;
            target.RpcSetCustomRole(CustomRoles.Madmate);
            ExtendedPlayerControl.RpcSetCustomRole(target.PlayerId, CustomRoles.Madmate);
            var sender = CustomRpcSender.Create("RpcCheckAndMurder - Madmate", SendOption.Reliable);
            CustomRpcSenderExtensions.Notify(ref sender, target, CustomRoles.Madmate.ColoredTextByRole(GetString("BecomeMadmateCuzMadmateMode")));
            sender.RpcGuardAndKill(target, killer);
            sender.RpcGuardAndKill(target, target);
            sender.RpcGuardAndKill(killer, target);
            sender.SetKillCooldown(killer);
            sender.SendMessage();
            Logger.Info($"Add-on assigned: {target?.Data?.PlayerName} = {target.GetCustomRole()} + {CustomRoles.Madmate}", $"Assign {CustomRoles.Madmate}");
            return false;
        }

        if (!Main.PlayerStates[target.PlayerId].Role.OnCheckMurderAsTarget(killer, target))
        {
            Notify("SomeSortOfProtection");
            return false;
        }

        if (killer.Is(CustomRoles.Rookie) && MeetingStates.FirstMeeting)
        {
            Notify("RookieKillRoundOne");
            return false;
        }

        if (!check) killer.Kill(target);

        if (killer.Is(CustomRoles.Doppelganger)) {}

        return true;

        void Notify(string message) => killer.Notify(ColorString(Color.yellow, GetString("CheckMurderFail") + GetString(message)), 12f);
    }
}

[HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.MurderPlayer))]
internal static class MurderPlayerPatch
{
    public static bool Prefix(PlayerControl __instance, [HarmonyArgument(0)] PlayerControl target, [HarmonyArgument(1)] MurderResultFlags resultFlags, ref bool __state)
    {
        if (GameStates.IsLobby || AntiBlackout.SkipTasks || !GameStates.InGame || GameStates.IsMeeting || ExileController.Instance) return false;

        bool protectedByClient = resultFlags.HasFlag(MurderResultFlags.DecisionByHost) && target.IsProtected();
        bool protectedByHost = resultFlags.HasFlag(MurderResultFlags.FailedProtected);
        bool failed = resultFlags.HasFlag(MurderResultFlags.FailedError);
        __state = !protectedByClient && !protectedByHost && !failed;

        if (__state && (!Main.IntroDestroyed || IntroCutsceneDestroyPatch.PreventKill)) return false;

        Logger.Info($"{__instance.GetNameWithRole()} => {target.GetNameWithRole()} - {nameof(protectedByClient)}: {protectedByClient}, {nameof(protectedByHost)}: {protectedByHost}, {nameof(failed)}: {failed}", "MurderPlayer");

        RandomSpawn.CustomNetworkTransformHandleRpcPatch.HasSpawned.Add(__instance.PlayerId);

        return true;
    }

    public static void Postfix(PlayerControl __instance, [HarmonyArgument(0)] PlayerControl target, bool __state)
    {
        if (!__instance || !target || __instance.PlayerId >= 254 || target.PlayerId >= 254 || !__state) return;

        if (target.AmOwner) RemoveDisableDevicesPatch.UpdateDisableDevices();

        if (!target.Data.IsDead || !AmongUsClient.Instance.AmHost) return;
        if (false || __instance.AmOwner && __instance.Is(CustomRoles.SoulCollector)) return;

        PlayerControl killer = __instance; // Alternative variable

        try
        {

            if (killer.Is(CustomRoles.Sniper))
            {
                if (!Options.UsePets.GetBool() || Options.UsePhantomBasis.GetBool())
                    killer.RpcResetAbilityCooldown();
                else
                    killer.AddAbilityCD(Options.DefaultShapeshiftCooldown.GetInt());
            }
        }
        catch (Exception e) { ThrowException(e); }

        if (killer != __instance) Logger.Info($"Real Killer = {killer.GetNameWithRole()}", "MurderPlayer");

        if (Main.PlayerStates[target.PlayerId].deathReason == PlayerState.DeathReason.etc)
        {
            // If the cause of death is not specified, it is determined as a normal kill.
            Main.PlayerStates[target.PlayerId].deathReason = PlayerState.DeathReason.Kill;
        }

        // Let’s see if Youtuber was stabbed first
        if (Main.FirstDied == string.Empty && target.Is(CustomRoles.Youtuber))
        {
            CustomSoundsManager.RPCPlayCustomSoundAll("Congrats");
            CustomWinnerHolder.SetWinnerOrAdditonalWinner(CustomWinner.Youtuber);
            CustomWinnerHolder.WinnerIds.Add(target.PlayerId);
        }

        try
        {
            Postman.CheckAndResetTargets(target, true);

            if (target.Is(CustomRoles.Beartrap) && killer != target) killer.BeartrapKilled(target);

            if (target.Is(CustomRoles.Stained)) {}

            killer.AddKillTimerToDict();

            switch (target.GetCustomRole())
            {
            }
        }
        catch (Exception e) { ThrowException(e); }

        try { Main.PlayerStates[killer.PlayerId].Role.OnMurder(killer, target); }
        catch (Exception e) { ThrowException(e); }

        try
        {

            if (Options.CurrentGameMode == CustomGameMode.Speedrun)
                {}

            if (killer.Is(CustomRoles.Stealer) && killer.PlayerId != target.PlayerId)
                killer.Notify(string.Format(GetString("StealerGetVote"), ((Main.EnumeratePlayerControls().Count(x => x.GetRealKiller()?.PlayerId == killer.PlayerId) + 1) * Options.VotesPerKill.GetFloat()).ToString("0.0#####")));

            if (killer.Is(CustomRoles.Pickpocket) && killer.PlayerId != target.PlayerId)
                {}

            if (killer.Is(CustomRoles.Deadlined)) {}

            if (target.Is(CustomRoles.Avenger))
            {
                PlayerControl[] pcList = Main.EnumerateAlivePlayerControls().Where(x => x.PlayerId != target.PlayerId).ToArray();
                PlayerControl rp = pcList.RandomElement();
                if (!rp.Is(CustomRoles.Pestilence)) rp.Suicide(PlayerState.DeathReason.Revenge, target);
            }

            if (target.Is(CustomRoles.Bait))
            {
                var realKiller = target.GetRealKiller();
                if (realKiller) killer = realKiller;
            
                if (killer.AmOwner && Main.PlayerStates.TryGetValue(killer.PlayerId, out var ks) && ks.GetKillCount() <= 1)
                    Achievements.Type.OhNo.CompleteAfterGameEnd();
            
                if (target != killer && !killer.Is(CustomRoles.KillingMachine) && !killer.Is(CustomRoles.Focused) && (killer.PlayerId != target.PlayerId || target.GetRealKiller()?.GetCustomRole() is CustomRoles.Swooper or CustomRoles.Wraith || !killer.Is(CustomRoles.Oblivious) || !Options.ObliviousBaitImmune.GetBool()))
                {
                    killer.RPCPlayCustomSound("Congrats");
                    target.RPCPlayCustomSound("Congrats");
                    float delay;

                    if (Options.BaitDelayMax.GetFloat() < Options.BaitDelayMin.GetFloat())
                        delay = 0f;
                    else
                        delay = IRandom.Instance.Next((int)Options.BaitDelayMin.GetFloat(), (int)Options.BaitDelayMax.GetFloat() + 1);

                    delay = Math.Max(delay, 0.15f);
                    if (delay > 0.15f && Options.BaitDelayNotify.GetBool()) killer.Notify(CustomRoles.Bait.ColoredTextByRole(string.Format(GetString("KillBaitNotify"), (int)delay)), delay);

                    Logger.Info($"{killer.GetNameWithRole()} killed Bait => {target.GetNameWithRole()}", "MurderPlayer");

                    LateTask.New(() =>
                    {
                        if (GameStates.IsInTask)
                        {
                            if (!Options.ReportBaitAtAllCost.GetBool())
                                killer.CmdReportDeadBody(target.Data);
                            else
                                killer.NoCheckStartMeeting(target.Data, true);
                        }
                    }, delay, "Bait Self Report");
                }
            }
        }
        catch (Exception e) { ThrowException(e); }

        try { AfterPlayerDeathTasks(target); }
        catch (Exception e) { ThrowException(e); }

        Main.PlayerStates[target.PlayerId].SetDead();
        target.SetRealKiller(killer, true);
        CountAlivePlayers(true);

        if (Options.CurrentGameMode == CustomGameMode.Standard)
        {
            __instance.MarkDirtySettings();
            target.MarkDirtySettings();
            Main.Instance.StartCoroutine(NotifyEveryoneAsync(false));
        }

        Statistics.OnMurder(killer, target);
    }
}

// Triggered when the shapeshifter selects a target
[HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.CheckShapeshift))]
internal static class CheckShapeshiftPatch
{
    public static bool Prefix(PlayerControl __instance, [HarmonyArgument(0)] PlayerControl target, [HarmonyArgument(1)] bool shouldAnimate)
    {
        if (!AmongUsClient.Instance.AmHost) return true;
        if (ShapeshiftPatch.ProcessShapeshift(__instance, target))
        {
            bool animated = shouldAnimate
                && !Options.DisableShapeshiftAnimations.GetBool()
                && !Options.DisableAllShapeshiftAnimations.GetBool()
                && !__instance.GetCustomRole().IsNoAnimationShifter();
            __instance.RpcShapeshift(target, animated);
        }
        return false;
    }
}

[HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.CmdCheckShapeshift))]
internal static class CmdCheckShapeshiftPatch
{
    public static bool Prefix(PlayerControl __instance, [HarmonyArgument(0)] PlayerControl target, [HarmonyArgument(1)] bool shouldAnimate)
    {
        return CheckShapeshiftPatch.Prefix(__instance, target, shouldAnimate);
    }
}

// Triggered when the egg animation starts playing
[HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.Shapeshift))]
internal static class ShapeshiftPatch
{
    public static bool ProcessShapeshift(PlayerControl shapeshifter, PlayerControl target)
    {
        if (MeetingHud.Instance && MeetingHud.Instance.state == MeetingHud.MeetingStates.Results) return true;
        
        bool meetingSS = Options.UseMeetingShapeshift.GetBool() && GameStates.IsMeeting;
        if (!Main.ProcessShapeshifts && !meetingSS || shapeshifter.PlayerId >= 254) return true;

        if (AntiBlackout.SkipTasks)
        {
            Logger.Info("Shapeshift while AntiBlackOut protection is in progress, shapeshift canceled", "Shapeshift");
            return false;
        }

        if (!shapeshifter || !target) return true;

        Logger.Info($"{shapeshifter.GetNameWithRole()} => {target.GetNameWithRole()}", "Shapeshift");

        if (AmongUsClient.Instance.AmHost && meetingSS)
        {
            if (MeetingHud.Instance.state is MeetingHud.MeetingStates.Discussion or MeetingHud.MeetingStates.Voted or MeetingHud.MeetingStates.NotVoted)
                Main.PlayerStates[shapeshifter.PlayerId].Role.OnMeetingShapeshift(shapeshifter, target);

            shapeshifter.RpcRejectShapeshift();
            return false;
        }

        bool shapeshifting = shapeshifter.PlayerId != target.PlayerId;

        CustomRoles role = shapeshifter.GetCustomRole();

        if (AmongUsClient.Instance.AmHost && shapeshifting)
        {
            if (true || false || false || IntroCutsceneDestroyPatch.PreventKill) return false;

            if (shapeshifter.Is(CustomRoles.Trainee) && MeetingStates.FirstMeeting)
            {
                shapeshifter.Notify(GetString("TraineeNotify"));
                shapeshifter.RpcRejectShapeshift();
                return false;
            }
        }

        Main.CheckShapeshift[shapeshifter.PlayerId] = shapeshifting;
        Main.ShapeshiftTarget[shapeshifter.PlayerId] = target.PlayerId;

        if (!AmongUsClient.Instance.AmHost) return true;

        if (!shapeshifting)
        {
            Camouflage.RpcSetSkin(shapeshifter);
        }
        else
        {
        }

        if (false && false)
            {}

        var isSSneeded = shapeshifter.IsAlive();

        if (true && !GameStates.IsVoting && isSSneeded)
            isSSneeded = Main.PlayerStates[shapeshifter.PlayerId].Role.OnShapeshift(shapeshifter, target, shapeshifting);

        bool forceCancel = role.ForceCancelShapeshift() || !shapeshifter.IsAlive();

        if (false && false && shapeshifter.GetRoleTypes() != RoleTypes.Shapeshifter)
        {
            forceCancel = true;
            isSSneeded = false;
        }

        bool shouldCancel = Options.DisableShapeshiftAnimations.GetBool();
        bool shouldAlwaysCancel = shouldCancel && Options.DisableAllShapeshiftAnimations.GetBool();
        bool doSSwithoutAnim = isSSneeded && shouldAlwaysCancel;

        doSSwithoutAnim |= isSSneeded && role.IsNoAnimationShifter();
        isSSneeded &= !shouldAlwaysCancel;
        forceCancel |= shouldAlwaysCancel;
        isSSneeded &= !doSSwithoutAnim;

        // Forced rewriting in case the name cannot be corrected due to the timing of unshifting being off.
        if (!shapeshifting && !shapeshifter.Is(CustomRoles.Glitch) && isSSneeded)
            LateTask.New(() => Main.Instance.StartCoroutine(NotifyEveryoneAsync()), 1.2f, "ShapeShiftNotify");

        if (!(shapeshifting && doSSwithoutAnim) && !isSSneeded && true && true && true)
            LateTask.New(shapeshifter.RpcResetAbilityCooldown, 0.01f, log: false);

        if (!isSSneeded)
        {
            if (!doSSwithoutAnim) Main.CheckShapeshift[shapeshifter.PlayerId] = false;
            shapeshifter.RpcRejectShapeshift();
            NotifyRoles(SpecifySeer: shapeshifter, SpecifyTarget: shapeshifter);
        }

        if (doSSwithoutAnim)
        {
            shapeshifter.RpcShapeshift(target, false);
            return false;
        }


        bool animated = isSSneeded || !shouldCancel && !forceCancel || !shapeshifting && !shouldAlwaysCancel;
        Statistics.OnShapeshift(shapeshifter, shapeshifting, animated);
        return animated;
    }

    // Tasks that should run when someone performs a shapeshift (with the egg animation) should be here.
    public static void Prefix(PlayerControl __instance, [HarmonyArgument(0)] PlayerControl target, [HarmonyArgument(1)] bool shouldAnimate)
    {
        if (!Main.ProcessShapeshifts || !GameStates.IsInTask || !__instance || !target) return;

        if (AmongUsClient.Instance.AmHost && shouldAnimate)
        {
            LateTask.New(() =>
            {
                if (!__instance || !target) return;
                if (ReportDeadBodyPatch.MeetingStarted || GameStates.IsMeeting) return;

                __instance.RpcSetName(Main.AllPlayerNames[target.PlayerId]);
                NotifyRoles(SpecifyTarget: __instance, NoCache: true);
            }, 1.2f, "ShapeshiftPatch - Force Name");
        }

        bool shapeshifting = __instance.PlayerId != target.PlayerId;

        foreach (PlayerControl pc in Main.CachedAlivePlayerControls())
        {
            PlainShipRoom plainShipRoom = pc.GetPlainShipRoom();
            string room = GetString(plainShipRoom ? plainShipRoom.RoomId.ToString() : "Outside");
            if (pc.Is(CustomRoles.Shiftguard)) pc.Notify($"[<#00ffa5>{room}</color>] {GetString(shapeshifting ? "ShiftguardNotifySS" : "ShiftguardNotifyUnshift")}");

            switch (Main.PlayerStates[pc.PlayerId].Role)
            {
            }
        }
    }

    public static void Postfix(PlayerControl __instance)
    {
        // Set CNO name visible for modded clients after shapeshift
        if (__instance.PlayerId >= 254)
            __instance.transform.Find("Names").Find("NameText_TMP").gameObject.SetActive(true);
    }
}

[HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.RpcShapeshift))]
internal static class RpcShapeshiftPatch
{
    public static void Postfix(PlayerControl __instance, [HarmonyArgument(0)] PlayerControl target, [HarmonyArgument(1)] bool shouldAnimate)
    {
        Main.CheckShapeshift[__instance.PlayerId] = __instance.PlayerId != target.PlayerId;
        Main.ShapeshiftIsAnimated[__instance.PlayerId] = shouldAnimate;

        if (__instance.Is(CustomRoles.Morphling) && __instance.IsNonHostModdedClient())
            SendRPC(CustomRPC.SyncRoleData, __instance.PlayerId, __instance.PlayerId, Main.CheckShapeshift[__instance.PlayerId]);
    }
}

[HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.ReportDeadBody))]
internal static class ReportDeadBodyPatch
{
    public static HashSet<byte> AlreadyReportedBodies = [];
    public static readonly Dictionary<byte, bool> CanReport = [];
    public static readonly Dictionary<byte, List<NetworkedPlayerInfo>> WaitReport = [];
    public static bool MeetingStarted;

    public static bool Prefix(PlayerControl __instance, [HarmonyArgument(0)] NetworkedPlayerInfo target)
    {
        if (GameStates.IsMeeting || MeetingStarted) return false;
        if (Options.DisableMeeting.GetBool()) return false;
        if (Options.CurrentGameMode != CustomGameMode.Standard) return false;
        if (Options.DisableReportWhenCC.GetBool() && Camouflage.IsCamouflage) return false;
        if (target && AlreadyReportedBodies.Contains(target.PlayerId)) return false;

        if (AmongUsClient.Instance.AmHost && (!CanReport[__instance.PlayerId] || __instance.IsRoleBlocked()))
        {
            WaitReport[__instance.PlayerId].Add(target);
            Logger.Warn($"{__instance.GetNameWithRole()}: Reporting is currently prohibited, so we will wait until it becomes possible.", "ReportDeadBody");
            return false;
        }

        Logger.Info($"{__instance.GetNameWithRole()} => {target?.Object?.GetNameWithRole() ?? "null"}", "ReportDeadBody");

        try
        {
            foreach (KeyValuePair<byte, PlayerState> kvp in Main.PlayerStates)
                kvp.Value.LastRoom = GetPlayerById(kvp.Key)?.GetPlainShipRoom();
        }
        catch (Exception e) { ThrowException(e); }

        if (!AmongUsClient.Instance.AmHost) return true;

        try
        {
            // If the caller is dead, this process will cancel the meeting, so stop here.
            if (__instance.Data.IsDead || !__instance.IsAlive()) return false;

            //=============================================
            // Next, check whether this meeting is allowed
            //=============================================

            if (!target && Main.NumEmergencyMeetingsUsed.TryGetValue(__instance.PlayerId, out int used))
            {
                if (used >= Options.NumEmergencyMeetings.GetInt())
                {
                    Notify("NoMoreEmergencyMeetingsLeft");
                    return false;
                }

                Main.NumEmergencyMeetingsUsed[__instance.PlayerId]++;
            }

            PlayerControl killer = target?.Object?.GetRealKiller();
            CustomRoles? killerRole = killer?.GetCustomRole();

            if (!target)
            {
                if (IsAnySabotageActive())
                {
                    Notify("CannotCallEmergencyMeetingWhileSabotage");
                    return false;
                }
                
                if (__instance.Is(CustomRoles.Jester) && !Jester.JesterCanUseButton.GetBool())
                {
                    Notify("JesterCannotCallEmergencyMeeting");
                    return false;
                }

                if (__instance.Is(CustomRoles.Swapper) && true)
                {
                    Notify("SwapperCannotCallEmergencyMeeting");
                    return false;
                }

                if (__instance.Is(CustomRoles.Adrenaline) && true)
                {
                    Notify("AdrenalineCannotCallEmergencyMeeting");
                    return false;
                }

                {return false; // Player dies, no notify needed
} // Player dies, no notify needed
            }

            {return false; // Player dies, no notify needed
} // Player dies, no notify needed

            if (target)
            {
                if (false && false
                    || false
                    || killer && killer.Is(CustomRoles.Goddess)
                    || Main.PlayerStates[target.PlayerId].deathReason == PlayerState.DeathReason.Gambled
                    || killerRole == CustomRoles.Scavenger
                    || Cleaner.CleanerBodies.Contains(target.PlayerId))
                {
                    Notify("UnreportableBody");
                    return false;
                }


                if (true ||
                    !Altruist.OnAnyoneCheckReportDeadBody(__instance, target) ||
                    true)
                {
                    Notify("PlayerWasRevived");
                    return false;
                }

                {
                    Notify("QuarryTarget");
                    return false;
                }

                {return false; // Player dies, no notify needed
} // Player dies, no notify needed
                {return false; // Player dies, no notify needed
} // Player dies, no notify needed

                {
                    if (__instance.AmOwner)
                        Achievements.Type.Hypnosis.CompleteAfterGameEnd();

                    Notify("HypnosisNoMeeting");
                    return false;
                }

                {
                    Notify("SummonedPlayerAlive");
                    return false;
                }

                {return false; // Player dies, no notify needed
} // Player dies, no notify needed

                PlayerControl tpc = target.Object;

                if (!Main.PlayerStates[__instance.PlayerId].Role.CheckReportDeadBody(__instance, target, killer)) return false;

                if (__instance.Is(CustomRoles.Unlucky) && (!tpc || !tpc.Is(CustomRoles.Bait)))
                {
                    if (IRandom.Instance.Next(0, 100) < Options.UnluckyReportSuicideChance.GetInt())
                    {
                        __instance.Suicide();
                        return false;
                    }
                }

                if (tpc.Is(CustomRoles.Disregarded))
                {
                    Notify("TargetDisregarded");
                    return false;
                }

                if (__instance.Is(CustomRoles.Oblivious))
                {
                    Notify("AmOblivious");
                    return false;
                }
            }

            if (Options.SyncButtonMode.GetBool() && !target)
            {
                Logger.Info($"Max buttons: {Options.SyncedButtonCount.GetInt()}, used: {Options.UsedButtonCount}", "ReportDeadBody");

                if (Options.SyncedButtonCount.GetFloat() <= Options.UsedButtonCount)
                {
                    Logger.Info("The ship has no more emergency meetings left", "ReportDeadBody");
                    Notify("ShipHasNoMoreMeetingsLeft");
                    return false;
                }

                Options.UsedButtonCount++;

                if (Math.Abs(Options.SyncedButtonCount.GetFloat() - Options.UsedButtonCount) < 0.5f)
                    Logger.Info("This was the last allowed emergency meeting", "ReportDeadBody");
            }
        }
        catch (Exception e) { ThrowException(e); }

        AfterReportTasks(__instance, target);

        return true;

        void Notify(string str) => __instance.Notify(ColorString(Color.yellow, GetString("CheckReportFail") + GetString(str)), 15f);
    }

    public static void AfterReportTasks(PlayerControl player, NetworkedPlayerInfo target)
    {
        //=============================================================================================
        //    Hereinafter, it is confirmed that the meeting is allowed, and the meeting will start.
        //=============================================================================================

        if (MeetingStarted) return;
        MeetingStarted = true;
        LateTask.New(() => MeetingStarted = false, 1f, "ResetMeetingStarted");

        if (ClientControlGUI.HudHidden)
        {
            ClientControlGUI.HudHidden = false;
            if (HudManager.InstanceExists)
                HudManager.Instance.gameObject.SetActive(true);
        }

        if (!SubmergedCompatibility.IsSubmerged())
        {
            try
            {
                Main.PlayerStates.Values.DoIf(x => !x.IsDead, x =>
                {
                    x.IsBlackOut = true;
                    if (x.Player) x.Player.MarkDirtySettings();
                });
                PlayerGameOptionsSender.SendAllImmediately();
            }
            catch (Exception e) { ThrowException(e); }
        }
        
        LateTask.New(() =>
        {
            Main.PlayerStates.Values.DoIf(x => x.IsBlackOut, x =>
            {
                try
                {
                    x.IsBlackOut = false;
                    if (x.Player) x.Player.MarkDirtySettings();
                }
                catch (Exception e) { ThrowException(e); }
            });
        }, 15f, "RemoveBlackout");
        
        if (Main.GameTimer.IsRunning && !Options.GameTimeLimitRunsDuringMeetings.GetBool())
            Main.GameTimer.Stop();
        
        foreach (CustomNetObject cno in CustomNetObject.AllObjects)
        {
            try
            {
                MessageWriter writer = AmongUsClient.Instance.StartRpcImmediately(cno.playerControl.NetId, (byte)RpcCalls.Shapeshift, SendOption.Reliable);
                writer.WriteNetObject(cno.playerControl);
                writer.Write(false);
                AmongUsClient.Instance.FinishRpcImmediately(writer);
            }
            catch (Exception e) { ThrowException(e); }
        }
        
        LateTask.New(() =>
        {
            for (var index = CustomNetObject.AllObjects.Count - 1; index >= 0; index--)
            {
                try { CustomNetObject.AllObjects[index]?.OnMeeting(); }
                catch (Exception e) { ThrowException(e); }
            }
        }, 5f, "CNO OnMeeting");

        if (HudManager.InstanceExists) HudManager.Instance.SetRolePanelOpen(false);

        GameEndChecker.ShouldNotCheck = false;

        try
        {
            if (Options.CurrentGameMode == CustomGameMode.Standard)
            {
                foreach (byte id in Main.DiedThisRound)
                {
                    PlayerControl receiver = id.GetPlayer();
                    if (!receiver) continue;

                    PlayerControl killer = receiver.GetRealKiller();
                    if (!killer) continue;

                    LateTask.New(() => SendMessage("\n", receiver.PlayerId, string.Format(GetString("DeathCommand"), killer.PlayerId.ColoredPlayerName(), (killer.Is(CustomRoles.Bloodlust) ? $"{CustomRoles.Bloodlust.ToColoredString()} " : string.Empty) + killer.GetCustomRole().ToColoredString()), importance: MessageImportance.Low), 13f);
                }
            }
        }
        catch (Exception e) { ThrowException(e); }

        Main.DiedThisRound = [];

        try { Main.EnumerateAlivePlayerControls().DoIf(x => x.Is(CustomRoles.Lazy), x =>
        {
        }); }
        catch (Exception e) { ThrowException(e); }

        try
        {
            if (false && Main.LoversPlayers.Count > 0)
            {
                if (GameStates.CurrentServerType != GameStates.ServerType.Vanilla)
                    ChatManager.ClearChat(Main.CachedAlivePlayerControls().FindAll(x => !Main.LoversPlayers.Exists(l => l.PlayerId == x.PlayerId)));
                else
                    ChatManager.ClearChat();
            }
        }
        catch (Exception e) { ThrowException(e); }

        CustomSabotage.Reset();

        try
        {
            if (!target)
            {
                switch (Main.PlayerStates[player.PlayerId].Role)
                {
                    case Mayor:
                        Mayor.MayorUsedButtonCount[player.PlayerId]++;
                        break;
                }
            }
            else
            {
                PlayerControl tpc = target.Object;

                if (tpc && !tpc.IsAlive())
                {
                    if (player.Is(CustomRoles.Forensic) && player.PlayerId != target.PlayerId)
                        {}
                    else if (player.Is(CustomRoles.Sleuth) && player.PlayerId != target.PlayerId)
                    {
                        string msg = string.Format(GetString("SleuthMsg"), tpc.GetRealName(), tpc.GetDisplayRoleName());
                        Main.SleuthMsgs[player.PlayerId] = msg;
                    }
                }
            
                if (player.Is(CustomRoles.Looter))
                    tpc.GetCustomSubRoles().FindAll(x => !player.Is(x) && !x.IsGhostRole() && !x.IsNotAssignableMidGame() && CustomRolesHelper.CheckAddonConflict(x, player)).ForEach(x => player.RpcSetCustomRole(x));

                if (player.Is(CustomRoles.Absorber))
                {
                    float uses = tpc.GetAbilityUseLimit();

                    if (!float.IsNaN(uses) && uses > 0f)
                    {
                        if (uses < 1f)
                        {
                            player.RpcIncreaseAbilityUseLimitBy(uses);
                            tpc.SetAbilityUseLimit(0f);
                        }
                        else
                        {
                            player.RpcIncreaseAbilityUseLimitBy(1f);
                            tpc.RpcRemoveAbilityUse();
                        }
                    }
                }
            }

            if (Main.IsLoversDead && false)
            {
                PlayerControl aliveLover = Main.LoversPlayers.Find(x => x && x.IsAlive());

                if (aliveLover)
                {
                }
            }
        }
        catch (Exception e) { ThrowException(e); }

        foreach (PlayerControl pc in Main.CachedAllPlayerControls())
        {
            try
            {
                if (Main.CheckShapeshift.ContainsKey(pc.PlayerId) && true)
                    Camouflage.RpcSetSkin(pc, revertToDefault: true);

                if (Main.CurrentMap == MapNames.Fungle && (pc.IsMushroomMixupActive() || IsActive(SystemTypes.MushroomMixupSabotage)))
                    pc.FixMixedUpOutfit();
            
                if (Main.Invisible.Contains(pc.PlayerId))
                    LateTask.New(() => pc.RpcMakeVisible(), 1f, log: false);

                // Fix name when LateTask "Shapeshift Patch - Force Name" was not revert name back before meeting started
                if (pc.IsShifted() && Main.ShapeshiftIsAnimated.GetValueOrDefault(pc.PlayerId))
                {
                    Logger.Info($"Revert name back for shifted player: {player.GetNameWithRole()}", "ReportDeadBody");
                    pc.RpcSetName(Main.AllPlayerNames[pc.PlayerId]);
                }

                // PhantomRolePatch.OnReportDeadBody(pc);
            }
            catch (Exception e) { ThrowException(e); }
        }

        EAC.TimeSinceLastTaskCompletion.Clear();

        try
        {
        }
        catch (Exception e) { ThrowException(e); }

        Main.LastVotedPlayerInfo = null;
        Arsonist.ArsonistTimer.Clear();

        foreach (PlayerState state in Main.PlayerStates.Values)
        {
            try
            {
                if (state.Role.IsEnable)
                    state.Role.OnReportDeadBody();
            }
            catch (Exception e) { ThrowException(e); }
        }

        Main.AbilityCD.Clear();
        SendRPC(CustomRPC.SyncAbilityCD, 2);

        try
        {
            if (player.Is(CustomRoles.Damocles)) {}

            if (player.Is(CustomRoles.Stressed)) {}
        }
        catch (Exception e) { ThrowException(e); }

        MeetingTimeManager.OnReportDeadBody();

        NameNotifyManager.Reset();
        NotifyRoles(ForMeeting: true, ForceLoop: true, CamouflageIsForMeeting: true, GuesserIsForMeeting: true);

        try
        {
            Main.ProcessShapeshifts = false;

            foreach (PlayerControl pc in Main.EnumeratePlayerControls())
            {
                try
                {
                    if (pc.IsAlive())
                    {
                        if (Camouflage.IsCamouflage && true && true)
                            Camouflage.RpcSetSkin(pc, revertToDefault: true, forceRevert: true);

                        if (Main.CheckShapeshift.ContainsKey(pc.PlayerId))
                            pc.RpcShapeshift(pc, false);

                        if (pc.Is(CustomRoles.Truant))
                            Main.AllPlayerSpeed[pc.PlayerId] = Main.MinSpeed;
                    }
                    else if (!pc.Data.IsDead && (!pc.AmOwner || !TempReviveHostRunning))
                        pc.RpcExileV2();
                }
                catch (Exception e) { ThrowException(e); }
            }

            RPCHandlerPatch.RemoveExpiredWhiteList();

            Camouflage.CamoTimesThisRound = 0;

            NumSnapToCallsThisRound = 0;

            if (HudManagerPatch.AchievementUnlockedText == string.Empty)
                HudManagerPatch.ClearLowerInfoText();

            Logger.Info("AfterReportTasks finished", "ReportDeadBody");
        }
        catch (Exception e) { ThrowException(e); }
    }
}

//[HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.FixedUpdate))]
internal static class FixedUpdatePatch
{
    private static readonly StringBuilder Mark = new(20);
    private static readonly StringBuilder Suffix = new();
    private static int LevelKickBufferTime = 10;
    private static readonly Dictionary<byte, int> DeadBufferTime = [];
    private static readonly Dictionary<byte, long> LastUpdate = [];
    private static readonly Dictionary<byte, long> LastAddAbilityTime = [];
    private static readonly List<string> AdditionalSuffixes = [];
    private static long LastErrorTS;

    public static void Postfix(PlayerControl __instance, bool lowLoad)
    {
        try
        {
            if (__instance.PlayerId >= 254) return;

            CheckMurderPatch.Update(__instance.PlayerId);

            if (AmongUsClient.Instance.AmHost && __instance.AmOwner)
                CustomNetObject.FixedUpdate();

            byte id = __instance.PlayerId;

            if (AmongUsClient.Instance.AmHost && GameStates.IsInTask && ReportDeadBodyPatch.CanReport[id] && !id.IsPlayerRoleBlocked() && __instance.IsAlive() && ReportDeadBodyPatch.WaitReport[id].Count > 0)
            {
                NetworkedPlayerInfo info = ReportDeadBodyPatch.WaitReport[id][0];
                ReportDeadBodyPatch.WaitReport[id].Clear();
                Logger.Info($"{__instance.GetNameWithRole()}: Now that it is possible to report, we will process the report.", "ReportDeadBody");
                __instance.ReportDeadBody(info);
            }

            if (AmongUsClient.Instance.AmHost)
            {
                if (GhostRolesManager.AssignedGhostRoles.TryGetValue(id, out (CustomRoles Role, IGhostRole Instance) ghostRole))
                {
                    switch (ghostRole.Instance)
                    {
                    }
                }
                else if (!Main.HasJustStarted && GameStates.IsInTask && !ExileController.Instance && !ReportDeadBodyPatch.MeetingStarted && GhostRolesManager.ShouldHaveGhostRole(__instance))
                    GhostRolesManager.AssignGhostRole(__instance);
            }

            if (GameStates.InGame && Options.DontUpdateDeadPlayers.GetBool() && !(__instance.IsHost() && __instance.AmOwner) && !__instance.IsAlive() && !__instance.GetCustomRole().NeedsUpdateAfterDeath() && !__instance.HasAbilityCD() && Options.CurrentGameMode is not CustomGameMode.RoomRush and not CustomGameMode.Quiz)
            {
                int buffer = Options.DeepLowLoad.GetBool() ? 150 : 60;
                DeadBufferTime.TryAdd(id, buffer);
                DeadBufferTime[id]--;
                if (DeadBufferTime[id] > 0) return;
                DeadBufferTime[id] = buffer;
            }

#if IL2CPP
            if (!lowLoad && AmongUsClient.Instance.AmHost && Main.HasPerfectComms)
                PerfectCommsVoiceIntegration.CheckMuteStateChange(__instance);
#endif
        }
        catch (Exception e) { ThrowException(e); }

        try { DoPostfix(__instance, lowLoad); }
        catch (Exception ex)
        {
            if (OnGameJoinedPatch.JoiningGame && ex is NullReferenceException) return;
            
            long now = TimeStamp;
            string nameWithRole = __instance.GetNameWithRole();
            if (string.IsNullOrWhiteSpace(nameWithRole)) return;

            if (LastErrorTS != now)
            {
                Logger.Error($"Error for {nameWithRole}:", "FixedUpdatePatch");
                ThrowException(ex);
                LastErrorTS = now;
                return;
            }

            Logger.Error($"Error for {nameWithRole}: {ex}", "FixedUpdatePatch");
        }
    }

    private static void DoPostfix(PlayerControl player, bool lowLoad)
    {
        byte playerId = player.PlayerId;
        byte lpId = PlayerControl.LocalPlayer.PlayerId;
        bool self = playerId == lpId; // Updates that are independent of the player are only executed for the local player.

        bool inTask = GameStates.IsInTask;
        bool isInGame = GameStates.IsInGame;
        bool isLobby = GameStates.IsLobby;
        bool alive = player.IsAlive();

        var playerState = Main.PlayerStates.GetValueOrDefault(playerId);
        var localPlayerState = Main.PlayerStates.GetValueOrDefault(lpId);

        if (self)
        {
            if (NumSnapToCallsThisRound > 80 && !lowLoad)
                NumSnapToCallsThisRound = 80;
            
            Zoom.OnFixedUpdate();
            TextBoxPatch.CheckChatOpen();

            if (!isLobby)
            {
                CustomSabotage.UpdateAll();
                NameNotifyManager.OnFixedUpdate();
            }
        }

        if (!lowLoad)
        {
            TargetArrow.OnFixedUpdate(player);
            LocateArrow.OnFixedUpdate(player);

            if (AmongUsClient.Instance.AmHost)
            {
                Camouflage.OnFixedUpdate(player);

                if (self && Options.CurrentGameMode is CustomGameMode.Standard or CustomGameMode.FFA or CustomGameMode.CaptureTheFlag or CustomGameMode.NaturalDisasters or CustomGameMode.Snowdown && IntroCutsceneDestroyPatch.IntroDestroyTS + 20 == TimeStamp)
                    NotifyRoles();
            }
        }

        long now = TimeStamp;

        if (AmongUsClient.Instance.AmHost)
        {
            AFKDetector.OnFixedUpdate(player);

            if (isLobby && (ModUpdater.HasUpdate && ModUpdater.ForceUpdate || ModUpdater.IsBroken || !Main.AllowPublicRoom) && AmongUsClient.Instance.IsGamePublic)
                AmongUsClient.Instance.ChangeGamePublic(false);

            // Kick low-level people
            if (!lowLoad && isLobby && !player.AmOwner && Options.KickLowLevelPlayer.GetInt() != 0 && (
                player.Data.PlayerLevel != 0 && player.Data.PlayerLevel < Options.KickLowLevelPlayer.GetInt() ||
                player.Data.FriendCode == string.Empty
            ))
            {
                LevelKickBufferTime--;

                if (LevelKickBufferTime <= 0)
                {
                    LevelKickBufferTime = 20;

                    if (player.GetClient().ProductUserId != "")
                    {
                        string hashedPuid = player.GetClient().GetHashedPuid();
                        if (!BanManager.TempBanWhiteList.Contains(hashedPuid)) BanManager.TempBanWhiteList.Add(hashedPuid);
                    }

                    if (!Main.EnumeratePlayerControls().All(x => x.Data.PlayerLevel <= 1))
                    {
                        string msg = string.Format(GetString("KickBecauseLowLevel"), player.GetRealName().RemoveHtmlTags());
                        Logger.SendInGame(msg, Color.yellow);
                        AmongUsClient.Instance.KickPlayer(player.OwnerId, true);
                        Logger.Info(msg, "Low Level Temp Ban");
                    }
                }
            }

            if (!isLobby)
            {
                if (player.Is(CustomRoles.Spurt) && !Mathf.Approximately(Main.AllPlayerSpeed[playerId], Options.PlayerSpeed.GetFloat()) && !inTask && !GameStates.IsMeeting) // fix ludicrous bug
                {
                    Main.AllPlayerSpeed[playerId] = Options.PlayerSpeed.GetFloat();
                    player.MarkDirtySettings();
                }

                if (!Main.KillTimers.TryAdd(playerId, 10f) && (!player.inVent || player.Is(CustomRoles.Haste)) && Main.KillTimers[playerId] > 0)
                    Main.KillTimers[playerId] -= Time.fixedDeltaTime;

                if (self)
                {
                    if (false && inTask && !lowLoad && false)
                        {}
                }

                if (!lowLoad && player.IsModdedClient() && player.Is(CustomRoles.Haste))
                    player.ForceKillTimerContinue = true;

                if (DoubleTrigger.FirstTriggerTimer.Count > 0)
                    DoubleTrigger.OnFixedUpdate(player);

                SabotageSystemTypeUpdateSystemPatch.SabotageDoubleTrigger.Update(Time.deltaTime);

                if (playerState.Role.IsEnable)
                    playerState.Role.OnFixedUpdate(player);

                if (inTask && player.Is(CustomRoles.PlagueBearer) && false)
                {
                    player.RpcSetCustomRole(CustomRoles.Pestilence);
                    player.Notify(GetString("PlagueBearerToPestilence"));
                    player.RpcGuardAndKill(player);

                    playerState.SubRoles
                        .FindAll(x => x is CustomRoles.Fragile or CustomRoles.Unbound or CustomRoles.Diseased or CustomRoles.Antidote or CustomRoles.Beartrap or CustomRoles.Youtuber or CustomRoles.Lucky or CustomRoles.Onbound or CustomRoles.Allergic or CustomRoles.Asthmatic or CustomRoles.Bewilder or CustomRoles.Compelled or CustomRoles.Unlucky or CustomRoles.Bait)
                        .ForEach(playerState.RemoveSubRole);

                    {}

                    player.SetKillCooldown(5f);
                }

                bool checkPos = inTask && !ExileController.Instance && !AntiBlackout.SkipTasks && alive && true && Main.IntroDestroyed;

                if (checkPos)
                {
                }

                foreach (PlayerState state in Main.PlayerStates.Values)
                {
                    if (!state.Role.IsEnable) continue;

                    if (checkPos) state.Role.OnCheckPlayerPosition(player);
                    state.Role.OnGlobalFixedUpdate(player, lowLoad);
                }

                if (!lowLoad && inTask && alive && playerState != null)
                {
                    List<CustomRoles> subRoles = playerState.SubRoles;

                    if (subRoles.Contains(CustomRoles.Dynamo)) {}
                    if (subRoles.Contains(CustomRoles.Spurt)) {}
                    if (subRoles.Contains(CustomRoles.Damocles)) {}
                    if (subRoles.Contains(CustomRoles.Stressed)) {}
                    if (subRoles.Contains(CustomRoles.Disco)) {}
                    if (subRoles.Contains(CustomRoles.Clumsy)) {}
                    if (subRoles.Contains(CustomRoles.Sonar)) {}
                    if (subRoles.Contains(CustomRoles.Sleep)) {}
                    if (subRoles.Contains(CustomRoles.Introvert)) {}
                    if (subRoles.Contains(CustomRoles.Allergic)) {}
                    if (subRoles.Contains(CustomRoles.Entombed)) {}
                }
                
                if (inTask && alive && !lowLoad)
                    {}

                if (!lowLoad && inTask && (!LastUpdate.TryGetValue(playerId, out long lastPetNotify) || lastPetNotify < now))
                {
                    if (Main.AbilityCD.TryGetValue(playerId, out (long StartTimeStamp, int TotalCooldown) timer))
                    {
                        SendOption sendOption = SendOption.None;
                        
                        if (timer.StartTimeStamp + timer.TotalCooldown < now || !alive && !player.HasGhostRole())
                        {
                            player.RemoveAbilityCD();
                            sendOption = SendOption.Reliable;
                        }

                        long remaining = timer.TotalCooldown - (now - timer.StartTimeStamp);
                        
                        if (!player.IsModdedClient() && remaining <= 30)
                        {
                            if (remaining % 10 == 0 || remaining == 5) sendOption = SendOption.Reliable;
                            NotifyRoles(SpecifySeer: player, SpecifyTarget: player, SendOption: sendOption);
                        }

                        LastUpdate[playerId] = now;
                    }
                }

                if (!lowLoad) {}

                RoleBlockManager.OnFixedUpdate(player);
            }
        }

        if (!lowLoad)
        {
            // Ability Use Gain every 5 seconds
            if (inTask && alive && playerState.TaskState.IsTaskFinished && (!LastAddAbilityTime.TryGetValue(playerId, out long ts) || ts + 5 < now))
            {
                LastAddAbilityTime[playerId] = now;
                AddExtraAbilityUsesOnFinishedTasks(player);
            }

            if (AmongUsClient.Instance.AmHost && inTask && alive && Options.LadderDeath.GetBool())
                FallFromLadder.FixedUpdate(player);

            if (inTask && Options.DisableDevices.GetBool())
                DisableDevice.FixedUpdate(player);

            if (!Main.DoBlockNameChange && ApplySuffix(player, out var name))
                player.RpcSetName(name);
        }

        if (GameStates.IsEnded || !Main.IntroDestroyed || GameStates.IsMeeting || ExileController.Instance || AntiBlackout.SkipTasks) return;

        bool shouldUpdateRegardlessOfLowLoad = self && GameStates.InGame && PlayerControl.LocalPlayer.IsAlive() && (PlayerControl.AllPlayerControls.Count > 30 && PerSecondUpdateScheduler.ShouldRunUpdate() && Options.CurrentGameMode is CustomGameMode.StopAndGo or CustomGameMode.HotPotato or CustomGameMode.Speedrun or CustomGameMode.RoomRush or CustomGameMode.KingOfTheZones or CustomGameMode.Quiz or CustomGameMode.Mingle || DirtyName.Remove(lpId));

        if (lowLoad && !shouldUpdateRegardlessOfLowLoad) return;

        if (isLobby && !player.AmOwner)
        {
            if (Main.PlayerVersion.TryGetValue(playerId, out PlayerVersion ver))
            {
                if (Main.ForkId != ver.forkId)
                    player.cosmetics.nameText.text = $"<color=#ff0000><size=1.4>{ver.forkId}</size>\n{player.name}</color>";
                else if (Main.Version.CompareTo(ver.version) == 0)
                    player.cosmetics.nameText.text = ver.tag == $"{ThisAssembly.Git.Commit}({ThisAssembly.Git.Branch})" ? Main.ShowModdedClientText.Value ? $"<color=#00a5ff><size=1.4>{GetString("ModdedClient")}</size>\n{player.name}</color>" : $"<color=#00a5ff>{player.name}</color>" : $"<color=#ffff00><size=1.4>{ver.tag}</size>\n{player.name}</color>";
                else
                    player.cosmetics.nameText.text = $"<color=#ff0000><size=1.4>v{ver.version}</size>\n{player.name}</color>";
            }
            else
                player.cosmetics.nameText.text = Main.ShowPlayerInfoInLobby.Value && !player.AmOwner ? $"<#888888><size=1.2>{player.GetClient().PlatformData.Platform} | {player.FriendCode} | {player.GetClient().GetHashedPuid()}</size></color>\n{player.Data?.PlayerName}" : player.Data?.PlayerName;
        }

        if (isInGame)
        {
            if (!AmongUsClient.Instance.AmHost && Options.CurrentGameMode != CustomGameMode.Standard) return;

            bool shouldSeeTargetAddons = self || PlayerControl.LocalPlayer.Is(Team.Impostor) && player.Is(Team.Impostor);

            string roleText;
            bool hideRoleText = false;

            if (Options.CurrentGameMode is not CustomGameMode.Standard and not CustomGameMode.HideAndSeek || !IsRoleTextEnabled(player))
            {
                roleText = string.Empty;
                hideRoleText = true;
            }
            else
            {
                (string, Color) roleTextData = GetRoleText(lpId, playerId, seeTargetBetrayalAddons: shouldSeeTargetAddons);
                roleText = ColorString(roleTextData.Item2, roleTextData.Item1);
            }

            if (!hideRoleText && PlayerControl.LocalPlayer.IsAlive() && false && PlayerControl.LocalPlayer.IsRevealedPlayer(player) && player.Is(CustomRoles.Trickster))
            {
            }

            string progressText = GetProgressText(player);

            if (progressText.RemoveHtmlTags().Length > 25 && Main.VisibleTasksCount)
                progressText = $"\n{progressText}";

            bool stopandgo = Options.CurrentGameMode == CustomGameMode.StopAndGo;

            if (!hideRoleText && Main.VisibleTasksCount)
            {
                if (stopandgo) roleText = roleText.Insert(0, progressText);
                else roleText += progressText;
            }

            PlayerControl seer = PlayerControl.LocalPlayer;
            PlayerControl target = player;

            if (target.Is(CustomRoles.Car))
            {
                return;
            }

            if (false)
            {
                return;
            }

            Mark.Clear();
            Suffix.Clear();

            string realName = target.GetRealName();
            
            if (ApplySuffix(player, out var formattedName))
                realName = formattedName;

            if (target.Is(CustomRoles.BananaMan))
                realName = realName.Insert(0, $"{GetString("Prefix.BananaMan")} ");

            if (!self && false)
                realName = string.Empty;

            if (target.AmOwner && inTask)
            {
                if (target.Is(CustomRoles.Arsonist) && target.IsDouseDone())
                    realName = CustomRoles.Arsonist.ColoredTextByRole(GetString(Options.UsePets.GetBool() ? "PetToWin" : "EnterVentToWin"));
                else if (target.Is(CustomRoles.Revolutionist) && false) {}

                switch (Options.CurrentGameMode)
                {
                    case CustomGameMode.BedWars when self:
                    case CustomGameMode.Quiz when self:
                        realName = string.Empty;
                        break;
                }

                if (Options.CurrentGameMode != CustomGameMode.BedWars && NameNotifyManager.GetNameNotify(target, out string name) && name.Length > 0)
                    realName = name;
            }

            // Name Color Manager
            realName = realName.ApplyNameColorData(seer, target, false);

            Suffix.Append(BuildSuffix(seer, target, meeting: GameStates.IsMeeting));

            AdditionalSuffixes.Clear();

            if (self) AdditionalSuffixes.Add(CustomTeamManager.GetSuffix(seer));

            AdditionalSuffixes.Add(AFKDetector.GetSuffix(seer, target));
            
            if (!GameStates.IsMeeting && Options.CurrentGameMode == CustomGameMode.Standard && Main.Invisible.Contains(target.PlayerId) && (self && seer.IsAlive() && target.GetCustomRole() is not (CustomRoles.Swooper or CustomRoles.Wraith or CustomRoles.Chameleon) || seer.IsImpostor() && target.IsImpostor()))
                AdditionalSuffixes.Add(ColorString(Palette.White_75Alpha, "\n" + GetString("Invisible")));

            switch (target.GetCustomRole())
            {
                case CustomRoles.Snitch when seer.IsImpostor() && target.Is(CustomRoles.Madmate) && target.GetTaskState().IsTaskFinished:
                    Mark.Append(CustomRoles.Impostor.ColoredTextByRole("★"));
                    break;
                case CustomRoles.Marshall when false && target.GetTaskState().IsTaskFinished:
                    Mark.Append(CustomRoles.Marshall.ColoredTextByRole("★"));
                    break;
                case CustomRoles.SuperStar when Options.EveryOneKnowSuperStar.GetBool():
                    Mark.Append(CustomRoles.SuperStar.ColoredTextByRole("★"));
                    break;
            }

            switch (seer.GetCustomRole())
            {
                case CustomRoles.Lookout when seer.IsAlive() && target.IsAlive():
                    Mark.Append(CustomRoles.Lookout.ColoredTextByRole(" " + target.PlayerId) + " ");
                    break;
                case CustomRoles.Arsonist:
                    if (seer.IsDousedPlayer(target))
                        Mark.Append(CustomRoles.Arsonist.ColoredTextByRole("▲"));
                    else if (
                            Arsonist.CurrentDousingTarget != byte.MaxValue &&
                            Arsonist.CurrentDousingTarget == target.PlayerId
                        )
                        Mark.Append(CustomRoles.Arsonist.ColoredTextByRole("△"));

                    break;
                case CustomRoles.Revolutionist:
                    if (seer.IsDrawPlayer(target))
                        Mark.Append(CustomRoles.Revolutionist.ColoredTextByRole("●"));
                    else if (
                            false &&
                            false
                        )
                        Mark.Append(CustomRoles.Revolutionist.ColoredTextByRole("○"));

                    break;
                case CustomRoles.Investigator:
                    if (false &&
                        false)
                        Mark.Append(CustomRoles.Investigator.ColoredTextByRole("○"));

                    break;
                case CustomRoles.Puppeteer when false && false:
                    Mark.Append(CustomRoles.Impostor.ColoredTextByRole("◆"));
                    break;
                case CustomRoles.Telecommunication when inTask && self:
                    break;
                case CustomRoles.AntiAdminer when inTask && self:
                    break;
            }

            if (target.AmOwner) {}
            Mark.Append(Snitch.GetWarningArrow(seer, target));
            Mark.Append(Snitch.GetWarningMark(seer, target));

            if (!lowLoad)
            {
                for (int i = Main.LoversPlayers.Count - 1; i >= 0; i--)
                {
                    PlayerControl lover = Main.LoversPlayers[i];

                    if (!lover)
                    {
                        Main.LoversPlayers.RemoveAt(i);
                        continue;
                    }

                    if (!Main.HasJustStarted && !lover.Is(CustomRoles.Lovers))
                        lover.RpcSetCustomRole(CustomRoles.Lovers);
                }
            }

            if (Main.LoversPlayers.Exists(x => x.PlayerId == target.PlayerId) && (Main.LoversPlayers.Exists(x => x.PlayerId == lpId) || !seer.IsAlive()))
                Mark.Append(CustomRoles.Lovers.ColoredTextByRole("♥"));

            if (self)
            {
                if (seer.Is(CustomRoles.Asthmatic)) {}
                if (seer.Is(CustomRoles.Sonar)) {}
                if (seer.Is(CustomRoles.Deadlined)) {}
                if (seer.Is(CustomRoles.Allergic)) {}

                if (localPlayerState.Role is CovenBase { HasNecronomicon: true })
                    Mark.Append(" <").Append(Main.CovenColor).Append(">♤</color>");
            }

            switch (Options.CurrentGameMode)
            {
            }

            if (MeetingStates.FirstMeeting && Main.ShieldPlayer == target.FriendCode && !string.IsNullOrWhiteSpace(target.FriendCode) && !self && Options.CurrentGameMode is CustomGameMode.Standard or CustomGameMode.SoloPVP or CustomGameMode.FFA)
                AdditionalSuffixes.Add(GetString("DiedR1Warning"));

            for (int i = AdditionalSuffixes.Count - 1; i >= 0; i--)
            {
                if (string.IsNullOrWhiteSpace(AdditionalSuffixes[i]))
                {
                    AdditionalSuffixes.RemoveAt(i);
                }
            }
            
            if (AdditionalSuffixes.Count > 0)
            {
                if (Suffix.ToString().RemoveHtmlTags().Length > 0 && Suffix[^1] != '\n')
                    Suffix.Append('\n');
                
                Suffix.Append(string.Join('\n', AdditionalSuffixes));
            }

            if (self && IntroCutsceneDestroyPatch.IntroDestroyTS + 20 > TimeStamp && Main.HasPlayedGM.TryGetValue(Options.CurrentGameMode, out HashSet<string> playedFCs) && !playedFCs.Contains(seer.FriendCode))
                Suffix.Append($"\n\n<#ffffff>{GetString($"GameModeTutorial.{Options.CurrentGameMode}")}</color>\n");

            if (!self && Options.CurrentGameMode == CustomGameMode.KingOfTheZones && Main.IntroDestroyed && true)
                realName = EmptyMessage;

            if (!hideRoleText)
            {
                if (!Options.LargerRoleTextSize.GetBool())
                    roleText = $"<size=1.7>{roleText}</size>\n";
                else
                    roleText += "\n";
            }
            else
                roleText = string.Empty;
            
            string suffix = Suffix.ToString().Trim();
            string newLineBeforeSuffix = !(Options.CurrentGameMode == CustomGameMode.BedWars && !self && GameStates.InGame) ? "\n" : " - ";
            bool noRoleText = GameStates.IsLobby || ChatDuringGame() || Options.CurrentGameMode is CustomGameMode.CaptureTheFlag or CustomGameMode.NaturalDisasters or CustomGameMode.RoomRush or CustomGameMode.KingOfTheZones or CustomGameMode.Quiz or CustomGameMode.TheMindGame or CustomGameMode.BedWars or CustomGameMode.Deathrace or CustomGameMode.Mingle or CustomGameMode.Snowdown or CustomGameMode.DoomTag;
            string deathReason = !seer.IsAlive() && seer.KnowDeathReason(target) && !noRoleText ? $"{newLineBeforeSuffix}<size=1.5>『{CustomRoles.Doctor.ColoredTextByRole(GetVitalText(target.PlayerId))}』</size>" : string.Empty;
            
            target.cosmetics.nameText.text = $"{roleText}{realName}{deathReason}{Mark}{newLineBeforeSuffix}{suffix}";

            // Camouflage
            if (Camouflage.IsCamouflage) target.cosmetics.nameText.text = $"<size=0>{target.cosmetics.nameText.text}</size>";
        }
    }

    public static void AddExtraAbilityUsesOnFinishedTasks(PlayerControl player)
    {
        if (Main.HasJustStarted || !player.IsAlive()) return;

        float add = GetSettingNameAndValueForRole(player.GetCustomRole(), "AbilityChargesWhenFinishedTasks");

        if (Math.Abs(add - float.MaxValue) > 0.5f && add > 0)
        {
            if (player.Is(CustomRoles.Bloodlust)) add *= 5;
            if (player.Is(CustomRoles.Composter)) {}
            player.RpcIncreaseAbilityUseLimitBy(add);
        }
    }

    public static void LoversSuicide(byte deathId = 0x7f, bool exile = false, bool force = false, bool guess = false)
    {
        if (Main.LoversPlayers.Count == 0 || Options.CurrentGameMode != CustomGameMode.Standard) return;
        if (false || Main.IsLoversDead || Main.LoversPlayers.FindAll(x => x.IsAlive()).Count != 1 && !force) return;

        PlayerControl partnerPlayer = Main.LoversPlayers.FirstOrDefault(player => player.PlayerId != deathId && player.IsAlive());
        if (!partnerPlayer) return;

        Main.IsLoversDead = true;
        
        if (Main.PlayerStates.TryGetValue(deathId, out var deadState) && deadState.deathReason == PlayerState.DeathReason.Disconnected) return;

        if (false && !exile && !guess) return;

        if (exile)
            CheckForEndVotingPatch.TryAddAfterMeetingDeathPlayers(PlayerState.DeathReason.FollowingSuicide, partnerPlayer.PlayerId);
        else
            partnerPlayer.Suicide(PlayerState.DeathReason.FollowingSuicide);
    }
}

[HarmonyPatch(typeof(Vent), nameof(Vent.ExitVent))]
internal static class ExitVentPatch
{
    public static void Postfix(Vent __instance, [HarmonyArgument(0)] PlayerControl pc)
    {
        Logger.Info($" {pc.GetNameWithRole()}, Vent ID: {__instance.Id} ({__instance.name})", "ExitVent");

        if (pc.AmOwner) LateTask.New(() => HudManager.Instance.SetHudActive(pc, pc.Data.Role, true), 0.1f, log: false);

        if (!AmongUsClient.Instance.AmHost) return;

        if (Main.KillTimers.ContainsKey(pc.PlayerId))
            Main.KillTimers[pc.PlayerId] += 0.5f;

        Main.PlayerStates[pc.PlayerId].Role.OnExitVent(pc, __instance);
        
        LateTask.New(() =>
        {
            if (Options.OverrideVisionInVents.GetBool() && Options.InVentVision.ContainsKey(pc.GetTeam()))
                pc.MarkDirtySettings();
        }, 0.6f);

        if (Options.WhackAMole.GetBool()) LateTask.New(() => pc.TPToRandomVent(), 0.6f, "Whack-A-Mole TP");

        if (!pc.IsModdedClient() && pc.Is(CustomRoles.Haste)) pc.SetKillCooldown(Math.Max(Main.KillTimers[pc.PlayerId], 0.1f));
    }
}

[HarmonyPatch(typeof(Vent), nameof(Vent.EnterVent))]
internal static class EnterVentPatch
{
    public static void Postfix(Vent __instance, [HarmonyArgument(0)] PlayerControl pc)
    {
        Logger.Info($" {pc.GetNameWithRole()}, Vent ID: {__instance.Id} ({__instance.name})", "EnterVent");

        if (pc.AmOwner) LateTask.New(() => HudManager.Instance.SetHudActive(pc, pc.Data.Role, true), 0.1f, log: false);

        if (AmongUsClient.Instance.AmHost && !pc.CanUseVent(__instance.Id) && Options.CurrentGameMode is CustomGameMode.Standard or CustomGameMode.HideAndSeek && !pc.Is(CustomRoles.Nimble) && !pc.Is(CustomRoles.Bloodlust))
        {
            pc.MyPhysics?.RpcBootFromVent(__instance.Id);
            return;
        }

        switch (pc.GetCustomRole())
        {
            case CustomRoles.Mayor when !Options.UsePets.GetBool() && Mayor.MayorUsedButtonCount.TryGetValue(pc.PlayerId, out int count2) && count2 < Mayor.MayorNumOfUseButton.GetInt():
                if (AmongUsClient.Instance.AmHost) pc.MyPhysics?.RpcBootFromVent(__instance.Id);
                pc.ReportDeadBody(null);
                break;
            case CustomRoles.Vector when !AmongUsClient.Instance.AmHost:
                Main.PlayerStates[pc.PlayerId].Role.OnEnterVent(pc, __instance);
                break;
        }

        if (!AmongUsClient.Instance.AmHost) return;

        if (Main.KillTimers.TryGetValue(pc.PlayerId, out var killTimer) && killTimer > 0f)
            Main.KillTimers[pc.PlayerId] += 0.5f;

        CheckInvalidMovementPatch.ExemptedPlayers.Add(pc.PlayerId);

        Main.LastEnteredVent[pc.PlayerId] = __instance;
        Main.LastEnteredVentLocation[pc.PlayerId] = pc.Pos();

        switch (Options.CurrentGameMode)
        {
        }

        if (pc.IsRoleBlocked())
        {
            pc.Notify(BlockedAction.Vent.GetBlockNotify());
            pc.MyPhysics?.RpcExitVent(__instance.Id);
            return;
        }

        if (true || false || false)
        {
            pc.MyPhysics?.RpcExitVent(__instance.Id);
            return;
        }

        if (Penguin.IsVictim(pc))
        {
            pc.MyPhysics?.RpcBootFromVent(__instance.Id);
            return;
        }

        if (false && (true || !pc.IsCrewmate()))
        {
            pc.Notify(GetString("EnteredBlockedVent"));
            pc.MyPhysics?.RpcExitVent(__instance.Id);

            return;
        }

        if (pc.Is(CustomRoles.Circumvent))
            {}

        if (!pc.CanUseVent(__instance.Id) && Options.CurrentGameMode is CustomGameMode.Standard or CustomGameMode.HideAndSeek && !pc.Is(CustomRoles.Nimble) && !pc.Is(CustomRoles.Bloodlust))
            pc.MyPhysics?.RpcExitVent(__instance.Id);

        if (pc.Is(CustomRoles.Unlucky))
        {
            if (IRandom.Instance.Next(0, 100) < Options.UnluckyVentSuicideChance.GetInt())
                pc.Suicide();
        }

        if (pc.Is(CustomRoles.Damocles)) {}

        Main.PlayerStates[pc.PlayerId].Role.OnEnterVent(pc, __instance);
        
        if (Options.OverrideVisionInVents.GetBool() && Options.InVentVision.ContainsKey(pc.GetTeam()))
            pc.MarkDirtySettings();

        if (pc.AmOwner)
            Statistics.VentTimes++;
    }
}

[HarmonyPatch(typeof(GameData), nameof(GameData.CompleteTask))]
internal static class GameDataCompleteTaskPatch
{
    public static void Prefix(PlayerControl pc)
    {
    }
    
    public static void Postfix(PlayerControl pc, uint taskId)
    {
        try
        {
            if (MeetingHud.Instance && MeetingHud.Instance.state != MeetingHud.MeetingStates.Animating) return;

            if (Options.CurrentGameMode == CustomGameMode.HideAndSeek && false && pc.IsAlive())
            {
#if IL2CPP
                var task = pc.myTasks.Find((Il2CppSystem.Predicate<PlayerTask>)(x => taskId == x.Id));

#else
#endif
            }
        

            if (pc.IsAlive())
            {
#if IL2CPP
                var task = pc.myTasks.Find((Il2CppSystem.Predicate<PlayerTask>)(x => taskId == x.Id));

#else
#endif
            }

            Logger.Info($"TaskComplete: {pc.GetNameWithRole()}", "CompleteTask");
        }
        catch (Exception e) { ThrowException(e); }
        
        Main.PlayerStates[pc.PlayerId].UpdateTask(pc);
        
        NotifyRoles(SpecifySeer: pc, SpecifyTarget: pc);
        GameEndChecker.SetDirtyCheckEnd();
    }
}

[HarmonyPatch(typeof(GameManager), nameof(GameManager.OnPlayerDeath))]
static class GameManagerOnPlayerDeathPatch
{
    public static void Prefix([HarmonyArgument(0)] PlayerControl player, [HarmonyArgument(1)] ref bool assignGhostRole)
    {
        if (!ReportDeadBodyPatch.MeetingStarted && !GameStates.IsMeeting && Main.PlayerStates.Values.Any(x => false && false))
            assignGhostRole = false;
    }
}

[HarmonyPatch(typeof(LogicRoleSelectionNormal), nameof(LogicRoleSelectionNormal.OnPlayerDeath))]
static class LogicRoleSelectionNormalOnPlayerDeathPatch
{
    public static void Prefix([HarmonyArgument(0)] PlayerControl player, [HarmonyArgument(1)] ref bool assignGhostRole)
    {
        if (!ReportDeadBodyPatch.MeetingStarted && !GameStates.IsMeeting && Main.PlayerStates.Values.Any(x => false && false))
            assignGhostRole = false;
    }
}

[HarmonyPatch(typeof(RoleManager), nameof(RoleManager.AssignRoleOnDeath))]
static class RoleManagerAssignRoleOnDeathPatch
{
    public static bool Prefix([HarmonyArgument(0)] PlayerControl player)
    {
        return ReportDeadBodyPatch.MeetingStarted || GameStates.IsMeeting || !Main.PlayerStates.Values.Any(x => false && false);
    }
}

[HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.Die))]
public static class PlayerControlDiePatch
{
    public static void Prefix(PlayerControl __instance, [HarmonyArgument(1)] ref bool assignGhostRole)
    {
        if (!ReportDeadBodyPatch.MeetingStarted && !GameStates.IsMeeting && Main.PlayerStates.Values.Any(x => false && false))
            assignGhostRole = false;
    }
    
    public static void Postfix(PlayerControl __instance)
    {
        if (!AmongUsClient.Instance.AmHost) return;
        
        PetsHelper.RpcRemovePet(__instance);
        
        if (!Main.LIMap) return;
        
        LateTask.New(() =>
        {
            if (Main.PlayerStates.TryGetValue(__instance.PlayerId, out var state) && !state.IsDead)
            {
                state.IsDead = true;
                var sender = CustomRpcSender.Create($"LIDeathSync:{__instance.GetRealName()}", SendOption.Reliable);
                var hasValue = sender.SyncGeneralOptions(__instance);
                sender.SendMessage(dispose: !hasValue);
            }
        }, 0.2f);
    }
}

[HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.Revive))]
static class PlayerControlRevivePatch
{
    public static void Postfix(PlayerControl __instance)
    {
        if (!AmongUsClient.Instance.AmHost || !Main.LIMap) return;

        LateTask.New(() =>
        {
            if (Main.PlayerStates.TryGetValue(__instance.PlayerId, out var state) && state.IsDead)
            {
                state.SetAlive();
                var sender = CustomRpcSender.Create($"LIReviveSync:{__instance.GetRealName()}", SendOption.Reliable);
                var hasValue = sender.SyncGeneralOptions(__instance);
                sender.SendMessage(dispose: !hasValue);
                __instance.TP(FastVector2.TryGetClosest(__instance.Pos(), Main.CachedAlivePlayerControls().Without(__instance).Select(x => x.Pos()).Concat(ShipStatus.Instance.AllVents.Select(x => new Vector2(x.transform.position.x, x.transform.position.y + 0.3636f))), out Vector2 closest) ? closest : Vector2.zero);
            }
        }, 0.2f);
    }
}

[HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.CheckSporeTrigger))]
public static class PlayerControlCheckSporeTriggerPatch
{
    public static bool Prefix(PlayerControl __instance, [HarmonyArgument(0)] Mushroom mushroom)
    {
        Logger.Info($"{__instance.GetNameWithRole()}, mushroom: {mushroom.name} / {mushroom.Id}, at {mushroom.origPosition}", "Spore Trigger");
        return !AmongUsClient.Instance.AmHost || !Options.DisableSporeTriggerOnFungle.GetBool();
    }
}

[HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.CheckUseZipline))]
public static class PlayerControlCheckUseZiplinePatch
{
    public static bool Prefix(PlayerControl __instance, [HarmonyArgument(0)] PlayerControl target, [HarmonyArgument(1)] ZiplineBehaviour ziplineBehaviour, [HarmonyArgument(2)] bool fromTop)
    {
        Logger.Info($"{__instance.GetNameWithRole()}, target: {target.GetNameWithRole()}, {(fromTop ? $"from Top, travel time: {ziplineBehaviour.downTravelTime}s" : $"from Bottom, travel time: {ziplineBehaviour.upTravelTime}s")}", "Zipline Use");

        CustomGameMode currentGameMode = Options.CurrentGameMode;
        if (currentGameMode == CustomGameMode.Deathrace) return true;
        
        if (AmongUsClient.Instance.AmHost)
        {
            if (Options.DisableZiplineFromTop.GetBool() && fromTop) return false;
            if (Options.DisableZiplineFromUnder.GetBool() && !fromTop) return false;

            if (currentGameMode == CustomGameMode.Standard)
            {
                if (__instance.Is(CustomRoleTypes.Coven) && Options.DisableZiplineForCoven.GetBool()) return false;
                if (__instance.IsImpostor() && Options.DisableZiplineForImps.GetBool()) return false;
                if (__instance.GetCustomRole().IsNeutral() && Options.DisableZiplineForNeutrals.GetBool()) return false;
                if (__instance.IsCrewmate() && Options.DisableZiplineForCrew.GetBool()) return false;
            }
        }

        return true;
    }
}

[HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.ProtectPlayer))]
internal static class PlayerControlProtectPlayerPatch
{
    public static void Postfix(PlayerControl __instance, [HarmonyArgument(0)] PlayerControl target)
    {
        Logger.Info($"{__instance.GetNameWithRole()} => {target.GetNameWithRole()}", "ProtectPlayer");
    }
}

[HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.RemoveProtection))]
internal static class PlayerControlRemoveProtectionPatch
{
    public static void Postfix(PlayerControl __instance)
    {
        Logger.Info($"{__instance.GetNameWithRole()}", "RemoveProtection");
    }
}

[HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.RpcSetRole))]
internal static class PlayerControlSetRolePatch
{
    public static bool Prefix(PlayerControl __instance, [HarmonyArgument(0)] ref RoleTypes roleType, [HarmonyArgument(1)] ref bool canOverrideRole)
    {
        canOverrideRole = true;

        // Skip after first assign
        if (StartGameHostPatch.RpcSetRoleReplacer.BlockSetRole) return true;

        string targetName = __instance.GetNameWithRole();
        Logger.Info($"{targetName} => {roleType}", "PlayerControl.RpcSetRole");
        if (!ShipStatus.Instance.enabled) return true;

        if (roleType is RoleTypes.CrewmateGhost or RoleTypes.ImpostorGhost)
            roleType = __instance.GetGhostRoleBasis();

        return true;
    }
}

[HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.CoSetRole))]
internal static class PlayerControlLocalSetRolePatch
{
    public static void Postfix(PlayerControl __instance, [HarmonyArgument(0)] RoleTypes role)
    {
        if (!AmongUsClient.Instance.AmHost && !GameStates.IsModHost)
        {
            CustomRoles moddedRole = role switch
            {
                RoleTypes.Impostor => CustomRoles.ImpostorEHR,
                RoleTypes.Phantom => CustomRoles.PhantomEHR,
                RoleTypes.Shapeshifter => CustomRoles.ShapeshifterEHR,
                RoleTypes.Crewmate => CustomRoles.CrewmateEHR,
                RoleTypes.Engineer => CustomRoles.EngineerEHR,
                RoleTypes.Noisemaker => CustomRoles.NoisemakerEHR,
                RoleTypes.Scientist => CustomRoles.ScientistEHR,
                RoleTypes.Tracker => CustomRoles.TrackerEHR,
                RoleTypes.Detective => CustomRoles.DetectiveEHR,
                RoleTypes.Viper => CustomRoles.ViperEHR,
                RoleTypes.Judge => CustomRoles.JudgeEHR,
                RoleTypes.SpiritGuide => CustomRoles.SpiritGuideEHR,
                _ => CustomRoles.NotAssigned
            };

            if (moddedRole != CustomRoles.NotAssigned) Main.PlayerStates[__instance.PlayerId].SetMainRole(moddedRole);
        }
    }
}

[HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.AssertWithTimeout))]
internal static class AssertWithTimeoutPatch
{
    public static bool Prefix()
    {
        return false;
    }
}

[HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.MixUpOutfit))]
public static class PlayerControlMixupOutfitPatch
{
    public static void Postfix(PlayerControl __instance)
    {
        if (!__instance.IsAlive()) return;

        if (PlayerControl.LocalPlayer.Data.Role.IsImpostor && // Has Impostor role behavior
            !PlayerControl.LocalPlayer.Is(Team.Impostor) && // Not an actual Impostor
            PlayerControl.LocalPlayer.GetCustomRole().GetDYRole() is RoleTypes.Impostor or RoleTypes.Shapeshifter or RoleTypes.Phantom) // Has Desynced Impostor role
            __instance.cosmetics.ToggleNameVisible(false);
    }
}

[HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.FixMixedUpOutfit))]
public static class PlayerControlFixMixedUpOutfitPatch
{
    public static void Postfix(PlayerControl __instance)
    {
        if (!__instance.IsAlive()) return;

        __instance.cosmetics.ToggleNameVisible(true);
    }
}

[HarmonyPatch(typeof(PlayerPhysics), nameof(PlayerPhysics.RpcBootFromVent))]
internal static class BootFromVentPatch
{
    public static bool Prefix(PlayerPhysics __instance)
    {
        return !GameStates.IsInTask || ExileController.Instance || !__instance || !__instance.myPlayer || !__instance.myPlayer.IsAlive() || !__instance.myPlayer.Is(CustomRoles.Nimble);
    }
}
