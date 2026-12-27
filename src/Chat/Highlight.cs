using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using EvenMoreRoles.Roles;

namespace EvenMoreRoles.Chat;

/// <summary>
/// Couleurs et gras des messages : rouge pour les Imposteurs, bleu pour les Coéquipiers, orange pour les Neutres.
/// Les couleurs sont écrites par leur nom : les chiffres d'un code couleur compteraient dans la limite de <see cref="ModMessage"/>.
/// </summary>
internal static class Highlight
{
    // Tous les mots à colorer, le plus long d'abord : « Agent double » passe avant « Agent ».
    private static readonly Dictionary<string, Team?> Words = CreateWords();
    private static readonly Regex AnyWord = new($@"\b({string.Join("|", Words.Keys.OrderByDescending(word => word.Length).Select(Regex.Escape))})\b");

    public static string Bold(string text) => $"<b>{text}</b>";

    /// <param name="team">Vide pour un add-on.</param>
    public static string Paint(string text, Team? team) => $"<b><color={ColorName(team)}>{text}</color></b>";

    /// <summary>Colore les camps et les noms de rôle dans une phrase.</summary>
    public static string PaintNames(string text) => AnyWord.Replace(text, match => Paint(match.Value, Words[match.Value]));

    /// <summary>Nom du rôle exact d'un joueur vivant, à la couleur de son camp.</summary>
    public static string RoleOf(NetworkedPlayerInfo data) =>
        Paint(CustomRoles.RoleName(data), CustomRoles.TeamOf(data));

    public static string CampOf(NetworkedPlayerInfo data) => CustomRoles.TeamOf(data) switch
    {
        Team.Impostor => Paint("Imposteur", Team.Impostor),
        Team.Neutral => Paint("Neutre", Team.Neutral),
        _ => Paint("Coéquipier", Team.Crewmate)
    };

    private static string ColorName(Team? team) => team switch
    {
        Team.Impostor => "red",
        Team.Crewmate => "blue",
        Team.Neutral => "orange",
        _ => "purple"
    };

    private static Dictionary<string, Team?> CreateWords()
    {
        var words = new Dictionary<string, Team?>
        {
            ["Imposteur"] = Team.Impostor, ["Imposteurs"] = Team.Impostor,
            ["Coéquipier"] = Team.Crewmate, ["Coéquipiers"] = Team.Crewmate,
            ["Neutre"] = Team.Neutral, ["Neutres"] = Team.Neutral
        };
        foreach (var role in CustomRoles.All) words[role.Name] = role.Team;
        foreach (var role in PlannedRole.All) words[role.Name] = role.Team;
        return words;
    }
}
