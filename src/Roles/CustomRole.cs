using System.Collections.Generic;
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
internal abstract class CustomRole
{
    protected CustomRole()
    {
        // Les clés du fichier de réglages utilisent l'identifiant : un rôle peut changer de nom sans les perdre.
        Enabled = Setting.Toggle($"{Id}.enabled", "Activée");
        Chance = Setting.Percent($"{Id}.chance", "Chance d'être tirée", 50f);
        Settings = new List<Setting> { Enabled, Chance };
    }

    /// <summary>Identifiant anglais de <c>site/roles.json</c>, utilisé aussi dans la base. Il ne change jamais.</summary>
    public abstract string Id { get; }

    /// <summary>Nom affiché aux joueurs.</summary>
    public abstract string Name { get; }

    /// <summary>Phrase de l'écran de début de partie.</summary>
    public abstract string Blurb { get; }

    public abstract Team Team { get; }

    public Setting Enabled { get; }
    public Setting Chance { get; }
    public List<Setting> Settings { get; }

    public Color Color => ColorOf(Team);

    public static Color ColorOf(Team team) => team switch
    {
        Team.Impostor => Palette.ImpostorRed,
        Team.Crewmate => Palette.CrewmateBlue,
        _ => Color.gray
    };

    /// <summary>Oublie la partie précédente.</summary>
    public virtual void OnGameStart() { }

    public virtual void OnMeetingStart() { }

    /// <summary>
    /// Appelé chez l'hôte quand le joueur vote pour un autre joueur vivant.
    /// Renvoie vrai si le vote sert au pouvoir : il est alors annulé, et le joueur doit revoter.
    /// </summary>
    public virtual bool UsesVote(PlayerControl voter, PlayerControl target) => false;
}
