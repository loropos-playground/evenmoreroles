-- Even More Roles : base du classement (système de points, divisions et saisons).
-- À coller dans Supabase > SQL Editor, puis « Run ». Le script peut être relancé : il garde les parties enregistrées.
--
-- ATTENTION : la première exécution efface l'ancien classement (tables players, games et game_players, Elo sur 1000).

drop function if exists submit_game(jsonb);
drop view if exists leaderboard;
drop table if exists game_players, games, players cascade;

-- ---------------------------------------------------------------- tables (privées)

-- Le code ami sert à reconnaître un joueur. Il n'est jamais lisible depuis le site, qui ne voit que l'identifiant.
create table if not exists ladder_players (
    id          uuid primary key default gen_random_uuid(),
    friend_code text not null unique,
    last_name   text not null
);

create table if not exists ladder_games (
    game_id     uuid primary key,
    season      int not null,
    mod_version text not null,
    map_id      int not null,
    started_at  timestamptz not null,
    ended_at    timestamptz not null,
    end_reason  text not null,
    meetings    int not null,
    raw         jsonb not null,
    created_at  timestamptz not null default now()
);

-- Une ligne par joueur et par saison : l'Elo repart à 300 et la série à zéro à chaque saison.
create table if not exists ladder_seasons (
    season    int not null,
    player_id uuid not null references ladder_players(id) on delete cascade,
    elo       int not null default 300,
    games     int not null default 0,
    wins      int not null default 0,
    streak    int not null default 0,   -- 3 = trois victoires de suite, -2 = deux défaites de suite
    primary key (season, player_id)
);

-- Un « invité » (joueur sans code ami) a une ligne sans player_id ni points.
create table if not exists ladder_results (
    game_id       uuid not null references ladder_games(game_id) on delete cascade,
    slot          int not null,         -- numéro du joueur dans la partie
    player_id     uuid references ladder_players(id) on delete cascade,
    season        int not null,
    name          text not null,
    color         text,
    role          text not null,
    team          text not null check (team in ('crewmate', 'impostor', 'neutral')),
    add_ons       text[] not null default '{}',
    won           boolean not null,
    death         text check (death in ('kill', 'vote', 'judge', 'left', 'other')),   -- null = vivant
    killed_by     int,                  -- slot du tueur
    death_round   int,
    lived         int not null,         -- secondes
    first_death   boolean not null default false,
    kills         int not null default 0,
    tasks_done    int not null default 0,
    tasks_total   int not null default 0,
    task_time     int,
    votes         int not null default 0,
    good_votes    int not null default 0,
    skips         int not null default 0,
    verdicts      int not null default 0,
    verdicts_ok   int not null default 0,
    sheriff_kills int not null default 0,
    sheriff_ok    int not null default 0,
    reports       int not null default 0,
    buzzes        int not null default 0,
    points        int,
    detail        jsonb,                -- [["win", 20], ["tasks_all", 10], …]
    streak_factor numeric,
    placement     boolean,
    elo_before    int,
    elo_after     int,
    primary key (game_id, slot),
    unique (game_id, player_id)
);
-- Tentatives et bonnes réponses des Devins, ajoutées après la première version de la table.
alter table ladder_results add column if not exists guesses    int not null default 0;
alter table ladder_results add column if not exists guesses_ok int not null default 0;
-- Vrai si le joueur a quitté avant la fin, vivant ou mort. `death` garde la cause de sa mort s'il était déjà mort.
alter table ladder_results add column if not exists left_game boolean not null default false;
-- Kills par marque de la Sorcière, déjà compris dans `kills`. Zéro pour les parties envoyées avant que le mod les signale.
alter table ladder_results add column if not exists mark_kills int not null default 0;
-- Vrai pour un joueur tué au premier tour, avant la première réunion : la partie ne change ni ses points ni son Elo.
-- Elle compte comme victoire ou défaite, et dans la série, mais pas parmi les 5 matchs de placement.
alter table ladder_results add column if not exists spared boolean not null default false;
update ladder_results set left_game = true where death = 'left' and not left_game;
-- Vrai pour un Coéquipier qui a voté contre le Bouffon à la réunion où celui-ci a été éjecté. Déduit des votes et des éjections.
alter table ladder_results add column if not exists jester_out boolean not null default false;
-- Vrai pour un amoureux de Cupidon qui ne gagne plus avec son camp : il suit le barème des Neutres.
alter table ladder_results add column if not exists couple boolean not null default false;
-- Parties comptées pour le placement : toutes, sauf celles où il a été tué au premier tour.
alter table ladder_seasons add column if not exists placed int not null default 0;
create index if not exists ladder_results_player on ladder_results (player_id, season);

