namespace EvenMoreRoles.Roles;

/// <summary>
/// Petites marques d'un pouvoir après un pseudo, pour certains joueurs seulement. Seul l'hôte sait qui doit les voir :
/// il les met dans le pseudo qu'il envoie. Elles commencent comme le rôle à côté d'un pseudo, donc RoleDisplay.WithoutRole les retire aussi.
/// </summary>
internal static class NameMarks
{
    public const string Cursed = " <size=70%><color=#B040FF>†</color></size>";

    private const string Purple = "<color=#B040FF>";
    private const string Pink = "<color=#FF6EC7>";

    public static string PaintPink(string text) => $"{Pink}{text}</color>";

    /// <summary>Le pseudo en violet, si ce joueur est la cible de celui qui regarde, ou huilé par lui. En rose pour un couple.</summary>
    public static string Paint(string name, byte playerId, byte viewerId) =>
        GameState.InGame && Couple.IsPinkFor(playerId, viewerId) ? PaintPink(name)
        : GameState.InGame && (CustomRoles.Of(viewerId)?.NamedTarget == playerId || CustomRoles.Of(viewerId) is Arsonist role && role.IsOiledFor(playerId, viewerId)) ? $"{Purple}{name}</color>" : name;

    /// <summary>Chez l'hôte, le pseudo affiché est relu à chaque image : la couleur doit pouvoir partir.</summary>
    public static string Unpaint(string name)
    {
        // Un allié Imposteur peut aussi être amoureux : son pseudo est en rose, dans le rouge des alliés.
        while (Strip(ref name, DoubleAgent.Red) || Strip(ref name, Purple) || Strip(ref name, Pink)) { }
        return name;
    }

    private static bool Strip(ref string name, string color)
    {
        const string end = "</color>";
        if (!name.StartsWith(color, System.StringComparison.Ordinal)) return false;
        name = name[color.Length..];
        if (name.EndsWith(end, System.StringComparison.Ordinal)) name = name[..^end.Length];
        return true;
    }

    public static string Add(string name, byte playerId, byte viewerId)
    {
        if (!GameState.InGame) return name;
        if (CustomRoles.Get<Witch>()?.ShowsMark(playerId, viewerId) == true) name += Cursed;
        return name;
    }

    /// <summary>Même chose sur l'écran du joueur local. S'il n'est pas l'hôte, les marques sont déjà dans le texte affiché.</summary>
    public static string Keep(string name, byte playerId, string shownText) => GameState.AmHost
        ? PlayerControl.LocalPlayer == null ? name : Add(name, playerId, PlayerControl.LocalPlayer.PlayerId)
        : shownText.Contains(Cursed) ? name + Cursed : name;
}
