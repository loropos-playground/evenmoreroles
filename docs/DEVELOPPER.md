# Développer Even More Roles

Pour jouer, voir le [README](../README.md).

## Fonctionnalités

| Fichier | Rôle | Qui en profite |
| --- | --- | --- |
| `src/Features/FineSettings.cs` | Vision et vitesse par 0,1, cooldown de kill par 0,5 s, durées de réunion par 1 s, jusqu'à 8 tâches courtes (Maj : dix fois plus vite) | Tout le lobby, si l'hôte a le mod |
| `src/Features/DeadRoleInfo.cs` | Tâches et rôle de chaque joueur une fois mort | Joueurs avec le mod |
| `src/Features/DeadNames.cs` | La même chose dans les pseudos, envoyée par l'hôte à chaque mort | Joueurs sans le mod |
| `src/Features/DeadZoom.cs` | Dézoom à la molette une fois mort | Joueurs avec le mod |
| `src/Features/CancelStart.cs` | « Démarrer » devient « Annuler » pendant le compte à rebours | Hôte |
| `src/Features/HomeScreen.cs` | Écran d'accueil avec l'ombre d'un rôle, dans un ordre tiré au hasard à chaque lancement, à changer avec les chevrons | Joueurs avec le mod |

Réglages ajoutés au-dessus de ceux du jeu, dans la catégorie « Even More Roles » (`src/Settings/`) :

| Réglage | Fichier dans `src/Features/` | Qui en profite |
| --- | --- | --- |
| Ranked (10 à 12 joueurs) | `src/Settings/RankedMode.cs` et `RankedSettings.cs` | Tout le lobby |
| Nombre de Neutres (1 à 3) | `src/Settings/RankedMode.cs` en Ranked, `CustomRoles.AssignCrewmates` en amicale | Tout le lobby |
| Votes en temps réel | `LiveVotes.cs` | Morts qui ont le mod |
| Cacher le pet des morts | `HideDeadPets.cs` | Tout le lobby |
| Ajouter un pet à tous les joueurs de la partie | `PetForAll.cs` | Tout le lobby |
| Réacteurs Polus (15 à 120 s, par 0,5 s) | `PolusReactor.cs` | Tout le lobby |
| Bouclier anti T1 et sa durée (1 à 300 s, par 1 s), pseudo cyan pendant ce temps | `FirstDeathShield.cs` | Tout le lobby |
| Communes en non communes (elles comptent parmi les courtes) | `MixCommonTasks.cs` | Tout le lobby |
| Fils en ordre aléatoire | `ShuffleWires.cs` | Joueurs avec le mod |
| Scanner à plusieurs | `SharedScan.cs` | Tout le lobby |
| /task actif (activé par défaut) | `GhostTasks.cs` | Tout le lobby |
| Mode test (1 à 3 joueurs, ou essai Ranked sous 10 joueurs) : `/test vampire` choisit le rôle de l'hôte, F8 finit la partie, F9 se tue, F10 lance les réacteurs de Polus | `TestMode.cs`, `TestRole.cs` | Hôte |

## Rôles

Les rôles du mod sont dans `src/Roles/`, un fichier par rôle. L'hôte attribue les rôles et fait tourner les pouvoirs, donc les
joueurs sans mod les ont aussi.

L'onglet « Réglages des rôles » du lobby (`src/Settings/RoleMenu.cs`) les range en quatre catégories : Coéquipiers, Imposteurs,
Neutres et Add-ons. La loupe d'un rôle ouvre ses réglages. Les rôles de la V2 (`PlannedRole.cs`) y sont grisés, avec un tag « V2 » et
leurs futurs réglages, mais ne peuvent pas être activés. Le Shérif (`Sheriff.cs`), le Voleur (`Thief.cs`) et le Solitaire (`Loner.cs`) sont déjà codés, mais
reportés à la V2 : pour les remettre, les déplacer de `PlannedRole.All` vers `CustomRoles.All`. L'illustration
d'un rôle est `assets/roles/<id>.jpg`, au format 784 x 500, dessinée par `tools/illustrations/`. Les rôles du jeu d'origine sont masqués et ne sont plus
tirés, sauf le Juge (`VanillaRoles.cs`).