-- Les hôtes autorisés à envoyer des parties classées. Seule l'empreinte de leur clé est gardée.
create table if not exists ladder_hosts (
    name     text primary key,
    key_hash bytea not null
);
alter table ladder_games add column if not exists host text;

-- Les parties retirées du classement (bug, triche). Gardées ici, elles ne peuvent pas être renvoyées par le mod.
create table if not exists ladder_removed (
    game_id    uuid primary key,
    raw        jsonb not null,
    removed_at timestamptz not null default now()
);

-- Autorise un hôte et donne sa clé, affichée une seule fois. À lancer dans SQL Editor : select add_host('Oropo');
-- Relancer pour le même nom remplace sa clé. Pour retirer un hôte : delete from ladder_hosts where name = 'Oropo';
create or replace function add_host(host_name text) returns text
language plpgsql set search_path = public as $$
declare
    v_key text := replace(gen_random_uuid()::text || gen_random_uuid()::text, '-', '');
begin
    insert into ladder_hosts (name, key_hash) values (host_name, sha256(convert_to(v_key, 'UTF8')))
    on conflict (name) do update set key_hash = excluded.key_hash;
    return v_key;
end;
$$;

-- ---------------------------------------------------------------- saisons

-- La saison 1 commence le 26/12/2026 à minuit (heure de Paris). Chaque saison dure 3 mois.
create or replace function season_start(n int) returns timestamptz
language sql stable set search_path = public as $$
    select (timestamp '2026-12-26' + make_interval(months => 3 * (n - 1))) at time zone 'Europe/Paris'
$$;

create or replace function season_of(t timestamptz) returns int
language sql stable set search_path = public as $$
    select coalesce(max(n), 1) from generate_series(1, 400) n where season_start(n) <= t
$$;

-- ---------------------------------------------------------------- barème

-- Détail des points d'un joueur, avant les multiplicateurs. `r` contient les faits de la partie.
-- Un amoureux suit le barème des Neutres : 40 ou -10, sans les points de vote, de kill ou de tâches de son ancien camp.
create or replace function points_detail(r ladder_results, jester_vote boolean, ejections int) returns jsonb
language sql immutable set search_path = public as $$
    select coalesce(jsonb_agg(jsonb_build_array(k, p) order by i), '[]') from (select case when r.couple then 'neutral' else r.team end as team) t
    cross join lateral (values
        (1, case when r.won then 'win' else 'loss' end,
            case when t.team = 'neutral' then case when r.won then 40 else -10 end
                 else case when r.won then 20 else -20 end end),
        -- Quitter avant la fin, vivant ou mort : défaite sèche, sans aucune action comptée, ni bonus ni malus.
        (2, 'votes',       case when t.team = 'crewmate' and not r.left_game then least(6, 2 * r.good_votes) end),
        (3, 'jester',      case when t.team = 'crewmate' and not r.left_game and jester_vote then -5 end),
        -- Le Bouffon a été éjecté avec sa voix : 5 points de perte en plus de ceux du vote.
        (3.5, 'jester_out', case when t.team = 'crewmate' and not r.left_game and r.jester_out then -5 end),
        (4, 'ejections',   case when t.team = 'impostor' and not r.left_game then 3 * ejections end),
        (5, 'kills',       case when t.team = 'impostor' and not r.left_game then least(8, 2 * (r.kills - r.mark_kills)) end),
        -- Kill par marque : 3 points chacun, sans maximum, à la place des 2 points d'un kill.
        (5, 'mark_kills', case when t.team = 'impostor' and not r.left_game then 3 * r.mark_kills end),
        (6, 'judge_ok',    case when not r.left_game then 3 * r.verdicts_ok end),
        (7, 'judge_bad',   case when not r.left_game then -3 * (r.verdicts - r.verdicts_ok) end),
        (8, 'sheriff_ok',  case when not r.left_game then 4 * r.sheriff_ok end),
        (9, 'sheriff_bad', case when not r.left_game then -4 * (r.sheriff_kills - r.sheriff_ok) end),
        -- Le Méchant Devin n'est pas compté ici : ses bonnes réponses sont déjà des kills d'Imposteur.
        (10, 'guess_ok',   case when lower(r.role) = 'nice-guesser' and not r.left_game then 4 * r.guesses_ok end),
        (11, 'guess_bad',  case when lower(r.role) = 'nice-guesser' and not r.left_game then -4 * (r.guesses - r.guesses_ok) end),
        (12, 'tasks_all',  case when t.team = 'crewmate' and not r.left_game and r.tasks_total > 0
                                 and r.tasks_done >= r.tasks_total then 10 end),
        (13, 'tasks_half', case when t.team = 'crewmate' and not r.left_game and r.tasks_total > 0
                                 and r.tasks_done < r.tasks_total and 2 * r.tasks_done >= r.tasks_total then 5 end),
        (14, 'alive',      case when r.death is null and not r.left_game then 3 end)
    ) v(i, k, p) where p <> 0
