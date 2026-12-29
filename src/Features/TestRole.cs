using System.Linq;
using AmongUs.GameOptions;
using EvenMoreRoles.Chat;
using EvenMoreRoles.Roles;
using EvenMoreRoles.Settings;

namespace EvenMoreRoles.Features;

/// <summary>
/// Commande /test de l'hôte : il choisit son rôle pour les parties en mode test, même un rôle qui n'est pas activé.
/// Sans effet dans une partie normale ou Ranked.
/// </summary>
internal static class TestRole
{
    /// <param name="Type">Rôle du jeu à lui donner.</param>
    /// <param name="Role">Rôle du mod, ou rien pour le Coéquipier, l'Imposteur et le Juge.</param>
    public sealed record Choice(string Name, RoleTypes Type, CustomRole? Role);

    private const string Title = "Mode test";

    /// <summary>Le rôle à donner à l'hôte en mode test, ou rien s'il est tiré au hasard. Gardé jusqu'à la fermeture du jeu.</summary>
    public static Choice? Chosen { get; private set; }

    public static void Choose(PlayerControl host, string search) => ModMessage.SendPrivate(host, Title, Answer(search));

    private static string Answer(string search)
    {
        if (!GameSettings.TestMode.Enabled) return "Mets d'abord « Mode test » sur Oui dans les réglages de la partie. Il marche de 1 à 3 joueurs.";
        if (search == "")
        {
            Chosen = null;
            return $"Ton rôle est tiré au hasard. Pour le choisir, écris {Highlight.Bold("/test")} et son nom, par exemple {Highlight.Bold("/test vampire")}.";
        }

        var choices = CustomRoles.All.Select(role => new Choice(role.Name, role.Team == Team.Impostor ? role.BaseType : RoleTypes.Crewmate, role))
            .Append(new Choice(JudgePower.Name, RoleTypes.Judge, null))
            .Append(new Choice(BaseRole.Crewmate.Name, RoleTypes.Crewmate, null))
            .Append(new Choice(BaseRole.Impostor.Name, RoleTypes.Impostor, null)).ToList();
        var planned = PlannedRole.All.Select(role => role.Name).ToList();
        var found = RoleGuide.Find(search, choices.Select(choice => choice.Name).Concat(planned));
        if (found.Count == 0) return "Je ne connais pas ce rôle.";
        if (found.Count > 1) return Highlight.PaintNames($"Précise le nom du rôle : {string.Join(", ", found)}.");
        if (planned.Contains(found[0])) return $"{Highlight.PaintNames(found[0])} n'est {Highlight.Bold("pas encore jouable")}, il arrive bientôt.";

        Chosen = choices.First(choice => choice.Name == found[0]);
        return $"Tu seras {Highlight.PaintNames(Chosen.Name)} dans tes prochaines parties en mode test. Pour revenir au hasard, écris {Highlight.Bold("/test")}.";
    }
}