Les joueurs sans rôle spécial sont Coéquipier ou Imposteur (`BaseRole.cs`). Le menu et `/role` montrent combien il en restera.

| Camp | Rôles et fichiers |
| --- | --- |
| Coéquipiers | Agent double (`DoubleAgent.cs`), Balance (`Snitch.cs`), Docteur (`Doctor.cs`), Gentil Devin (`Guesser.cs`), Hackeur (`Hacker.cs`), Journaliste (`Journalist.cs`), Juge (du jeu, avec nos réglages) (`JudgePower.cs`), Maire (`Mayor.cs`), Sniffeur (`Sniffeur.cs`), Tosseur (`Tosseur.cs`), Traqueur (`Tracker.cs`), Voyante (`Voyante.cs`) |
| Imposteurs | Camoufleur (`Camouflager.cs`), Chasseur de primes (`BountyHunter.cs`), Conseillère (`Consigliere.cs`), Contremaître (`Foreman.cs`), Inhibiteur (`Inhibitor.cs`), Méchant Devin (`Guesser.cs`), Mercenaire (`Mercenary.cs`), Pingouin (`Penguin.cs`), Sorcière (`Witch.cs`), Vampire (`Vampire.cs`) |
| Neutres | Bouffon, Hitman, Pyromane, Taskito (`Neutrals.cs`), Cupidon (`Cupid.cs`) |
| Add-ons | Appât, Arbitre (`AddOns.cs`) |

Le pouvoir et les réglages de chaque rôle sont dans `site/roles.json`, affiché par le site.

Pour ajouter un rôle : hériter de `CustomRole`, l'ajouter à `CustomRoles.All`, et y répondre aux votes avec `UsesVote` si son
pouvoir passe par le vote. `ModMessage` écrit dans le chat, en privé pour un
joueur (`SendPrivate`) ou en public si la fiche du rôle le demande (`SendPublic`). Un add-on hérite de `AddOn`. Les Neutres prennent
la place de Coéquipiers, et `GameEnd.cs` gère leur victoire en solo.
Les règles du couple de Cupidon (mort liée, camp, victoire) sont dans `Couple.cs` : seul l'hôte le connaît.
Un rôle qui tue sans être Imposteur (`KillsWithPet`) passe par `PetKill.cs` : le pet sans le mod, un bouton dessiné avec le mod.
`CustomRoles.Convert` fait changer un joueur de camp en cours de partie, et `RoleChange.cs` change son rôle du jeu.
Un pouvoir qui s'active quelques secondes après le début de la partie ou d'une manche appelle `PowerWait.Start` : son joueur lit son rôle en
rouge, puis à la couleur de son camp une fois le pouvoir actif (Journaliste, Sniffeur, Pyromane, Cupidon).
Un rôle qui agit en réunion hérite de `MeetingCommandRole` : une commande du chat pour tous, et des boutons pour ceux qui ont le mod
(`MeetingButtons.cs`), qui envoient cette même commande à l'hôte.
Tous les rôles activés sont dans la partie (compositions préréglées), sauf s'il y en a plus que de joueurs de leur camp.

## Messages et commandes

`src/Chat/` répond dans le chat, en privé, à tous les joueurs du lobby, avec ou sans le mod.

- `Welcome.cs` : à l'arrivée d'un joueur, trois messages : le lobby est moddé, les rôles actifs, les commandes.
  Les rôles actifs sont renvoyés avant chaque nouvelle partie.
- `ChatCommands.cs` : `/role` donne les rôles actifs, jamais les add-ons, `/role Conseillère` ou `/r conseillere` la fiche d'un rôle.
  `/task` valide les tâches d'un Coéquipier mort (`src/Features/GhostTasks.cs`).
  `/roll`, pour l'hôte, tire une autre composition Ranked (`RankedMode.Reroll`).