$$;

-- Victoires : ×1, ×1,1, puis ×1,2. Défaites : ×1, puis +0,1 par défaite, jusqu'à ×1,5.
create or replace function streak_factor(streak int) returns numeric
language sql immutable set search_path = public as $$
    select 1 + 0.1 * case when streak > 0 then least(2, streak - 1) else least(5, -streak - 1) end
$$;

-- ---------------------------------------------------------------- réception d'une partie

-- Calcule les points d'une partie enregistrée, puis met à jour l'Elo et les séries de sa saison.
create or replace function score_game(v_game uuid) returns void
language plpgsql set search_path = public as $$
declare
    payload  jsonb;
    v_season int;
    r        ladder_results;
    v_state  ladder_seasons;
    v_sum    int;
    v_streak int;
begin
    select raw, season into payload, v_season from ladder_games where game_id = v_game;

    -- Les points. Les invités n'en ont pas.
    for r in select * from ladder_results where game_id = v_game and player_id is not null order by slot loop
        insert into ladder_seasons (season, player_id) values (v_season, r.player_id) on conflict do nothing;
        select * into v_state from ladder_seasons where season = v_season and player_id = r.player_id;

        r.jester_out := r.team = 'crewmate' and exists (
            select 1 from jsonb_to_recordset(payload->'votes') v(meeting int, voter int, target int, target_role text)
            join jsonb_to_recordset(payload->'ejections') e(meeting int, target int) on e.meeting = v.meeting and e.target = v.target
            where v.voter = r.slot and lower(v.target_role) = 'jester');

        -- Tué au premier tour par un autre joueur, ou mort avec son amoureux (« other ») : seuls les victoires, les défaites et la série bougent. Celui qui quitte ensuite garde sa défaite.
        r.spared := coalesce(r.death_round = 1 and not r.left_game and ((r.death = 'kill' and r.killed_by <> r.slot) or r.death = 'other'), false);
        if r.spared then
            update ladder_results set spared = true, jester_out = r.jester_out, detail = '[]', placement = v_state.placed < 5, streak_factor = 1,
                points = 0, elo_before = v_state.elo, elo_after = v_state.elo
            where game_id = v_game and slot = r.slot;
            update ladder_seasons set games = games + 1, wins = wins + r.won::int,
                streak = case when r.won then greatest(streak, 0) + 1 else least(streak, 0) - 1 end
            where season = v_season and player_id = r.player_id;
            continue;
        end if;

        r.detail := points_detail(r,
            exists (select 1 from jsonb_to_recordset(payload->'votes') x(voter int, target_role text)
                    where voter = r.slot and lower(target_role) = 'jester'),
            (select count(distinct e.meeting)::int
             from jsonb_to_recordset(payload->'ejections') e(meeting int, target int, target_team text)
             join jsonb_to_recordset(payload->'votes') v(meeting int, voter int, target int)
               on v.meeting = e.meeting and v.target = e.target
             where v.voter = r.slot and e.target_team = 'crewmate'));

        select sum((d->>1)::int) into v_sum from jsonb_array_elements(r.detail) d;
        v_sum := case when r.won then greatest(1, v_sum) else least(-1, v_sum) end;
        v_streak := case when r.won then greatest(v_state.streak, 0) + 1 else least(v_state.streak, 0) - 1 end;

        r.placement := v_state.placed < 5;
        r.streak_factor := streak_factor(v_streak);
        r.points := round(v_sum * r.streak_factor * case when r.placement then 2.5 else 1 end);
        r.elo_before := v_state.elo;
        r.elo_after := greatest(0, v_state.elo + r.points);

        update ladder_results set spared = false, jester_out = r.jester_out, detail = r.detail, placement = r.placement, streak_factor = r.streak_factor,
            points = r.points, elo_before = r.elo_before, elo_after = r.elo_after
        where game_id = v_game and slot = r.slot;
        update ladder_seasons set elo = r.elo_after, games = games + 1, placed = placed + 1, wins = wins + r.won::int, streak = v_streak
        where season = v_season and player_id = r.player_id;
    end loop;
