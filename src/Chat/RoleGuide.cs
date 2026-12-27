using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using EvenMoreRoles.Roles;
using EvenMoreRoles.Settings;

namespace EvenMoreRoles.Chat;

/// <summary>Textes sur les rôles, envoyés dans le chat : la composition actuelle et la fiche d'un rôle.</summary>
internal static class RoleGuide
{
    private const string Accented = "àâäáãéèêëîïíìôöóòõûüúùçñ";
    private const string Plain = "aaaaaeeeeiiiiooooouuuucn";

    /// <summary>Rôles et add-ons que l'hôte a activés, une ligne par catégorie.</summary>
    public static string Composition()
    {
        var lines = new List<string>();
        foreach (var category in RoleCategory.All)
        {
            var names = category.Roles.Where(IsActive).Select(role => role.Name)
                .Concat(category.Kept.Where(role => KeptCount(role) > 0).Select(KeptNameAndCount))
                .ToList();
            if (names.Count > 0) lines.Add($"{category.Title} : {string.Join(", ", names)}");
        }

        return lines.Count == 0
            ? "Aucun rôle ni add-on n'est activé pour l'instant."
            : string.Join("\n", lines) + "\nChaque rôle a une chance d'être tiré, il peut donc manquer.";
    }

    /// <summary>Titre et texte de la fiche du rôle dont le nom ressemble le plus à la recherche.</summary>
    public static (string Title, string Text) Describe(string search)
    {
        var matches = Find(search, Names());
        if (matches.Count == 0) return ("Rôle inconnu", "Je ne connais pas ce rôle. Écris /role pour voir les rôles actifs.");
        if (matches.Count > 1) return ("Plusieurs rôles", $"Précise le nom du rôle : {string.Join(", ", matches)}.");

        var name = matches[0];
        var role = CustomRoles.All.FirstOrDefault(r => r.Name == name);
        if (role != null) return (name, DescribeCoded(role));

        var planned = PlannedRole.All.First(r => r.Name == name);
        if (planned != PlannedRole.Judge) return (name, $"{planned.Description}\nPas encore jouable, il arrive bientôt.");

        var active = VanillaRoles.KeptRoles().Any(kept => KeptCount(kept) > 0);
        return (name, planned.Description + (active ? "" : "\nDésactivé dans ce lobby."));
    }

    private static string DescribeCoded(CustomRole role)
    {
        if (!IsActive(role)) return $"{role.Description}\nDésactivé dans ce lobby.";

        var text = new StringBuilder(role.Description);
        foreach (var setting in role.Options.Prepend(role.Chance))
            text.Append('\n').Append(setting.Title).Append(" : ").Append(setting.IsToggle ? setting.Enabled ? "oui" : "non" : setting.ValueText);
        return text.ToString();
    }

    private static bool IsActive(CustomRole role) => role.Enabled.Enabled && role.Chance.Value > 0f;

    private static int KeptCount(RoleBehaviour role)
    {
        var options = GameOptionsManager.Instance.CurrentGameOptions.RoleOptions;
        return options.GetChancePerGame(role.Role) > 0 ? options.GetNumPerGame(role.Role) : 0;
    }

    private static string KeptNameAndCount(RoleBehaviour role)
    {
        var count = KeptCount(role);
        return count > 1 ? $"{role.NiceName} x{count}" : role.NiceName;
    }

    private static IEnumerable<string> Names() => CustomRoles.All.Select(role => role.Name).Concat(PlannedRole.All.Select(role => role.Name));

    // ---------------------------------------------------------------- recherche

    /// <summary>Le nom exact, sinon ceux qui commencent ainsi, sinon ceux qui le contiennent, sinon ceux à une ou deux fautes près.</summary>
    internal static List<string> Find(string search, IEnumerable<string> names)
    {
        var wanted = Simplify(search);
        if (wanted == "") return new List<string>();

        var candidates = names.Select(name => (Name: name, Key: Simplify(name))).ToList();
        var typos = wanted.Length < 4 ? 0 : wanted.Length < 8 ? 1 : 2;
        var tests = new Func<string, bool>[]
        {
            key => key == wanted,
            key => key.StartsWith(wanted, StringComparison.Ordinal),
            key => wanted.Length > 2 && key.Contains(wanted, StringComparison.Ordinal),
            key => Distance(key, wanted) <= typos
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

    /// <summary>Nombre de lettres à ajouter, retirer ou changer pour passer d'un mot à l'autre.</summary>
    private static int Distance(string a, string b)
    {
        var row = Enumerable.Range(0, b.Length + 1).ToArray();
        for (var i = 1; i <= a.Length; i++)
        {
            var diagonal = row[0];
            row[0] = i;
            for (var j = 1; j <= b.Length; j++)
            {
                var above = row[j];
                row[j] = Math.Min(Math.Min(row[j] + 1, row[j - 1] + 1), diagonal + (a[i - 1] == b[j - 1] ? 0 : 1));
                diagonal = above;
            }
        }

        return row[b.Length];
    }
}
