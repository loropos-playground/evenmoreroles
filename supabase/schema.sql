-- Ladder Among Us : schéma Supabase
-- À coller dans Supabase > SQL Editor, puis "Run".

create table if not exists players (
    friend_code      text primary key,
    last_name        text not null,
    rating           numeric not null default 1000,
    rating_crewmate  numeric not null default 1000,
    rating_impostor  numeric not null default 1000,
    rating_neutral   numeric not null default 1000,
    rating_coven     numeric not null default 1000,
    games_played     int not null default 0,
    wins             int not null default 0,
    kills            int not null default 0,
    updated_at       timestamptz not null default now()
);

create table if not exists games (
    game_id      uuid primary key,
    mod_version  text not null,
    map_id       int not null,
    started_at   timestamptz not null,
    ended_at     timestamptz not null,
    end_reason   text not null,
    meetings     int not null default 0,
    raw          jsonb not null,
    created_at   timestamptz not null default now()
);

create table if not exists game_players (
    game_id       uuid references games(game_id) on delete cascade,
    friend_code   text references players(friend_code),
    name          text not null,
    role          text not null,
    add_ons       text[] not null default '{}',
    team          text not null check (team in ('crewmate', 'impostor', 'neutral', 'coven')),
    won           boolean not null,
    survived      boolean not null,
    kills         int not null default 0,
    tasks_done    int not null default 0,
    tasks_total   int not null default 0,
    ejected       boolean not null default false,
    disconnected  boolean not null default false,
    death_reason  text,
    killed_by     text,
    rating_before numeric not null,
    rating_after  numeric not null,
    primary key (game_id, friend_code)
);

-- Classement public, lisible par la page web du ladder.
create or replace view leaderboard as
select friend_code, last_name, round(rating) as rating,
       round(rating_crewmate) as rating_crewmate,
       round(rating_impostor) as rating_impostor,
       round(rating_neutral) as rating_neutral,
       round(rating_coven) as rating_coven,
       games_played, wins,
       case when games_played > 0 then round(100.0 * wins / games_played, 1) else 0 end as win_rate,
       kills
from players
where games_played > 0
order by rating desc;

-- Sécurité : personne n'écrit directement dans les tables, tout passe par submit_game.
alter table players enable row level security;
alter table games enable row level security;
alter table game_players enable row level security;
drop policy if exists "lecture publique players" on players;
create policy "lecture publique players" on players for select using (true);
drop policy if exists "lecture publique games" on games;
create policy "lecture publique games" on games for select using (true);
drop policy if exists "lecture publique game_players" on game_players;
create policy "lecture publique game_players" on game_players for select using (true);

-- Reçoit une partie envoyée par le mod et met à jour les Elo.
-- Elo par équipe : chaque joueur est comparé à la moyenne de ses adversaires.
create or replace function submit_game(payload jsonb)
returns void
language plpgsql
security definer
set search_path = public
as $$
declare
    k constant numeric := 32;
    p jsonb;
    v_team text;
    v_rating numeric;
    v_opp numeric;
    v_expected numeric;
    v_score numeric;
    v_new numeric;
begin
    -- Partie déjà reçue : on ignore (renvoi après coupure réseau).
    if exists (select 1 from games where game_id = (payload->>'game_id')::uuid) then
        return;
    end if;

    -- Partie trop courte ou trop peu de joueurs : non classée.
    if jsonb_array_length(payload->'players') < 4 then
        return;
    end if;

    insert into games (game_id, mod_version, map_id, started_at, ended_at, end_reason, meetings, raw)
    values ((payload->>'game_id')::uuid, payload->>'mod_version', (payload->>'map_id')::int,
            (payload->>'started_at')::timestamptz, (payload->>'ended_at')::timestamptz,
            payload->>'end_reason', coalesce((payload->>'meetings')::int, 0), payload);

    -- Crée les joueurs inconnus.
    insert into players (friend_code, last_name)
    select x->>'friend_code', x->>'name'
    from jsonb_array_elements(payload->'players') x
    where coalesce(x->>'friend_code', '') <> ''
    on conflict (friend_code) do update set last_name = excluded.last_name;

    -- Note de départ de chaque joueur, figée avant les mises à jour.
    drop table if exists tmp_ratings;
    create temp table tmp_ratings on commit drop as
    select x->>'friend_code' as friend_code, x->>'team' as team, pl.rating
    from jsonb_array_elements(payload->'players') x
    join players pl on pl.friend_code = x->>'friend_code';

    for p in select * from jsonb_array_elements(payload->'players')
    loop
        continue when coalesce(p->>'friend_code', '') = '';

        v_team := p->>'team';
        select rating into v_rating from tmp_ratings where friend_code = p->>'friend_code';
        select coalesce(avg(rating), 1000) into v_opp from tmp_ratings
            where team <> v_team or (v_team = 'neutral' and friend_code <> p->>'friend_code');

        v_expected := 1 / (1 + power(10, (v_opp - v_rating) / 400));
        v_score := case when (p->>'won')::boolean then 1 else 0 end;
        v_new := v_rating + k * (v_score - v_expected);

        update players set
            rating = v_new,
            rating_crewmate = rating_crewmate + case when v_team = 'crewmate' then k * (v_score - v_expected) else 0 end,
            rating_impostor = rating_impostor + case when v_team = 'impostor' then k * (v_score - v_expected) else 0 end,
            rating_neutral  = rating_neutral  + case when v_team = 'neutral'  then k * (v_score - v_expected) else 0 end,
            rating_coven    = rating_coven    + case when v_team = 'coven'    then k * (v_score - v_expected) else 0 end,
            games_played = games_played + 1,
            wins = wins + v_score::int,
            kills = kills + coalesce((p->>'kills')::int, 0),
            updated_at = now()
        where friend_code = p->>'friend_code';

        insert into game_players (game_id, friend_code, name, role, add_ons, team, won, survived, kills,
                                  tasks_done, tasks_total, ejected, disconnected, death_reason, killed_by,
                                  rating_before, rating_after)
        values ((payload->>'game_id')::uuid, p->>'friend_code', p->>'name', p->>'role',
                coalesce(array(select jsonb_array_elements_text(p->'add_ons')), '{}'), v_team,
                (p->>'won')::boolean, (p->>'survived')::boolean, coalesce((p->>'kills')::int, 0),
                coalesce((p->>'tasks_done')::int, 0), coalesce((p->>'tasks_total')::int, 0),
                coalesce(p->>'death_reason', '') = 'Vote', coalesce((p->>'disconnected')::boolean, false),
                p->>'death_reason', p->>'killed_by', v_rating, v_new);
    end loop;
end;
$$;

grant execute on function submit_game(jsonb) to anon;
grant select on leaderboard to anon;
-- Lecture seule pour le site (fiche joueur, historique). Les écritures restent interdites.
grant select on players, games, game_players to anon;