end;
$$;

-- Le mod envoie les faits bruts, les points sont calculés ici.
-- Sans la clé d'un hôte autorisé, la partie est refusée (erreur 403) : la clé publique du site ne suffit pas.
-- Avec "test": true, la partie est un essai : tous les nombres de joueurs passent et elle va dans la saison 0,
-- à part des vraies saisons. Aucun Elo ni aucune série réelle ne bouge.
-- Réponses : « ok », « ok_test », « already_received » (renvoi après une coupure) ou « unranked » (moins de 10 joueurs).
create or replace function submit_game(payload jsonb, host_key text default null) returns text
language plpgsql security definer set search_path = public as $$
declare
    v_game   uuid := (payload->>'game_id')::uuid;
    v_start  timestamptz := (payload->>'started_at')::timestamptz;
    v_end    timestamptz := (payload->>'ended_at')::timestamptz;
    v_host   text;
    v_test   boolean := coalesce(payload->'test' = 'true'::jsonb, false);
    v_season int;
begin
    select name into v_host from ladder_hosts where key_hash = sha256(convert_to(host_key, 'UTF8'));
    if v_host is null then
        raise sqlstate 'PT403' using message = 'hôte non autorisé';
    end if;

    -- Une partie à la fois : les Elo dépendent de l'ordre.
    perform pg_advisory_xact_lock(hashtext('submit_game'));

    if v_game is null or v_start is null or v_end is null or v_end < v_start or v_end > now() + interval '1 day' then
        raise exception 'partie invalide';
    end if;
    if exists (select 1 from ladder_games where game_id = v_game) or exists (select 1 from ladder_removed where game_id = v_game) then return 'already_received'; end if;
    if not v_test and jsonb_array_length(payload->'players') < 10 then return 'unranked'; end if;

    v_season := case when v_test then 0 else season_of(v_end) end;
    insert into ladder_games (game_id, season, mod_version, map_id, started_at, ended_at, end_reason, meetings, raw, host)
    values (v_game, v_season, payload->>'mod_version', (payload->>'map_id')::int, v_start, v_end,
            payload->>'end_reason', coalesce((payload->>'meetings')::int, 0), payload, v_host);

    insert into ladder_players (friend_code, last_name)
    select x->>'friend_code', x->>'name' from jsonb_array_elements(payload->'players') x
    where coalesce(x->>'friend_code', '') <> ''
    on conflict (friend_code) do update set last_name = excluded.last_name
        -- Un essai ne change pas le nom d'un joueur déjà classé.
        where not v_test or not exists (select 1 from ladder_seasons s where s.player_id = ladder_players.id and s.season > 0);

    -- Les faits, joueur par joueur.
    insert into ladder_results (game_id, slot, player_id, season, name, color, role, team, add_ons, won, death, killed_by,
        death_round, lived, first_death, kills, tasks_done, tasks_total, task_time, votes, good_votes, skips,
        verdicts, verdicts_ok, sheriff_kills, sheriff_ok, reports, buzzes, guesses, guesses_ok, left_game, mark_kills, couple)
    select v_game, p.slot, pl.id, v_season, p.name, p.color, p.role, p.team, coalesce(p.add_ons, '{}'),
        p.won and not lf.gone, p.death, p.killed_by, p.death_round,
        coalesce(p.lived, extract(epoch from v_end - v_start)::int), coalesce(p.first_death, false),
        k.kills, coalesce(p.tasks_done, 0), coalesce(p.tasks_total, 0), p.task_time,
        vo.votes, vo.good, vo.skips, ve.total, ve.ok,
        case when lower(p.role) = 'sheriff' then k.kills else 0 end,
        case when lower(p.role) = 'sheriff' then k.guilty else 0 end,
        coalesce(p.reports, 0), coalesce(p.buzzes, 0), coalesce(p.guesses, 0), coalesce(p.guesses_ok, 0), lf.gone, k.marks, coalesce(p.couple, false)
    from jsonb_to_recordset(payload->'players') p(slot int, friend_code text, name text, color text, role text, team text,
        add_ons text[], won boolean, death text, killed_by int, death_round int, lived int, first_death boolean,
        tasks_done int, tasks_total int, task_time int, reports int, buzzes int, guesses int, guesses_ok int, "left" boolean, couple boolean)
    left join ladder_players pl on pl.friend_code = p.friend_code
    -- Avant la 0.39.7, le mod ne signale que le départ d'un joueur vivant, avec death = "left".
    cross join lateral (select coalesce(p."left", false) or p.death is not distinct from 'left' as gone) lf
    cross join lateral (
        select count(*)::int as kills, (count(*) filter (where victim_team <> 'crewmate'))::int as guilty,
               (count(*) filter (where manner = 'mark'))::int as marks
        from jsonb_to_recordset(payload->'kills') x(killer int, victim int, victim_team text, manner text)
        where killer = p.slot and victim <> killer) k
    cross join lateral (
        -- Un seul vote par meeting. Voter le Jester n'est jamais un bon vote.
        select (count(*) filter (where target is not null))::int as votes,
               (count(*) filter (where target is null))::int as skips,
               (count(*) filter (where target_team in ('impostor', 'neutral') and lower(target_role) <> 'jester'))::int as good
        from (select distinct on (meeting) * from jsonb_to_recordset(payload->'votes')
              x(meeting int, voter int, target int, target_team text, target_role text) where voter = p.slot) x) vo
    cross join lateral (
        select count(*)::int as total, (count(*) filter (where target_team <> 'crewmate'))::int as ok
        from jsonb_to_recordset(payload->'verdicts') x(judge int, target int, target_team text) where judge = p.slot) ve;

    perform score_game(v_game);

    return case when v_test then 'ok_test' else 'ok' end;
