# Even More Roles

Mod Among Us construit fonctionnalité par fonctionnalité. L'hôte a le mod ; les autres joueurs
peuvent l'installer pour avoir plus d'informations à l'écran, ou jouer avec le jeu normal.

## Fonctionnalités

| Fichier | Rôle | Qui en profite |
| --- | --- | --- |
| `src/Features/FineSettings.cs` | Vision et vitesse par 0,1, cooldown de kill par 0,5 s, durées de réunion par 1 s (Maj : dix fois plus vite) | Tout le lobby, si l'hôte a le mod |
| `src/Features/DeadRoleInfo.cs` | Rôle et tâches de chaque joueur une fois mort | Joueurs avec le mod |
| `src/Features/DeadZoom.cs` | Dézoom à la molette une fois mort | Joueurs avec le mod |

## Compiler

SDK .NET 9 : `dotnet build -c Release`, puis copier `bin/Release/net6.0/EvenMoreRoles.dll` dans
`BepInEx/plugins/` du jeu. Ne pas le mettre à côté d'un autre mod comme `EHR.dll`.

`site/` et `supabase/` contiennent le site et la base du classement. L'ancienne version, basée sur
Endless Host Roles, reste sur les branches `main`, `slim` et `claude/project-thread-mw9ork`.

Ce mod n'est pas affilié à Among Us ni à Innersloth LLC, et son contenu n'est ni approuvé ni
sponsorisé par Innersloth LLC. Certains éléments sont la propriété d'Innersloth LLC. © Innersloth LLC.

Mentions des projets dont ce mod s'inspire : [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md).
