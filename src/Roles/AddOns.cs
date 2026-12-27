using System;
using System.Collections.Generic;
using System.Linq;
using EvenMoreRoles.Chat;
using EvenMoreRoles.Features;
using EvenMoreRoles.Settings;
using HarmonyLib;
using Hazel;

namespace EvenMoreRoles.Roles;

/// <summary>Un add-on s'ajoute au rôle d'un joueur, qui garde son objectif. Il existe au plus une fois par partie.</summary>
internal abstract class AddOn : ILobbyRole
{
    /// <summary>Tous ses réglages, activation comprise.</summary>
    public IEnumerable<Setting> Settings => Options.Prepend(Enabled);

    protected AddOn() => Enabled = Setting.Toggle($"{Id}.enabled", "Activé");

    public abstract string Id { get; }
    public abstract string Name { get; }
    public abstract string Description { get; }
    public Setting Enabled { get; }
    public List<Setting> Options { get; } = new();
}

/// <summary>Liste des add-ons, leur tirage chez l'hôte et leur envoi aux joueurs qui ont aussi le mod.</summary>
[HarmonyPatch]
internal static class AddOns
{
    public static readonly AddOn[] All = { new Tiebreaker(), new Bait() };

    private static readonly Dictionary<AddOn, byte> Owners = new();

    public static T? Of<T>(byte playerId) where T : AddOn => Owners.Where(owner => owner.Value == playerId).Select(owner => owner.Key).OfType<T>().FirstOrDefault();

    /// <summary>Le joueur vivant qui a cet add-on, et ses réglages.</summary>
    public static (T AddOn, PlayerControl Player)? FindAlive<T>() where T : AddOn
    {
        foreach (var (addOn, id) in Owners)
            if (addOn is T found && VotePower.FindAlive(id) is { } player) return (found, player);
        return null;
    }

    /// <summary>Identifiants des add-ons d'un joueur, pour les statistiques.</summary>
    public static string[] IdsOf(byte playerId) => Owners.Where(owner => owner.Value == playerId).Select(owner => owner.Key.Id).ToArray();

    /// <summary>« · Arbitre », à écrire après un nom de rôle, ou rien.</summary>
    public static string Suffix(byte playerId) => string.Concat(Owners.Where(owner => owner.Value == playerId).Select(owner => $" · {owner.Key.Name}"));

    public static string Describe(byte playerId) => string.Concat(Owners.Where(owner => owner.Value == playerId)
        .Select(owner => $"\nTu as aussi l'add-on {Highlight.Paint(owner.Key.Name, null)} : {Highlight.PaintNames(owner.Key.Description)}"));

    [HarmonyPostfix, HarmonyPatch(typeof(ShipStatus), nameof(ShipStatus.Start))]
    private static void ForgetLastGame()
    {
        if (!GameState.AmHost) Owners.Clear(); // L'hôte le fait pendant son tirage.
    }

    /// <summary>Après les rôles : un Imposteur n'en reçoit jamais.</summary>
    public static void Draw(HashSet<byte> impostors)
    {
        Owners.Clear();
        var players = new List<byte>();
        foreach (var data in GameData.Instance.AllPlayers)
            if (data != null && !data.Disconnected && !impostors.Contains(data.PlayerId)) players.Add(data.PlayerId);

        var free = players.OrderBy(_ => UnityEngine.Random.value).ToList();
        var drawn = All.Where(addOn => addOn.Enabled.Enabled).ToList();
        for (var i = 0; i < drawn.Count && free.Count > 0; i++) Owners[drawn[i]] = free[i % free.Count];

        ModRpc.SendFromHost(ModRpc.Kind.AddOns, writer =>
        {
            writer.Write((byte)Owners.Count);
            foreach (var (addOn, id) in Owners)
            {
                writer.Write(id);
                writer.Write(addOn.Id);
            }
        });
    }

    public static void Read(MessageReader reader)
    {
        Owners.Clear();
        var count = reader.ReadByte();
        for (var i = 0; i < count; i++)
        {
            var player = reader.ReadByte();
            var id = reader.ReadString();
            if (Array.Find(All, addOn => addOn.Id == id) is { } found) Owners[found] = player;
        }
    }
}

/// <summary>Arbitre : si un vote finit à égalité, le joueur pour lequel il a voté est éjecté. Le compte est dans VoteWeight.</summary>
internal sealed class Tiebreaker : AddOn
{
    private readonly Setting _announced = Setting.Toggle("tiebreaker.egalite-tranchee-annoncee-tous", "Égalité tranchée annoncée à tous", true);
    private readonly Setting _mustBeTied = Setting.Toggle("tiebreaker.doit-vote-joueur-egalite", "Doit avoir voté pour un joueur à égalité", true);

    public Tiebreaker()
    {
        Options.Add(_announced);
        Options.Add(_mustBeTied);
    }

    public override string Id => "tiebreaker";
    public override string Name => "Arbitre";
    public override string Description => "Quand un vote se termine sur une égalité, c'est sa voix qui tranche. Le joueur pour lequel il a voté est éjecté.";

    public bool MustBeTied => _mustBeTied.Enabled;
    public bool IsAnnounced => _announced.Enabled;
}

/// <summary>Appât : peu après sa mort, son tueur signale le corps, qu'il le veuille ou non.</summary>
[HarmonyPatch]
internal sealed class Bait : AddOn
{
    private readonly Setting _delay = Setting.Seconds("bait.delai-signalement-automatique", "Délai avant le signalement automatique", 3f, 0f, 15f, 1f);
    private readonly Setting _warned = Setting.Toggle("bait.tueur-prevenu-kill", "Tueur prévenu dès le kill");

    public Bait()
    {
        Options.Add(_delay);
        Options.Add(_warned);
    }

    public override string Id => "bait";
    public override string Name => "Appât";
    public override string Description => "Celui qui le tue se piège tout seul. Peu après le kill, le tueur signale automatiquement le corps, qu'il le veuille ou non.";

    // Au moment de la mort réelle, donc aussi après une morsure du Vampire.
    [HarmonyPostfix, HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.MurderPlayer))]
    private static void OnMurder(PlayerControl __instance, PlayerControl target, MurderResultFlags resultFlags)
    {
        if (!GameState.AmHost || !GameState.InGame || target == null || (resultFlags & MurderResultFlags.Succeeded) == 0) return;
        if (AddOns.Of<Bait>(target.PlayerId) is not { } bait || MeetingHud.Instance != null || StatusLine.IsPaused) return;
        var killerId = KillPower.KillerId(__instance);
        if (killerId == target.PlayerId || VotePower.FindAlive(killerId) is not { } killer) return;

        var delay = bait._delay.Value;
        Plugin.Logger.LogInfo($"Add-on : {killerId} signalera le corps de {target.PlayerId} dans {delay:0} s");
        if (bait._warned.Enabled) StatusLine.SetAlert(killer, $"Appât ! Report dans {delay:0} s", bait.Id);
        Later.Run(UnityEngine.Mathf.Max(delay, 0.5f), () =>
        {
            StatusLine.SetAlert(killer, "", bait.Id);
            if (KillPower.IsAlive(killer) && MeetingHud.Instance == null && !StatusLine.IsPaused && target != null) killer.ReportDeadBody(target.Data);
        });
    }
}
