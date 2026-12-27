namespace EvenMoreRoles.Roles;

/// <summary>Sabotages en cours, vus par l'hôte.</summary>
internal static class Sabotages
{
    /// <summary>Vrai pendant n'importe quel sabotage. Les portes fermées n'en sont pas un.</summary>
    public static bool IsAnyActive()
    {
        var ship = ShipStatus.Instance;
        return ship != null && ship.Systems.TryGetValue(SystemTypes.Sabotage, out var system) && system != null
            && system.TryCast<SabotageSystemType>() is { AnyActive: true };
    }

    public static bool AreCommsActive()
    {
        var ship = ShipStatus.Instance;
        if (ship == null || !ship.Systems.TryGetValue(SystemTypes.Comms, out var comms) || comms == null) return false;
        var usual = comms.TryCast<HudOverrideSystemType>();
        if (usual != null) return usual.IsActive;
        var twoPanels = comms.TryCast<HqHudSystemType>(); // Mira HQ et The Fungle.
        return twoPanels != null && twoPanels.IsActive;
    }
}