end;
$$;

-- Recalcule les points, l'Elo et les séries d'une saison, dans l'ordre d'arrivée des parties.
create or replace function recalculate_season(v_season int) returns int
language plpgsql set search_path = public as $$
declare
    v_id    uuid;
    v_count int := 0;
begin
    perform pg_advisory_xact_lock(hashtext('submit_game'));
    delete from ladder_seasons where season = v_season;
    for v_id in select game_id from ladder_games where season = v_season order by created_at, ended_at loop
        perform score_game(v_id);
        v_count := v_count + 1;
    end loop;
    return v_count;
end;
$$;

-- Retire une partie, puis recalcule l'Elo et les séries de toute sa saison, dans l'ordre d'arrivée des parties.
-- À lancer dans SQL Editor : select remove_game('identifiant de la partie');
create or replace function remove_game(v_game uuid) returns text
language plpgsql set search_path = public as $$
declare
    v_season int;
    v_count  int;
begin
    perform pg_advisory_xact_lock(hashtext('submit_game'));
    select season into v_season from ladder_games where game_id = v_game;
    if v_season is null then raise exception 'partie introuvable : %', v_game; end if;

    insert into ladder_removed (game_id, raw) select game_id, raw from ladder_games where game_id = v_game;
    delete from ladder_games where game_id = v_game;
    v_count := recalculate_season(v_season);
    delete from ladder_players p where not exists (select 1 from ladder_results x where x.player_id = p.id);
    return 'partie retirée, ' || v_count || ' partie(s) recalculée(s)';
end;
$$;

-- Efface toutes les parties d'essai, et les joueurs qui n'ont rien d'autre. À lancer dans SQL Editor : select delete_test_games();
create or replace function delete_test_games() returns text
language plpgsql set search_path = public as $$
declare
    v_games int;
begin
    delete from ladder_games where season = 0;
    get diagnostics v_games = row_count;
    delete from ladder_seasons where season = 0;
    delete from ladder_players p
    where not exists (select 1 from ladder_seasons s where s.player_id = p.id)
      and not exists (select 1 from ladder_results x where x.player_id = p.id);
    return v_games || ' partie(s) d''essai effacée(s)';
end;
$$;

-- ---------------------------------------------------------------- lecture par le site

drop view if exists season_info, leaderboard, season_history, match_results, leaderboard_test, match_results_test;

create view season_info as
select s.n as season, season_start(s.n) as starts_at, season_start(s.n + 1) as ends_at
from (select season_of(now()) as n) s;

-- Tous les joueurs, avec leur saison en cours. L'Elo reste caché (null) pendant le placement.
create view leaderboard as
select p.id, p.last_name, coalesce(s.games, 0) as games, coalesce(s.wins, 0) as wins, coalesce(s.streak, 0) as streak,
       case when s.placed >= 5 then s.elo end as elo,
       coalesce(s.placed, 0) as placed
