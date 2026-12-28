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
    public bool IsActive => RankedMode.IsActive(Id, Enabled.Enabled);

    /// <summary>Vrai si un Imposteur peut le recevoir.</summary>
    public virtual bool AllowsImpostors => false;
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

    /// <summary>Après les rôles. Un joueur n'en reçoit deux que s'il n'y a pas d'autre choix.</summary>
    public static void Draw(HashSet<byte> impostors)
    {
        Owners.Clear();
        var players = new List<byte>();
        foreach (var data in GameData.Instance.AllPlayers)
            if (data != null && !data.Disconnected) players.Add(data.PlayerId);

        // Le plus restrictif d'abord : l'Arbitre ouvert aux Imposteurs trouve toujours une autre place.
        foreach (var addOn in All.Where(addOn => addOn.IsActive).OrderBy(addOn => addOn.AllowsImpostors))
        {
            var choices = players.Where(id => addOn.AllowsImpostors || !impostors.Contains(id))
                .OrderBy(id => Owners.ContainsValue(id)).ThenBy(_ => UnityEngine.Random.value).ToList();
            if (choices.Count > 0) Owners[addOn] = choices[0];
        }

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
    private readonly Setting _impostors = Setting.Toggle("tiebreaker.autoriser-imposteurs", "Autoriser les Imposteurs");

    public Tiebreaker()
    {
        Options.Add(_announced);
        Options.Add(_mustBeTied);
        Options.Add(_impostors);
    }

    public override string Id => "tiebreaker";
    public override string Name => "Arbitre";
    public override string Description => "Quand un vote se termine sur une égalité, c'est sa voix qui tranche. Le joueur pour lequel il a voté est éjecté.";

    public override bool AllowsImpostors => _impostors.Enabled;

    public bool MustBeTied => _mustBeTied.Enabled;
    public bool IsAnnounced => _announced.Enabled;
}

/// <summary>Appât : peu après sa mort, son tueur signale le corps, qu'il le veuille ou non.</summary>
[HarmonyPatch]
internal sealed class Bait : AddOn
{
    private readonly Setting _delayMin = Setting.Seconds("bait.delai-min", "Délai minimum avant le signalement automatique", 1f, 0f, 15f, 1f);
    private readonly Setting _delayMax = Setting.Seconds("bait.delai-max", "Délai maximum avant le signalement automatique", 5f, 0f, 15f, 1f);
    private readonly Setting _warned = Setting.Toggle("bait.tueur-prevenu-kill", "Tueur prévenu dès le kill");

    public Bait()
    {
        Options.Add(_delayMin);
        Options.Add(_delayMax);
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

        var delay = UnityEngine.Random.Range(bait._delayMin.Value, UnityEngine.Mathf.Max(bait._delayMin.Value, bait._delayMax.Value));
        Plugin.Logger.LogInfo($"Add-on : {killerId} signalera le corps de {target.PlayerId} dans {delay:0.0} s");
        // Sans le délai : le connaître lui laisserait le temps de s'organiser.
        if (bait._warned.Enabled) StatusLine.SetAlert(killer, $"{InlineIcons.Bell}Appât ! Tu vas signaler le corps", bait.Id);
        Later.Run(UnityEngine.Mathf.Max(delay, 0.5f), () =>
        {
            StatusLine.SetAlert(killer, "", bait.Id);
            if (KillPower.IsAlive(killer) && MeetingHud.Instance == null && !StatusLine.IsPaused && target != null) killer.ReportDeadBody(target.Data);
        });
    }
}
