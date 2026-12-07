-- Beograd 42 — leaderboard u Supabase-u.
-- Anon kljuc sme samo da cita sve rezultate i da upise novi; izmena i brisanje su zabranjeni.

create table if not exists public.scores (
  id         bigint generated always as identity primary key,
  player_name text not null check (char_length(player_name) between 1 and 20),
  difficulty  text not null check (difficulty in ('5k', '21k', '42k')),
  route_km    int  not null,
  time_ms     int  not null check (time_ms > 0),
  created_at  timestamptz not null default now()
);

-- rangiranje: najbolje vreme za datu tezinu i duzinu
create index if not exists scores_ranking_idx
  on public.scores (difficulty, route_km, time_ms);

alter table public.scores enable row level security;

-- ciscenje starih politika da skripta moze da se pokrene vise puta
drop policy if exists "scores_select_all" on public.scores;
drop policy if exists "scores_insert_anon" on public.scores;

create policy "scores_select_all"
  on public.scores
  for select
  to anon, authenticated
  using (true);

create policy "scores_insert_anon"
  on public.scores
  for insert
  to anon, authenticated
  with check (
    char_length(player_name) between 1 and 20
    and difficulty in ('5k', '21k', '42k')
    and route_km > 0
    and time_ms > 0
  );

-- nema policy-ja za update/delete: RLS ih odbija za anon i authenticated.

-- novi projekti ne daju Data API-ju pristup novim tabelama automatski: eksplicitno samo citanje i upis
grant usage on schema public to anon, authenticated;
grant select, insert on public.scores to anon, authenticated;