from ladder_players p
left join ladder_seasons s on s.player_id = p.id and s.season = season_of(now())
-- Sans les joueurs qui n'ont que des essais.
where exists (select 1 from ladder_seasons x where x.player_id = p.id and x.season > 0);

-- Elo final de chaque saison terminée, pour les joueurs qui ont fini leur placement.
create view season_history as
select player_id, season, elo, games, wins from ladder_seasons
where season > 0 and season < season_of(now()) and placed >= 5;

-- Une ligne par joueur et par partie. Les points sont cachés tant que le placement de la saison n'est pas fini.
create view match_results as
select r.game_id, r.player_id, r.season, g.map_id, g.ended_at, extract(epoch from g.ended_at - g.started_at)::int as length,
       r.color, r.role, r.team, r.add_ons, r.won, r.death, k.player_id as killed_by, k.name as killer_name,
       r.death_round, r.lived, r.first_death, r.kills, r.tasks_done, r.tasks_total, r.task_time,
       r.votes, r.good_votes, r.skips, r.verdicts, r.verdicts_ok, r.sheriff_kills, r.sheriff_ok, r.reports, r.buzzes,
       r.guesses, r.guesses_ok, r.left_game, r.spared, r.mark_kills, r.jester_out,
       r.placement,
       case when s.placed >= 5 then r.points end as points,
       case when s.placed >= 5 then r.detail end as detail,
       case when s.placed >= 5 then r.streak_factor end as streak_factor,
       case when s.placed >= 5 then r.elo_before end as elo_before,
       case when s.placed >= 5 then r.elo_after end as elo_after
from ladder_results r
join ladder_games g using (game_id)
join ladder_seasons s on s.season = r.season and s.player_id = r.player_id
left join ladder_results k on k.game_id = r.game_id and k.slot = r.killed_by
where r.season > 0;

-- Les essais, avec les mêmes colonnes. Elo et points sont visibles dès la première partie.
-- La saison affichée est celle en cours, pour que le site les lise comme de vraies parties.
create view leaderboard_test as
select p.id, p.last_name, s.games, s.wins, s.streak, s.elo, s.placed
from ladder_players p
join ladder_seasons s on s.player_id = p.id and s.season = 0;

create view match_results_test as
select r.game_id, r.player_id, season_of(now()) as season, g.map_id, g.ended_at, extract(epoch from g.ended_at - g.started_at)::int as length,
       r.color, r.role, r.team, r.add_ons, r.won, r.death, k.player_id as killed_by, k.name as killer_name,
       r.death_round, r.lived, r.first_death, r.kills, r.tasks_done, r.tasks_total, r.task_time,
       r.votes, r.good_votes, r.skips, r.verdicts, r.verdicts_ok, r.sheriff_kills, r.sheriff_ok, r.reports, r.buzzes,
       r.guesses, r.guesses_ok, r.left_game, r.spared, r.mark_kills, r.jester_out,
       r.placement,
       r.points,
       r.detail,
       r.streak_factor,
       r.elo_before,
       r.elo_after
from ladder_results r
join ladder_games g using (game_id)
join ladder_seasons s on s.season = r.season and s.player_id = r.player_id
left join ladder_results k on k.game_id = r.game_id and k.slot = r.killed_by
where r.season = 0;

-- ---------------------------------------------------------------- sécurité

-- Le site et le mod utilisent la clé publique (rôle anon) : elle lit les vues. Envoyer une partie demande aussi une clé d'hôte.
alter table ladder_players enable row level security;
alter table ladder_games   enable row level security;
alter table ladder_seasons enable row level security;
alter table ladder_results enable row level security;
alter table ladder_hosts   enable row level security;
alter table ladder_removed enable row level security;
revoke all on ladder_players, ladder_games, ladder_seasons, ladder_results, ladder_hosts, ladder_removed from anon, authenticated;
revoke all on season_info, leaderboard, season_history, match_results, leaderboard_test, match_results_test from anon, authenticated;
grant select on season_info, leaderboard, season_history, match_results, leaderboard_test, match_results_test to anon, authenticated;
revoke all on function submit_game(jsonb, text), add_host(text), delete_test_games(), score_game(uuid), recalculate_season(int), remove_game(uuid), points_detail(ladder_results, boolean, int), streak_factor(int) from public, anon, authenticated;
grant execute on function submit_game(jsonb, text) to anon;

-- Les règles actuelles s'appliquent aussi aux parties déjà enregistrées.
select recalculate_season(season) as parties_recalculees from (select distinct season from ladder_games) g;
