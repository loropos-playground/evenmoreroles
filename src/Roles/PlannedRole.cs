using System.Linq;
using EvenMoreRoles.Settings;

namespace EvenMoreRoles.Roles;

/// <summary>
/// Un rôle prévu mais pas encore codé. Il apparaît dans le menu du lobby avec ses futurs réglages, déjà enregistrés,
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
        new("tracker", "Traqueur", Roles.Team.Crewmate, 1, "En réunion, il choisit un joueur à suivre en votant pour lui. Il sait ensuite dans quelle salle ce joueur se trouve, jusqu'à la fin de la partie.",
            Count("personnes-suivies-partie", "Personnes suivies par partie", 1f, 1f, 5f),
            Seconds("delai-entre-deux-mises-jour", "Délai entre deux mises à jour", 3f, 1f, 10f, 1f)),
        new("judge", "Juge", Roles.Team.Crewmate, 1, "Après avoir fait une partie de ses tâches, il peut juger un joueur pendant une réunion, quel que soit le résultat du vote. Si l'accusé est Imposteur ou Neutre, il est éjecté. Sinon, c'est le Juge qui est éjecté.",
            Count("jugements-partie", "Jugements par partie", 1f, 1f, 5f),
            Toggle("neutre-compte-comme-coupable", "Un Neutre compte comme coupable", true),
            Toggle("role-accuse-revele-tous", "Rôle de l'accusé révélé à tous", false)),
        new("journalist", "Journaliste", Roles.Team.Crewmate, 1, "Il note automatiquement les duos qu'il croise sur une même tâche. À chaque réunion, un de ces duos est révélé à toute la table.",
            Count("duos-notes-manche-maximum", "Duos notés par manche, au maximum", 3f, 1f, 3f),
            Count("duos-reveles-reunion", "Duos révélés par réunion", 1f, 1f, 3f)),
        new("doctor", "Docteur", Roles.Team.Crewmate, 1, "Grâce à lui, toute la table apprend depuis combien de temps environ un corps signalé est mort.",
            Seconds("decalage-maximum-temps-affiche", "Décalage maximum du temps affiché", 2f, 0f, 5f, 1f)),
        new("hacker", "Hackeur", Roles.Team.Crewmate, 1, "Au début de chaque réunion, il apprend combien de joueurs se trouvaient dans chaque salle juste avant.",
            CountOrInfinite("readings", "Relevés par partie (∞ = un par réunion)", 0f, 15f),
            Toggle("bloque-pendant-sabotage-communications", "Bloqué pendant un sabotage des Communications", true)),
        new("snitch", "Balance", Roles.Team.Crewmate, 1, "Quand elle a presque fini ses tâches, les Imposteurs voient une flèche qui pointe vers elle. Si elle survit et termine la dernière, c'est elle qui voit des flèches vers les Imposteurs.",
            Count("tasks-left", "Tâches restantes quand elle est repérée", 1f, 1f, 5f),
            Toggle("fleches-couleur-imposteurs", "Flèches de la couleur des Imposteurs", false),
            Toggle("fleches-aussi-vers-neutres", "Flèches aussi vers les Neutres", false)),
        new("double-agent", "Agent double", Roles.Team.Crewmate, 1, "Les Imposteurs voient son pseudo en rouge et le prennent pour l'un des leurs. Lui ne sait pas pour autant qui sont les Imposteurs. Il peut semer le doute dans leur équipe."),
        new("nice-guesser", "Gentil Devin", Roles.Team.Crewmate, 1, "Pendant une réunion, il peut tenter de deviner le rôle d'un joueur. S'il a raison, ce joueur meurt aussitôt. S'il se trompe, c'est lui qui meurt.",
            CountOrInfinite("tentatives-reunion", "Tentatives par réunion", 1f, 15f),
            CountOrInfinite("tentatives-partie", "Tentatives par partie", 3f, 15f),
            Toggle("peut-deviner-role-coequipier", "Peut deviner un rôle Coéquipier", false),
            Toggle("peut-deviner-add-on", "Peut deviner un Add-on", false)),
        new("sheriff", "Shérif", Roles.Team.Crewmate, 1, "Il n'a pas de tâches : son travail est d'abattre les coupables. Après le premier round, il peut tuer n'importe quel joueur. Si sa cible est un Coéquipier, il meurt avec elle.",
            Count("kills-partie", "Kills par partie", 2f, 1f, 5f),
            Seconds("kill-cooldown", "Kill cooldown", 22.5f, 0f, 60f, 0.5f),
            Count("first-round", "Premier round où il peut tuer", 2f, 1f, 5f),
            Toggle("peut-tuer-neutres-sans-mourir", "Peut tuer les Neutres sans mourir", true),
            Toggle("cible-meurt-aussi-se-trompe", "La cible meurt aussi s'il se trompe", true)),
        new("mayor", "Maire", Roles.Team.Crewmate, 1, "Une fois assez de tâches terminées, son vote pèse plus lourd que celui des autres.",
            Count("taches-finir-debloquer-vote-double", "Tâches à finir pour débloquer le vote double", 4f, 0f, 10f),
            Count("voix-vote", "Voix par vote", 2f, 2f, 5f)),
        new("voyante", "Voyante", Roles.Team.Crewmate, 1, "En réunion, elle vote pour un joueur et reçoit en privé deux rôles : le vrai, et un autre au hasard.",
            Count("visions-partie-reunion", "Visions par partie (une par réunion)", 2f, 1f, 5f),
            Count("tasks", "Tâches par vision (0 = tout de suite)", 4f, 0f, 10f),
            Percent("chance-etre-bavarde-tiree-chaque", "Chance d'être bavarde (tirée à chaque partie)", 0f, 0f, 100f)),
        new("tosseur", "Tosseur", Roles.Team.Crewmate, 1, "Pendant une réunion, il vote pour deux joueurs l'un après l'autre et apprend en privé s'ils sont du même camp.",
            CountOrInfinite("comparisons", "Comparaisons par partie (∞ = une par réunion)", 0f, 10f)),
        new("sniffeur", "Sniffeur", Roles.Team.Crewmate, 1, "À chaque réunion, il apprend en privé s'il a croisé un Imposteur de près pendant la manche.",
            Count("distance", "Distance pour croiser un Imposteur (1 courte, 3 longue)", 3f, 1f, 3f),
            Toggle("dire-aussi-combien-imposteurs-croises", "Dire aussi combien d'Imposteurs il a croisés", false),
            Seconds("pause-sans-detection-debut-chaque", "Pause sans détection au début et après chaque réunion", 10f, 0f, 30f, 1f)),
        new("loner", "Solitaire", Roles.Team.Impostor, 1, "Il commence la partie comme seul Imposteur. Pendant une réunion, il peut choisir un joueur et le convertir en Imposteur. À lui de décider s'il recrute tôt ou s'il reste seul.",
            Count("conversions-partie", "Conversions par partie", 1f, 1f, 3f),
            Toggle("peut-convertir-neutre", "Peut convertir un Neutre", true),
            Percent("kill-cooldown-reduit-tant-est", "Kill cooldown réduit tant qu'il est seul", 20f, 0f, 50f)),
        new("bounty-hunter", "Chasseur de primes", Roles.Team.Impostor, 1, "Il reçoit une cible à abattre, qui change régulièrement. S'il tue sa cible, il peut retuer presque aussitôt. S'il tue quelqu'un d'autre, il doit attendre plus longtemps que d'habitude.",
            Seconds("temps-nouvelle-cible", "Temps avant une nouvelle cible", 25f, 10f, 120f, 1f),
            Seconds("kill-cooldown-tue-cible", "Kill cooldown après avoir tué sa cible", 5f, 1f, 60f, 0.5f),
            Seconds("kill-cooldown-tue-autre-joueur", "Kill cooldown après avoir tué un autre joueur", 32.5f, 1f, 120f, 0.5f),
            Toggle("fleche-vers-cible", "Flèche vers sa cible", true)),
        new("evil-guesser", "Méchant Devin", Roles.Team.Impostor, 1, "Pendant une réunion, il peut tenter de deviner le rôle d'un joueur. S'il a raison, ce joueur meurt aussitôt. S'il se trompe, c'est lui qui meurt.",
            CountOrInfinite("tentatives-reunion", "Tentatives par réunion", 1f, 15f),
            CountOrInfinite("tentatives-partie", "Tentatives par partie", 3f, 15f),
            Toggle("peut-deviner-coequipier-base", "Peut deviner le Coéquipier de base", false),
            Toggle("peut-deviner-add-on", "Peut deviner un Add-on", false)),
        new("inhibitor", "Inhibiteur", Roles.Team.Impostor, 1, "Il peut tuer bien plus souvent que les autres Imposteurs, mais seulement pendant un sabotage. Le reste du temps, il est inoffensif. Il a donc besoin que son équipe sabote au bon moment.",
            Seconds("kill-cooldown", "Kill cooldown", 12.5f, 1f, 60f, 0.5f),
            Seconds("temps-tuer-reparation", "Temps pour tuer après la réparation", 3f, 0f, 10f, 1f),
            Toggle("kill-cooldown-descend-aussi-hors", "Le kill cooldown descend aussi hors sabotage", true)),
        new("mercenary", "Mercenaire", Roles.Team.Impostor, 1, "Il tue plus vite que les autres, mais il ne peut plus s'arrêter. Dès son premier kill, un compte à rebours se lance et repart à chaque nouvelle victime. S'il arrive à zéro, le Mercenaire meurt.",
            Seconds("kill-cooldown", "Kill cooldown", 17f, 1f, 60f, 0.5f),
            Seconds("temps-retuer", "Temps pour retuer", 35f, 10f, 120f, 1f)),
        new("witch", "Sorcière", Roles.Team.Impostor, 1, "Elle peut tuer normalement ou marquer un joueur. Les joueurs marqués l'apprennent à la réunion suivante. Si la Sorcière est éjectée, ils sont sauvés. Sinon, ils meurent tous.",
            CountOrInfinite("marques-round", "Marques par round", 2f, 5f),
            Seconds("cooldown-marque", "Cooldown de la marque", 22.5f, 1f, 120f, 0.5f),
            Toggle("joueurs-marques-visibles-tous-reunion", "Joueurs marqués visibles par tous en réunion", true),
            Toggle("marques-annulees-si-meurt-sans", "Marques annulées si elle meurt sans être éjectée", true)),
        new("camouflager", "Camoufleur", Roles.Team.Impostor, 1, "Pendant quelques secondes, il rend tous les joueurs gris, et plus personne ne sait qui est qui. Son pouvoir compte comme un sabotage.",
            Seconds("duree-camouflage", "Durée du camouflage", 10f, 1f, 60f, 1f),
            Seconds("cooldown-camouflage", "Cooldown du camouflage", 30f, 1f, 120f, 0.5f),
            Toggle("pseudos-caches-pendant-camouflage", "Pseudos cachés pendant le camouflage", true)),
        new("deathtask", "Contremaître", Roles.Team.Impostor, 1, "Il choisit un joueur et l'oblige à réaliser une tâche tirée au hasard. Un compte à rebours se lance pour la victime. Si elle ne finit pas à temps, elle meurt.",
            Seconds("temps-finir-tache", "Temps pour finir la tâche", 40f, 10f, 120f, 1f),
            Seconds("cooldown-pouvoir", "Cooldown du pouvoir", 45f, 1f, 120f, 0.5f),
            Toggle("compte-rebours-pause-pendant-reunions", "Compte à rebours en pause pendant les réunions", true),
            Seconds("delay-min", "Délai minimum avant la tâche", 2f, 0f, 20f, 1f),
            Seconds("delay-max", "Délai maximum avant la tâche", 10f, 0f, 20f, 1f)),
        new("penguin", "Pingouin", Roles.Team.Impostor, 1, "Il attrape un joueur et le force à le suivre. Quand le temps est écoulé, sa victime meurt. Il peut aussi utiliser son pouvoir une seconde fois pour la tuer tout de suite, là où il le souhaite.",
            Seconds("temps-mort-victime", "Temps avant la mort de la victime", 6f, 1f, 30f, 1f)),
        new("vampire", "Vampire", Roles.Team.Impostor, 1, "Il mord un joueur, qui continue de jouer sans rien remarquer, puis meurt un peu plus tard. Le Vampire a le temps de s'éloigner avant que le corps tombe.",
            Seconds("temps-mort", "Temps avant la mort", 4f, 1f, 120f, 1f),
            Seconds("cooldown-morsure", "Cooldown de la morsure", 23.5f, 1f, 120f, 0.5f)),
        new("thief", "Voleur", Roles.Team.Neutral, 1, "Il tue un joueur pour lui voler son rôle. Si sa cible est Imposteur ou Neutre, elle meurt et il prend sa place. Si c'est un Coéquipier, le Voleur meurt et sa cible survit.",
            Seconds("cooldown-vol", "Cooldown du vol", 22.5f, 1f, 60f, 0.5f),
            Toggle("peut-voler-neutre", "Peut voler un Neutre", true),
            Toggle("peut-voler-premier-round", "Peut voler dès le premier round", false)),
        new("jester", "Bouffon", Roles.Team.Neutral, 1, "Son seul but est de se faire éjecter. Il doit paraître suspect sans que cela se voie trop. S'il est éjecté à la suite d'un vote, il gagne seul.",
            Toggle("peut-signaler-corps", "Peut signaler un corps", true),
            Toggle("peut-utiliser-bouton-urgence", "Peut utiliser le bouton d'urgence", true)),
        new("arsonist", "Pyromane", Roles.Team.Neutral, 1, "Il doit huiler tous les joueurs vivants en restant collé à eux quelques secondes. Quand le dernier est huilé, il gagne seul.",
            Seconds("duree-huiler-joueur", "Durée pour huiler un joueur", 3f, 0f, 5f, 1f),
            Seconds("cooldown-huilage", "Cooldown de l'huilage", 10f, 0f, 60f, 0.5f)),
        new("taskito", "Taskito", Roles.Team.Neutral, 1, "Il a plus de tâches que les autres. S'il les finit toutes en restant en vie, il gagne seul.",
            Count("taches-plus-celles-coequipiers", "Tâches en plus de celles des Coéquipiers", 3f, 1f, 10f),
            Count("dont-taches-longues", "Dont tâches longues", 1f, 0f, 3f)),
        new("hitman", "Hitman", Roles.Team.Neutral, 1, "Il reçoit une cible. Si elle est éjectée en réunion pendant qu'il est en vie, il gagne seul.",
            Count("crewmate-at", "Devient Coéquipier à ce nombre de joueurs (0 = jamais)", 4f, 0f, 10f),
            Count("taches-recues-quand-devient-coequipier", "Tâches reçues quand il devient Coéquipier", 0f, 0f, 5f)),
        new("tiebreaker", "Arbitre", null, 1, "Quand un vote se termine sur une égalité, c'est sa voix qui tranche. Le joueur pour lequel il a voté est éjecté.",
            Toggle("egalite-tranchee-annoncee-tous", "Égalité tranchée annoncée à tous", true),
            Toggle("doit-vote-joueur-egalite", "Doit avoir voté pour un joueur à égalité", true)),
        new("bait", "Appât", null, 1, "Celui qui le tue se piège tout seul. Peu après le kill, le tueur signale automatiquement le corps, qu'il le veuille ou non.",
            Seconds("delai-signalement-automatique", "Délai avant le signalement automatique", 3f, 0f, 15f, 1f),
            Toggle("tueur-prevenu-kill", "Tueur prévenu dès le kill", false)),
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
        new("postman", "Facteur", Roles.Team.Neutral, 2, "Pendant une même manche, il doit livrer du courrier à tous les joueurs vivants, un par un. S'il y arrive, il gagne seul.",
            Seconds("cooldown-quand-partie-est-pleine", "Cooldown quand la partie est pleine", 10f, 0f, 60f, 0.5f),
            Seconds("cooldown-quand-reste-4-joueurs", "Cooldown quand il reste 4 joueurs", 30f, 0f, 90f, 0.5f),
            Count("erreurs-permises", "Erreurs permises", 0f, 0f, 3f))
    };

    /// <summary>Ce que le mod ajoutera au Juge du jeu, dont le menu garde la ligne d'origine.</summary>
    public static readonly PlannedRole Judge = All.First(role => role.Id == "judge");

    private static Setting Toggle(string key, string title, bool on) => Setting.Toggle(key, title, on);
    private static Setting Count(string key, string title, float value, float min, float max) => Setting.Count(key, title, value, min, max);
    private static Setting CountOrInfinite(string key, string title, float value, float max) => Setting.OrInfinite(key, title, value, max, 1f, "");
    private static Setting SecondsOrInfinite(string key, string title, float value, float max, float step) => Setting.OrInfinite(key, title, value, max, step, " s");
    private static Setting Seconds(string key, string title, float value, float min, float max, float step) => Setting.Seconds(key, title, value, min, max, step);
    private static Setting Percent(string key, string title, float value, float min, float max) => Setting.Number(key, title, value, min, max, 5f, " %");
    private static Setting Number(string key, string title, float value, float min, float max, float step, string suffix = "") => Setting.Number(key, title, value, min, max, step, suffix);
}
