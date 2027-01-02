using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using EvenMoreRoles.Roles;
using EvenMoreRoles.Settings;

namespace EvenMoreRoles.Chat;

/// <summary>Textes sur les rôles, envoyés dans le chat : la composition actuelle et la fiche d'un rôle, sans la liste de ses réglages.</summary>
internal static class RoleGuide
{
    private const string Disabled = "\n<b>Désactivé</b> dans ce lobby.";

    private const string Accented = "àâäáãéèêëîïíìôöóòõûüúùçñ";
    private const string Plain = "aaaaaeeeeiiiiooooouuuucn";

    /// <summary>Rôles de la partie, sans les add-ons, une ligne par catégorie, avec les joueurs sans rôle spécial.</summary>
    public static string Composition()
    {
        var lines = Lines(withBaseRoles: false);
        return lines.Count == 0
            ? "Aucun rôle spécial n'est activé pour l'instant."
            : string.Join("\n", Lines(withBaseRoles: true).Prepend(RankedTitle()).Where(line => line != ""));
    }

    /// <summary>Seulement les choix de l'hôte : ce texte ne change pas quand un joueur arrive ou part.</summary>
    public static string ChosenRoles() => $"{RankedTitle()}\n{string.Join("\n", Lines(withBaseRoles: false))}";

    private static string RankedTitle() => RankedMode.Current is { } composition ? $"<b>Partie Ranked</b> : {composition.Name}" : "";

    private static List<string> Lines(bool withBaseRoles)
    {
        var lines = new List<string>();
        foreach (var category in RoleCategory.All)
        {
            var roles = Announced(category, withBaseRoles);
            var names = roles.Select(role => WithCount(role.Name, role.Count)).ToList();
            // Le total du camp n'est juste que s'il reste des joueurs sans rôle spécial : sinon, des rôles annoncés peuvent manquer de place.
            var total = withBaseRoles && category.Base != null && roles.Any(role => role.Name == category.Base.Name) ? $" ({roles.Sum(role => role.Count)})" : "";
            if (names.Count > 0) lines.Add($"{Highlight.Bold(TitleOf(category) + total)} : {Highlight.Paint(string.Join(", ", names), category.Team)}");
        }

        return lines;
    }

    /// <summary>En amicale, l'hôte peut activer plus de Neutres que la partie n'en aura : « Neutres (2 au hasard) ».</summary>
    public static string TitleOf(RoleCategory category) =>
        category.Team == Team.Neutral && category.Roles.Count(role => role.IsActive) > RankedMode.NeutralCount ? $"{category.Title} ({RankedMode.NeutralCount} au hasard)" : category.Title;

    /// <summary>Rôles d'une catégorie que tout le monde peut connaître. Les add-ons restent secrets. Le Solitaire est remplacé par deux rôles Imposteur au hasard.</summary>
    public static List<(string Name, int Count)> Announced(RoleCategory category, bool withBaseRoles)
    {
        if (category.Team == null) return new List<(string Name, int Count)>();
        var roles = category.Roles.Where(role => IsAnnounced(role) && !(withBaseRoles && DoubleAgent.IsUseless(role, BaseRole.ExpectedImpostors()))).Select(role => (role.Name, 1))
            .Concat(category.Kept.Where(role => VanillaRoles.CountOf(role) > 0).Select(role => (role.NiceName, VanillaRoles.CountOf(role))))
            .ToList();
        if (!withBaseRoles || category.Base == null) return roles;

        var others = category.Base.ExpectedCount();
        if (category.Team == Team.Impostor && Loner.IsChosen)
        {
            var impostors = GameOptionsManager.Instance.CurrentGameOptions.GetAdjustedNumImpostors(CustomRoles.CountPlayers());
            others = Math.Max(0, impostors - roles.Count);
        }

        if (others > 0) roles.Add((category.Base.Name, others));
        return roles;
    }

    /// <summary>Vrai si la composition montrée à tous contient ce rôle.</summary>
    public static bool IsAnnounced(ILobbyRole role) =>
        role is CustomRole { Team: Team.Impostor } && Loner.IsChosen ? Loner.ShownImpostors().Contains(role.Name) : role.IsActive;

