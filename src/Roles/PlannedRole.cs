using EvenMoreRoles.Settings;

namespace EvenMoreRoles.Roles;

/// <summary>
/// Un rôle prévu mais pas encore disponible. Il apparaît dans le menu du lobby avec ses futurs réglages, déjà enregistrés,
/// mais il ne peut pas être tiré. Quand son rôle est codé, il quitte cette liste pour CustomRoles.All avec les mêmes clés.
/// </summary>
internal sealed class PlannedRole
{
    private PlannedRole(string id, string name, Team? team, int version, string description, params Setting[] options)
    {
        Id = id;
        Name = name;
        Team = team;
        Version = version;
        Description = description;
        Options = options;
        foreach (var option in options) option.SetOwner(id);
    }

    public string Id { get; }
    public string Name { get; }

    /// <summary>Vide pour un add-on.</summary>
    public Team? Team { get; }

    public int Version { get; }
    public string Description { get; }
    public Setting[] Options { get; }

    /// <summary>Repris des fiches de <c>site/roles.json</c>, la V1 d'abord.</summary>
    public static readonly PlannedRole[] All =
    {
        new("altruist", "Altruiste", Roles.Team.Crewmate, 2, "Il peut offrir sa vie pour faire revenir un joueur mort, s'il trouve son corps.",
            Seconds("duree-resurrection", "Durée de la résurrection", 5f, 1f, 30f, 1f),
            Toggle("tueur-prevenu-resurrection", "Tueur prévenu de la résurrection", true),
            Toggle("fleche-tueur-vers-corps", "Flèche du tueur vers le corps", false),
            Toggle("roles-caches-morts-tant-peut", "Rôles cachés aux morts tant qu'il peut réanimer", true),
            Seconds("temps-corps-puisse-etre-signale", "Temps avant que son corps puisse être signalé", 15f, 0f, 60f, 1f)),
        new("deputy", "Adjoint", Roles.Team.Crewmate, 2, "Il peut menotter n'importe quel joueur proche. Pendant quelques secondes, ce joueur ne peut plus tuer, utiliser un vent ni se servir de son pouvoir. Le nombre de menottes est limité pour toute la partie.",
            Count("menottes-partie", "Menottes par partie", 4f, 1f, 15f),
            Seconds("cooldown-menottes", "Cooldown des menottes", 5f, 1f, 60f, 0.5f),
            Seconds("duree-pendant-laquelle-menotte-ne", "Durée pendant laquelle le menotté ne peut rien faire", 10f, 1f, 30f, 1f)),
        new("guardian", "Gardien", Roles.Team.Crewmate, 2, "Quand il reste immobile devant une de ses tâches non terminées, personne ne peut le tuer, même s'il ne l'a pas ouverte. Dès qu'il bouge, il redevient vulnérable.",
            Seconds("temps-immobile-etre-protege", "Temps immobile avant d'être protégé", 1f, 0f, 5f, 1f),
            SecondsOrInfinite("protection", "Protection maximale par tâche", 15f, 60f, 5f),
            Percent("kill-cooldown-perdu-tueur-qui", "Kill cooldown perdu par le tueur qui essaie", 50f, 0f, 100f),
            Number("range", "Portée autour de la tâche (1 = kill courte)", 1f, 0.5f, 2f, 0.1f)),
        new("sheriff", "Shérif", Roles.Team.Crewmate, 2, "Son travail est d'abattre les coupables. Il gagne une balle par round. Si sa cible est un Coéquipier, il meurt avec elle.",
            Count("kills-partie", "Kills par partie", 2f, 1f, 5f),
            Seconds("kill-cooldown", "Kill cooldown", 22.5f, 0f, 60f, 0.5f),
            Count("first-round", "Premier round où il peut tuer", 2f, 1f, 5f),
            Toggle("peut-tuer-neutres-sans-mourir", "Peut tuer les Neutres sans mourir", true),
            Toggle("cible-meurt-aussi-se-trompe", "La cible meurt aussi s'il se trompe", true)),
        new("loner", "Solitaire", Roles.Team.Impostor, 2, "Il commence la partie comme seul Imposteur. Pendant une réunion, il peut choisir un joueur et le convertir en Imposteur sans pouvoir. Tant qu'il est seul, il tue plus vite.",
            Count("conversions-partie", "Conversions par partie", 1f, 1f, 3f),
            Toggle("peut-convertir-neutre", "Peut convertir un Neutre", true),
            Percent("kill-cooldown-reduit-tant-est", "Kill cooldown réduit tant qu'il est seul", 20f, 0f, 50f)),
        new("gambler", "Parieur", Roles.Team.Impostor, 2, "Chacun de ses kills déclenche un effet au hasard, le plus souvent mauvais. Il peut être gelé sur place, signaler lui-même le corps, perdre de la vision ou ne rien recevoir. Avec de la chance, il gagne un bouclier ou un kill cooldown réduit.",
            Percent("chance-effet-soit-positif", "Chance que l'effet soit positif", 20f, 0f, 100f),
            Percent("chance-gagnee-chaque-kill", "Chance gagnée à chaque kill", 20f, 0f, 50f),
            Seconds("duree-gel", "Durée du gel", 3f, 1f, 15f, 1f),
            Seconds("delai-signaler-propre-kill", "Délai avant de signaler son propre kill", 1f, 0f, 10f, 1f),
            Number("vision-reduite", "Vision réduite", 0.4f, 0.1f, 1f, 0.1f),
            Seconds("duree-vision-reduite", "Durée de la vision réduite", 10f, 1f, 60f, 1f),
            Seconds("duree-bouclier", "Durée du bouclier", 15f, 1f, 60f, 1f),
            Percent("reduction-kill-cooldown", "Réduction du kill cooldown", 50f, 10f, 90f)),
        new("generator", "Générateur", Roles.Team.Impostor, 2, "Chacune de ses actions coûte des points : utiliser un vent, se métamorphoser, saboter ou tuer. Sa réserve se remplit toute seule avec le temps, jusqu'à un plafond. S'il n'a pas assez de points, l'action est refusée.",
            Number("points-gagnes-seconde", "Points gagnés par seconde", 1f, 0.5f, 5f, 0.5f),
            Number("plafond-points", "Plafond de points", 100f, 50f, 200f, 10f),
            Number("points-debut-partie", "Points au début de la partie", 50f, 0f, 100f, 5f),
            Number("cout-vent", "Coût d'un vent", 20f, 0f, 100f, 5f, " points"),
            Number("cout-metamorphose", "Coût d'une métamorphose", 25f, 0f, 100f, 5f, " points"),
            Number("cout-sabotage", "Coût d'un sabotage", 30f, 0f, 100f, 5f, " points"),
            Number("cout-kill", "Coût d'un kill", 50f, 0f, 100f, 5f, " points"),
            Toggle("garde-aussi-kill-cooldown", "Garde aussi un kill cooldown", false)),
        new("mafioso", "Mafieux", Roles.Team.Impostor, 2, "Il gagne de l'expérience quand il utilise un vent, sabote ou tue, et quand un joueur qui n'est pas Imposteur est éjecté. Une fois assez d'expérience accumulée, il peut tuer beaucoup plus souvent.",
            Number("experience-atteindre", "Expérience à atteindre", 500f, 100f, 1000f, 50f, " XP"),
            Seconds("kill-cooldown-fois-objectif-atteint", "Kill cooldown une fois l'objectif atteint", 10f, 1f, 60f, 0.5f),
            Count("paliers-y-arriver", "Paliers pour y arriver", 5f, 1f, 5f),
            Number("experience-vent", "Expérience pour un vent", 10f, 0f, 100f, 5f, " XP"),
            Number("experience-sabotage", "Expérience pour un sabotage", 30f, 0f, 100f, 5f, " XP"),
            Number("experience-kill", "Expérience pour un kill", 50f, 0f, 100f, 5f, " XP"),
            Number("experience-ejection-non-imposteur", "Expérience pour l'éjection d'un non-Imposteur", 50f, 0f, 100f, 5f, " XP")),
        new("freezer", "Geleur", Roles.Team.Impostor, 2, "Il gèle un joueur, qui ne peut plus bouger pendant quelques secondes. C'est parfait pour bloquer une fuite, ou pour offrir une cible facile à un autre Imposteur.",
            Seconds("duree-gel", "Durée du gel", 3.5f, 0.5f, 15f, 0.5f),
            Seconds("cooldown-gel", "Cooldown du gel", 22.5f, 1f, 120f, 0.5f),
            Toggle("peut-tuer-meme-joueur-gele", "Peut tuer lui-même le joueur gelé", false),
            Toggle("joueur-gele-reconnaissable-tous", "Joueur gelé reconnaissable par tous", true)),
        new("doller", "Marionnettiste", Roles.Team.Impostor, 2, "Il marque une salle avec une poupée, qui reste en place jusqu'à la prochaine réunion. Sur l'Admin, cette salle affiche un joueur de trop. Ceux qui surveillent la carte ne savent plus quoi croire.",
            Count("joueurs-trop-affiches-admin", "Joueurs en trop affichés sur l'Admin", 1f, 1f, 3f),
            Count("salles-marquees-meme-temps", "Salles marquées en même temps", 1f, 1f, 3f),
            Toggle("trompe-aussi-hackeur", "Trompe aussi le Hackeur", true),
            Toggle("prevenu-quand-joueur-entre-dans", "Prévenu quand un joueur entre dans la salle", false)),
        new("postman", "Facteur", Roles.Team.Neutral, 2, "Pendant une même manche, il doit livrer du courrier à tous les joueurs vivants, un par un, en restant tout près de chacun pendant 3 secondes. S'il y arrive, il gagne seul.",
            Seconds("cooldown-quand-partie-est-pleine", "Cooldown quand la partie est pleine", 10f, 0f, 60f, 0.5f),
            Seconds("cooldown-4-joueurs", "Cooldown quand il reste 4 joueurs", 20f, 0f, 90f, 0.5f)),
        new("thief", "Voleur", Roles.Team.Neutral, 2, "Il tue un joueur pour prendre sa place. S'il tue un Neutre, il vole son rôle. S'il tue un Imposteur, il devient Imposteur sans pouvoir. Si c'est un Coéquipier, le Voleur meurt et sa cible survit.",
            Seconds("cooldown-vol", "Cooldown du vol", 22.5f, 1f, 60f, 0.5f),
            Toggle("peut-voler-neutre", "Peut voler un Neutre", true))
    };

    private static Setting Toggle(string key, string title, bool on) => Setting.Toggle(key, title, on);
    private static Setting Count(string key, string title, float value, float min, float max) => Setting.Count(key, title, value, min, max);
    private static Setting SecondsOrInfinite(string key, string title, float value, float max, float step) => Setting.OrInfinite(key, title, value, max, step, " s");
    private static Setting Seconds(string key, string title, float value, float min, float max, float step) => Setting.Seconds(key, title, value, min, max, step);
    private static Setting Percent(string key, string title, float value, float min, float max) => Setting.Number(key, title, value, min, max, 5f, " %");
    private static Setting Number(string key, string title, float value, float min, float max, float step, string suffix = "") => Setting.Number(key, title, value, min, max, step, suffix);
}
