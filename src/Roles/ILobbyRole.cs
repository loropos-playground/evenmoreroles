using System.Collections.Generic;
using EvenMoreRoles.Settings;

namespace EvenMoreRoles.Roles;

/// <summary>Ce que l'hôte peut activer dans le menu des rôles : un rôle ou un add-on.</summary>
internal interface ILobbyRole
{
    string Id { get; }
    string Name { get; }
    string Description { get; }

    /// <summary>Le choix de l'hôte dans le menu.</summary>
    Setting Enabled { get; }

    /// <summary>Vrai s'il est dans la composition de la partie, choisie par l'hôte ou tirée en Ranked.</summary>
    bool IsActive { get; }

    List<Setting> Options { get; }
}
