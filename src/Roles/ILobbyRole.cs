using System.Collections.Generic;
using EvenMoreRoles.Settings;

namespace EvenMoreRoles.Roles;

/// <summary>Ce que l'hôte peut activer dans le menu des rôles : un rôle ou un add-on.</summary>
internal interface ILobbyRole
{
    string Id { get; }
    string Name { get; }
    string Description { get; }
    Setting Enabled { get; }
    List<Setting> Options { get; }
}
