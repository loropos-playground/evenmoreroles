using System.Linq;
using AmongUs.GameOptions;
using EvenMoreRoles.Chat;
using EvenMoreRoles.Roles;
using EvenMoreRoles.Settings;

namespace EvenMoreRoles.Features;

/// <summary>
/// Commande /test de l'hôte : il choisit son rôle pour les parties en mode test, même un rôle qui n'est pas activé.
/// Seul, le jeu ne tire aucun Imposteur : sans elle, ces rôles ne pourraient pas être essayés. Sans effet dans une partie normale ou Ranked.
/// </summary>
internal static class TestRole
{
    /// <param name="Type">Rôle du jeu à lui donner.</param>
    /// <param name="Role">Rôle du mod, ou rien pour le Coéquipier, l'Imposteur et le Juge.</param>
    public sealed record Choice(string Name, RoleTypes Type, CustomRole? Role);

    private const string Title = "Mode test";

    // Jusqu'à la fermeture du jeu, ou jusqu'à la prochaine commande.
    private static Choice? _chosen;

    /// <summary>Le rôle à donner à l'hôte dans la partie qui commence, ou rien s'il est tiré au hasard.</summary>
    public static Choice? ForThisGame => TestMode.WillRun && RankedMode.Current == null ? _chosen : null;

    public static void Choose(PlayerControl host, string search) => ModMessage.SendPrivate(host, Title, Answer(search));

    private static string Answer(string search)
    {
        if (!GameSettings.TestMode.Enabled) return "Mets d'abord « Mode test » sur Oui dans les réglages de la partie. Il marche de 1 à 3 joueurs.";
        if (search == "")
        {
            _chosen = null;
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

        _chosen = choices.First(choice => choice.Name == found[0]);
        return $"Tu seras {Highlight.PaintNames(_chosen.Name)} dans tes prochaines parties en mode test. Pour revenir au hasard, écris {Highlight.Bold("/test")}.";
    }
}