- `Highlight.cs` : gras et couleurs, rouge pour les Imposteurs, bleu pour les Coéquipiers, orange pour les Neutres.
- `RoleGuide.cs` : textes de ces réponses, et recherche d'un nom sans accents ni majuscules, avec quelques fautes de frappe permises.

Sans le mod, tout le monde voit la commande écrite, mais pas la réponse. `/cmd role Conseillère` n'est envoyé qu'à l'hôte.

`!role` et `!task` marchent aussi, pour les joueurs dont un autre mod bloque les messages en `/`. `!guess` reçu par l'hôte est refusé : toute la table le lit.
Avec le mod, `!` devient `/cmd` et part directement.

## Écran de début

`src/Roles/HiddenAllies.cs` : avec le mod, un Imposteur s'y voit seul. Sans le mod, il voit ses vrais alliés. Ne jamais envoyer un allié comme Coéquipier :
une fois éjecté, un Imposteur sans le mod restait sur un écran noir (0.40.0 et 0.40.1).

## Noms des rôles

Les joueurs voient les noms français : `name` dans `site/roles.json`, qui fait référence. Le code, la base et les adresses du
site utilisent l'identifiant anglais (`id`, par exemple `sheriff`), qui ne change jamais. Un nom peut donc être modifié sans
toucher aux parties déjà enregistrées.

## Classement

`src/Stats/` note les faits de chaque partie Ranked chez l'hôte (votes, kills, éjections, verdicts, tâches) et les écrit dans
`BepInEx/config/EvenMoreRoles/parties/`. La partie est envoyée à la base, qui
calcule les points, si l'hôte est autorisé : sa clé est dans `%AppData%\EvenMoreRoles-cle-hote.txt`, jamais dans le dossier du jeu ni
dans le dépôt. Elle se crée avec `add_host` (`supabase/schema.sql`). Sans clé, le mod marche normalement et rien n'est envoyé. Le camp et l'identifiant d'un rôle du mod viennent de sa classe (`src/Roles/`).

Le mode Ranked est dans `src/Settings/RankedMode.cs`, avec ses compositions : il se coche de 10 à 12 joueurs et décide des rôles à la place de
l'hôte (`IsActive`). Ses réglages imposés sont dans `src/Settings/RankedSettings.cs` : ceux du mod remplacent la valeur lue par `Setting.Value`, ceux du jeu
sont changés dans le lobby puis rendus à l'hôte. Une partie amicale n'est suivie qu'en mémoire, pour le résumé envoyé au retour dans le lobby (`GameRecap.cs`), et jamais enregistrée. Le journal garde le rôle de chaque joueur et la fin de la partie.

Le barème est dans `points_detail` (`supabase/schema.sql`) et ses règles sur la page « Système de points » du site. Pour le
changer, modifie aussi `site/app.js`, puis relance `schema.sql` dans l'éditeur SQL de Supabase : le script
peut être relancé sans perdre les parties. Les codes ami restent privés, le site ne lit que des identifiants anonymes.

`site/` est publié par GitHub Pages à chaque fusion dans `main`.

## Compiler

SDK .NET 9 : `dotnet build -c Release`, puis copier `bin/Release/net6.0/EvenMoreRoles.dll` dans
`BepInEx/plugins/` du jeu. Ne pas le mettre à côté d'un autre mod comme `EHR.dll`.

Les images de l'écran d'accueil (`assets/home/`) sont dessinées par `tools/ecran-accueil/`. Les titres utilisent la police
Amatic SC, sous licence SIL Open Font License.

## Choisir une méthode à patcher

Dans le jeu compilé, les méthodes très courtes au code identique partagent la même adresse : en patcher une les patche toutes.
Avant d'ajouter un patch, vérifier que l'adresse (RVA) de la cible n'est qu'à elle, ou viser une méthode plus longue.

## Branches

`main` contient toujours la version à jour du mod, du site et de la base. Chaque tâche part de `main` sur une branche courte,
supprimée une fois fusionnée.
