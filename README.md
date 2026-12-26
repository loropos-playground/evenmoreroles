# Even More Roles

Mod Among Us **host-only** : seul l'hôte de la partie installe le mod, et tous les joueurs profitent des nouveaux rôles, y compris sur Epic, mobile, Switch, PlayStation et Xbox. Les joueurs PC qui installent aussi le mod auront à terme une interface plus riche.

Basé sur [Endless Host Roles](https://github.com/Gurge44/EndlessHostRoles) (EHR) de Gurge44, sous licence GPL-3.0. Instantané importé : commit `8e4ca95` du 19/12/2026. Le README d'origine est dans [docs/EHR-README.md](docs/EHR-README.md).

> Ce mod n'est pas affilié à Innersloth LLC.

## Ce qu'on ajoute à EHR

- **Ladder** : chez l'hôte, chaque partie d'au moins 10 joueurs est envoyée à Supabase. L'envoi depuis cette ancienne base ([`Modules/Ladder/`](Modules/Ladder)) n'est plus compatible : il est refait dans le nouveau mod.
- **Site** : classement par saison, système de points, fiches des joueurs et des rôles, favoris sans compte, dans [`site/`](site). Ajouter `?exemple` à l'adresse affiche des joueurs et des parties fictifs.
- À venir : affichage allégé pour les joueurs sans mod, interface dédiée pour les joueurs avec mod, rôles ajustés au draft, nouveaux rôles (DeathTask, Doller…).

## Installer le mod (hôte)

1. Télécharger BepInEx 6 IL2CPP (build 735 ou plus récent, Windows x64) et le dézipper dans le dossier du jeu : Steam > Among Us > Gérer > Parcourir les fichiers locaux.
2. Lancer le jeu une fois, puis le fermer.
3. Copier `EHR.dll` dans `BepInEx/plugins/`.
4. Lancer Among Us normalement depuis Steam et créer une partie.

## Compiler

Il faut le [SDK .NET 10](https://dotnet.microsoft.com/download) (EHR utilise des fonctionnalités C# récentes, la cible reste .NET 6).

```bash
dotnet build EHR.csproj -c IL2CPP
```

Le fichier produit est `bin/IL2CPP/net6.0/EHR.dll`. Pour copier directement dans le jeu, crée un `local.props` à partir de `local.props.example` avec le chemin de ton dossier Among Us.

## Brancher le ladder (Supabase)

1. Créer un projet gratuit sur [supabase.com](https://supabase.com).
2. Dans **SQL Editor**, coller [`supabase/schema.sql`](supabase/schema.sql) et cliquer sur **Run**. Le script peut être relancé sans risque.
3. Dans **Project Settings > API**, copier l'URL du projet et la clé `anon`.
4. Sur le PC de l'hôte, ouvrir le fichier de config BepInEx du mod (`BepInEx/config/com.gurge44.endlesshostroles.cfg`) et remplir la section `[Ladder]` : `SupabaseUrl` et `SupabaseAnonKey`.

Sans configuration, les parties restent dans `BepInEx/config/ladder/pending/` et seront envoyées dès que Supabase est configuré. Une partie renvoyée deux fois n'est comptée qu'une fois.

**Points** : le mod envoie les faits de la partie et la base calcule les points (`points_detail` dans `supabase/schema.sql`). Un seul Elo par joueur, caché pendant 5 matchs de placement (départ à 300, points ×2,5), neuf divisions, et une remise au départ à chaque saison de 3 mois. Une partie est classée à partir de 10 joueurs. Les règles complètes sont sur la page « Système de points » du site : si tu changes le barème dans `schema.sql`, change-la aussi dans `site/app.js` et `site/demo.js`.

Le script efface l'ancien classement (Elo sur 1000) à sa première exécution. Les codes ami restent privés : le site ne lit que des vues avec un identifiant anonyme.

## Mettre le site en ligne

1. Remplir [`site/config.js`](site/config.js) avec l'URL et la clé `anon` Supabase (la clé ne permet que de lire).
2. Publier le dossier `site/` sur un hébergeur statique gratuit : Netlify (glisser-déposer le dossier), Cloudflare Pages ou Vercel. GitHub Pages marche aussi si le dépôt devient public.

Sans configuration, le site affiche des données de démonstration.
