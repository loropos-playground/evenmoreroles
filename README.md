# LadderMod (Among Us)

Mod Among Us (PC, Steam) qui ajoute de nouveaux rôles, des options réglables dans le lobby, et un ladder alimenté par les stats des parties.

Base technique : BepInEx 6 (IL2CPP) + Reactor 2.5 + [MiraAPI](https://github.com/All-Of-Us-Mods/MiraAPI) 0.6.1, en C# / .NET 6.
Tous les joueurs du lobby doivent avoir le mod, dans la même version.

## Contenu de la version 0.1

- **Sheriff** (Crewmate) : pas de tâches, peut tirer sur un joueur à partir du 2e round. Si la cible est Crewmate, le Sheriff meurt avec elle. Options : cooldown, nombre de tirs, tir dès le 1er round, tir sur les Neutrals.
- **Jester** (Neutral) : gagne seul s'il est éjecté par un vote. Option : bouton d'urgence autorisé ou non.
- **Stats** : chez l'hôte, chaque partie est enregistrée en JSON (rôle, équipe, victoire, kills, tâches, éjection, déconnexion) puis envoyée à Supabase si c'est configuré.
- **Ladder** : Elo global + Elo par camp (Crewmate, Impostor, Neutral), calculé côté Supabase.

## Installer le mod pour jouer

1. Télécharger BepInEx 6 IL2CPP (build 735 ou plus récent) pour Windows x64 et le dézipper dans le dossier du jeu (Steam > Among Us > Gérer > Parcourir les fichiers locaux).
2. Lancer le jeu une fois pour que BepInEx s'installe, puis le fermer.
3. Copier dans `BepInEx/plugins/` : `Reactor.dll`, `MiraAPI.dll` et `LadderMod.dll`.
4. Relancer le jeu. Les rôles et leurs options apparaissent dans le menu des réglages du lobby.

## Compiler le mod

Il faut le [SDK .NET 8](https://dotnet.microsoft.com/download) (il compile aussi les projets .NET 6).

```bash
dotnet build LadderMod/LadderMod.csproj -c Release
# ou, pour copier directement dans le jeu :
dotnet build LadderMod/LadderMod.csproj -c Release -p:AmongUs="C:\Program Files (x86)\Steam\steamapps\common\Among Us"
```

Le fichier produit est `LadderMod/bin/Release/net6.0/LadderMod.dll`.

## Brancher le ladder (Supabase)

1. Créer un projet gratuit sur [supabase.com](https://supabase.com).
2. Dans **SQL Editor**, coller le contenu de [`supabase/schema.sql`](supabase/schema.sql) et cliquer sur **Run**.
3. Dans **Project Settings > API**, copier l'URL du projet et la clé `anon` (publique).
4. Sur le PC de l'hôte, ouvrir `BepInEx/config/laddermod.cfg` (créé au premier lancement) et remplir `SupabaseUrl` et `SupabaseAnonKey`.

Sans configuration, les parties sont gardées dans `BepInEx/config/laddermod/games/pending/` et seront envoyées dès que Supabase est configuré.
Le classement se lit dans la vue `leaderboard`. Une partie avec moins de 4 joueurs n'est pas classée.

## Structure

```
LadderMod/
├── LadderModPlugin.cs      point d'entrée BepInEx
├── RoundTracker.cs         compte les meetings (règles "après le 1er round")
├── Roles/                  un fichier par rôle (+ événements liés)
├── Options/Roles/          options de lobby de chaque rôle
├── Buttons/                boutons d'action des rôles
├── GameOver/               conditions de victoire spéciales
├── Stats/                  collecte des stats et envoi à Supabase
└── Resources/              icônes et traductions (fr_FR, en_US)
supabase/schema.sql         tables, vue leaderboard, calcul Elo
```

## Prochaines étapes

- Réglages de base du jeu supplémentaires dans le lobby.
- Les autres rôles du draft, par vagues (Impostors, Crewmates, Neutrals, Add-ons).
- Page web du classement.
- Sécuriser l'envoi des stats (aujourd'hui, toute personne ayant la clé `anon` peut envoyer une partie).

> Ce mod n'est pas affilié à Innersloth LLC.