    /// <summary>Titre et texte de la fiche du rôle dont le nom ressemble le plus à la recherche.</summary>
    /// <param name="known">Rôle dont le lecteur connaît la présence, par exemple le sien. Pour les autres, la fiche suit la composition annoncée.</param>
    public static (string Title, string Text) Describe(string search, ILobbyRole? known = null)
    {
        var matches = Find(search, Names());
        if (matches.Count == 0) return ("Rôle inconnu", "Je ne connais pas ce rôle. Écris <b>/role</b> pour voir les rôles actifs.");
        if (matches.Count > 1) return ("Plusieurs rôles", Highlight.PaintNames($"Précise le nom du rôle : {string.Join(", ", matches)}."));

        var name = matches[0];
        var title = Highlight.PaintNames(name);
        var baseRole = BaseRole.All.FirstOrDefault(r => r.Name == name);
        if (baseRole != null) return (title, Highlight.PaintNames(baseRole.Description));

        var role = CustomRoles.All.Concat<ILobbyRole>(AddOns.All).FirstOrDefault(r => r.Name == name);
        if (role is AddOn) return (title, Highlight.PaintNames(role.Description)); // Dire s'il est activé l'annoncerait.
        if (role != null) return (title, DescribeCoded(role, role == known || IsAnnounced(role)));

        if (name == JudgePower.Name)
        {
            var active = VanillaRoles.KeptRoles().Any(kept => VanillaRoles.CountOf(kept) > 0);
            return (title, Highlight.PaintNames(JudgePower.Description) + (active ? "" : Disabled));
        }

        var planned = PlannedRole.All.First(r => r.Name == name);
        return (title, $"{Highlight.PaintNames(planned.Description)}\n<b>Pas encore jouable</b>, il arrive bientôt.");
    }

    /// <summary>Nom et concept du rôle d'un joueur vivant, sans dire s'il est activé.</summary>
    public static (string Title, string Text) DescribeRoleOf(NetworkedPlayerInfo data)
    {
        var name = ExactName(data);
        var description = CustomRoles.Of(data.PlayerId)?.Description
            ?? (name == JudgePower.Name ? JudgePower.Description : BaseRole.All.FirstOrDefault(role => role.Name == name)?.Description ?? "");
        return (Highlight.PaintNames(name), Highlight.PaintNames(description));
    }

    /// <summary>Nom du rôle d'un joueur vivant. Celui du Juge vient du jeu, dans la langue de l'hôte : on utilise le nôtre.</summary>
    public static string ExactName(NetworkedPlayerInfo data) =>
        VanillaRoles.IsKept(data.Role.Role) ? JudgePower.Name : CustomRoles.RoleName(data);

    private static string DescribeCoded(ILobbyRole role, bool isActive) =>
        Highlight.PaintNames(role.Description) + (isActive ? "" : Disabled);

    private static string WithCount(string name, int count) => count > 1 ? $"{name} x{count}" : name;

    private static IEnumerable<string> Names() => CustomRoles.All.Select(role => role.Name).Concat(AddOns.All.Select(addOn => addOn.Name)).Append(JudgePower.Name).Concat(PlannedRole.All.Select(role => role.Name))
        .Concat(BaseRole.All.Select(role => role.Name));

    // ---------------------------------------------------------------- recherche

    /// <summary>Le nom exact, sinon ceux qui commencent ainsi, à une faute près, qui le contiennent, ou à deux fautes près.</summary>
    internal static List<string> Find(string search, IEnumerable<string> names)
    {
        var wanted = Simplify(search);
        if (wanted == "") return new List<string>();

        var candidates = names.Select(name => (Name: name, Key: Simplify(name))).ToList();
        var tests = new Func<string, bool>[]
        {
            key => key == wanted,
            key => key.StartsWith(wanted, StringComparison.Ordinal),
            key => wanted.Length > 2 && Distance(key, wanted) <= 1,
            key => wanted.Length > 2 && key.Contains(wanted, StringComparison.Ordinal),
            key => wanted.Length > 5 && Distance(key, wanted) <= 2
        };

        foreach (var test in tests)
        {
            var found = candidates.Where(candidate => test(candidate.Key)).Select(candidate => candidate.Name).ToList();
            if (found.Count > 0) return found;
        }

        return new List<string>();
    }

    // Sans accents, majuscules, espaces ni tirets. La conversion est faite à la main : celle de .NET dépend de la langue du système.
    private static string Simplify(string text)
    {
        var result = new StringBuilder();
        foreach (var character in text.ToLowerInvariant())
        {
            var index = Accented.IndexOf(character);
            var letter = index < 0 ? character : Plain[index];
            if (char.IsLetterOrDigit(letter)) result.Append(letter);
        }

        return result.ToString();
    }

    /// <summary>Nombre de fautes entre deux mots : une lettre en trop, oubliée ou changée, ou deux lettres voisines inversées.</summary>
    private static int Distance(string a, string b)
    {
        var distance = new int[a.Length + 1, b.Length + 1];
        for (var i = 0; i <= a.Length; i++) distance[i, 0] = i;
        for (var j = 0; j <= b.Length; j++) distance[0, j] = j;

        for (var i = 1; i <= a.Length; i++)
        for (var j = 1; j <= b.Length; j++)
        {
            var changed = distance[i - 1, j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1);
            distance[i, j] = Math.Min(changed, Math.Min(distance[i - 1, j], distance[i, j - 1]) + 1);
            if (i > 1 && j > 1 && a[i - 1] == b[j - 2] && a[i - 2] == b[j - 1])
                distance[i, j] = Math.Min(distance[i, j], distance[i - 2, j - 2] + 1);
        }

        return distance[a.Length, b.Length];
    }
}
