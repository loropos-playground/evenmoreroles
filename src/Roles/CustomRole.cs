using System.Collections.Generic;
using AmongUs.GameOptions;
using EvenMoreRoles.Settings;
using UnityEngine;

namespace EvenMoreRoles.Roles;

internal enum Team
{
    Crewmate,
    Impostor,
    Neutral
}

/// <summary>
/// Un rôle ajouté par le mod. Il existe au plus une fois par partie, et ses pouvoirs tournent chez l'hôte.
/// Le joueur garde le rôle de base du jeu (Imposteur ou Coéquipier) : c'est ce que voient les joueurs sans mod.
/// </summary>
internal abstract class CustomRole : ILobbyRole
{
    protected CustomRole()
    {
        // Les clés du fichier de réglages utilisent l'identifiant : un rôle peut changer de nom sans les perdre.
        Enabled = Setting.Toggle($"{Id}.enabled", "Activé");
    }

    /// <summary>Identifiant anglais de <c>site/roles.json</c>, utilisé aussi dans la base. Il ne change jamais.</summary>
    public abstract string Id { get; }

    /// <summary>Nom affiché aux joueurs.</summary>
    public abstract string Name { get; }

    /// <summary>Phrase de l'écran de début de partie.</summary>
    public abstract string Blurb { get; }

    /// <summary>Explication affichée au-dessus de ses réglages, dans le lobby.</summary>
    public abstract string Description { get; }

    public abstract Team Team { get; }

    public Setting Enabled { get; }
    public bool IsActive => RankedMode.IsActive(Id, Enabled.Enabled);

    /// <summary>Réglages propres au rôle, en plus de l'activation.</summary>
    public List<Setting> Options { get; } = new();

    public IEnumerable<Setting> Settings
    {
        get
        {
            yield return Enabled;
            foreach (var option in Options) yield return option;
        }
    }

    public Color Color => ColorOf(Team);

    public static Color ColorOf(Team team) => team switch
    {
        Team.Impostor => Palette.ImpostorRed,
        Team.Crewmate => Palette.CrewmateBlue,
        _ => new Color32(255, 128, 0, 255) // Orange, comme dans les messages.
    };

    /// <summary>Oublie la partie précédente.</summary>
    public virtual void OnGameStart() { }

    /// <summary>Appelé chez l'hôte au début d'une réunion, si le joueur est vivant.</summary>
    public virtual void OnMeetingStart(PlayerControl player) { }

    /// <summary>Appelé chez l'hôte plusieurs fois par seconde entre les réunions, si le joueur est vivant.</summary>
    public virtual void OnUpdate(PlayerControl player) { }

    /// <summary>Appelé chez l'hôte juste avant l'annonce d'une réunion, même si le joueur est mort.</summary>
    public virtual void BeforeMeeting() { }

    /// <summary>Appelé chez l'hôte à la fin d'un camouflage, si le joueur est en vie. Aucune attente ne doit repartir.</summary>
    public virtual void OnCamouflageEnded() { }

    /// <summary>Appelé chez l'hôte plusieurs fois par seconde entre les réunions, si le joueur est mort ou parti.</summary>
    public virtual void OnOwnerDied() { }

    /// <summary>Cooldown de son Kill Button, ou null pour garder celui de la partie.</summary>
    public virtual float? KillCooldown => null;

    /// <summary>Vision d'Imposteur envoyée à lui seul, ou null pour garder celle de la partie.</summary>
    public virtual float? ImpostorVision => null;

    /// <summary>Cooldown du bouton de pouvoir du jeu, Métamorphe ou Fantôme, pour un rôle qui l'utilise.</summary>
    public virtual float? AbilityCooldown => null;

    /// <summary>Rôle du jeu donné à un Imposteur du mod : c'est ce que voient les joueurs sans mod.</summary>
    public virtual RoleTypes BaseType => RoleTypes.Impostor;

    /// <summary>Faux si ses tâches ne comptent pas. Il en garde au moins une : sans aucune tâche, le jeu d'un joueur sans mod reste bloqué au début.</summary>
    public virtual bool HasTasks => true;

    /// <summary>Vrai si son cooldown et sa vision lui sont envoyés dès la fin de l'écran de début.</summary>
    public virtual bool SendsOptionsAtStart => KillCooldown != null || AbilityCooldown != null;

    /// <summary>Faux quand il ne peut pas utiliser les vents : l'hôte l'en fait sortir.</summary>
    public virtual bool CanVent => true;

    /// <summary>Vrai si son Kill Button sert au pouvoir au lieu de tuer.</summary>
    public virtual bool ReplacesKill => false;

    /// <summary>Vrai pour un rôle qui tue sans être Imposteur : voir PetKill.</summary>
    public virtual bool KillsWithPet => false;

    /// <summary>Faux si un rôle qui tue avec son pet doit encore attendre, ou n'a plus de kill.</summary>
    public virtual bool CanKillNow => true;

    /// <summary>Appelé chez l'hôte à la place d'un kill, si la cible peut être visée. Le pouvoir doit toujours répondre au joueur.</summary>
    public virtual void OnKillClick(PlayerControl killer, PlayerControl target) { }

    /// <summary>Appelé chez l'hôte avant l'envoi des tâches d'un joueur. Renvoie la même liste pour ne rien changer.</summary>
    public virtual byte[] ChooseTasks(byte[] tasks) => tasks;

    /// <summary>Appelé chez l'hôte quand un Voleur prend ce rôle Neutre, qui garde son état.</summary>
    public virtual void OnStolen(byte thief) { }

    /// <summary>Appelé chez l'hôte au début d'une éjection, même si le joueur est mort.</summary>
    public virtual void OnEjection(PlayerControl owner, NetworkedPlayerInfo exiled, bool byJudge) { }

    /// <summary>Sa cible, dont lui seul voit le pseudo en violet.</summary>
    public virtual byte? NamedTarget => null;

    /// <summary>Nombre de voix de son vote. À 0, il s'affiche sans compter.</summary>
    /// <param name="target">Le joueur visé, ou <c>PlayerVoteArea.SkippedVote</c>.</param>
    public virtual int VoteWeight(PlayerControl voter, byte target) => 1;

    /// <summary>
    /// Appelé chez l'hôte quand le joueur vote pour un joueur vivant, qui peut être lui-même.
    /// Renvoie vrai si le vote sert au pouvoir : il est alors annulé, et le joueur doit revoter.
    /// </summary>
    public virtual bool UsesVote(PlayerControl voter, PlayerControl target) => false;
}
