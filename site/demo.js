// Parties d'exemple, affichées seulement avec ?exemple dans l'adresse.
// Elles ont la même forme que les vues de supabase/schema.sql, et le même barème.
window.demoData = (roles, { START, PLACEMENT, PLACEMENT_FACTOR }) => {
  let seed = 20261226;
  const rnd = () => { seed = (seed + 0x6D2B79F5) | 0; let t = Math.imul(seed ^ (seed >>> 15), 1 | seed); t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t; return ((t ^ (t >>> 14)) >>> 0) / 4294967296; };
  const pick = a => a[Math.floor(rnd() * a.length)], int = (a, b) => a + Math.floor(rnd() * (b - a + 1)), shuffle = a => a.map(v => [rnd(), v]).sort((x, y) => x[0] - y[0]).map(v => v[1]);
  const names = ["Oropo", "Nova", "Kiwi", "Orion", "Mango", "Pixel", "Luna", "Bolt", "Sushi", "Echo", "Iris", "Pablo", "Zelda", "Milo"];
  const colors = ["Cyan", "Rose", "Vert", "Violet", "Orange", "Jaune", "Blanc", "Bleu", "Rouge", "Marron", "Corail", "Noir", "Gris", "Citron vert"];
  const by = t => roles.filter(r => r.team === t && r.version !== 2).map(r => r.id);
  const P = names.map((n, i) => ({ id: "ex-" + n.toLowerCase(), last_name: n, elo: START, games: 0, wins: 0, streak: 0, skill: 0.72 - i * 0.035, plays: i > 11 ? 0.05 : 0.97 - i * 0.02, color: colors[i] }));
  // La saison en cours, puis trois saisons passées pour remplir « Saisons passées ».
  const NOW = 4, base = P.map(p => p.skill), history = [], placed = new Set(), current = [];
  const startOf = n => { const d = new Date("2026-12-25T23:00:00Z"); d.setUTCMonth(d.getUTCMonth() + 3 * (n - NOW)); return d; };
  const rows = [], day = 864e5;
  for (let n = NOW; n > 0; n--) {
    const total = n === NOW ? 40 : 4 + 8 * n; let end = new Date(); end.setHours(23, 20, 0, 0); if (end > new Date()) end.setTime(end - day);
    if (n !== NOW) end = new Date(startOf(n + 1) - 12 * day);
    P.forEach((p, i) => { p.elo = START; p.games = p.wins = p.streak = 0; p.skill = n === NOW ? base[i] : Math.max(0.1, base[i] + (rnd() - 0.5) * 0.6); });
    for (let g = 0; g < total; g++) {
      const start = new Date(end - Math.floor((total - 1 - g) / 4) * day - (3 - (g % 4)) * 1500e3 - int(0, 300) * 1000);
      let team = shuffle(P.filter(p => rnd() < p.plays)); while (team.length < 10) team.push(shuffle(P.slice(0, 12).filter(p => !team.includes(p)))[0]);
      const map = pick([2, 2, 2, 2, 4, 5, 0]), hasN = rnd() < 0.55;
      const deck = { impostor: shuffle(by("impostor")), neutral: shuffle(by("neutral")), crewmate: shuffle(by("crewmate").filter(r => r !== "crewmate")) };
      const pl = team.map((p, i) => {
        const t = i < 2 ? "impostor" : i === 2 && hasN ? "neutral" : "crewmate";
        const noTask = t !== "crewmate";
        const role = t === "crewmate" && rnd() < 0.15 ? "crewmate" : deck[t].pop();
        return { p, t, role, alive: true, kills: 0, add: rnd() < 0.2 ? [pick(by("addon"))] : [], x: { color: rnd() < 0.7 ? p.color : pick(colors), votes: 0, good: 0, skips: 0, meetings: 0, reports: 0, buzz: 0, judged: 0, judgeOk: 0, jester: false, out: 0 }, noTask: noTask || role === "sheriff" };
      });
      let win = null, round = 0, first = true, time = 0;
      const live = f => pl.filter(q => q.alive && (!f || f(q)));
      const kill = (k, v) => { v.alive = false; v.why = "Kill"; v.by = k.p.id; if (k.role === "sheriff") { k.x.shots = (k.x.shots || 0) + 1; k.x.hits = (k.x.hits || 0) + (v.t !== "crewmate"); } k.kills++; v.x.round = round; v.x.lived = time + int(30, 130); if (first) { v.x.first = true; first = false; } };
      while (!win) {
        round++;
        for (const k of shuffle(live(q => q.t === "impostor"))) { const v = shuffle(live(q => q.t !== "impostor"))[0]; if (v && rnd() < 0.35 + k.p.skill * 0.5) kill(k, v); }
        const sh = live(q => q.role === "sheriff")[0]; if (sh && round > 1 && sh.kills < 2 && rnd() < 0.4) { const v = live(q => q.t !== "crewmate")[0]; if (v) kill(sh, v); }
        time += int(110, 190);
        const imp = () => live(q => q.t === "impostor").length;
        if (!imp()) { win = "crewmate"; break; }
        if (imp() * 2 >= live().length) { win = "impostor"; break; }
        const gu = live(q => q.role === "nice-guesser")[0];
        if (gu && round > 1 && rnd() < 0.35) { const ok = rnd() < 0.6, v = ok ? live(q => q.t !== "crewmate")[0] : gu; gu.x.guess = (gu.x.guess || 0) + 1; gu.x.guessOk = (gu.x.guessOk || 0) + ok; kill(gu, v); if (!ok) gu.kills--; if (!imp()) { win = "crewmate"; break; } }
        const al = live(); pick(al).x[rnd() < 0.72 ? "reports" : "buzz"]++;
        for (const q of al) { q.x.meetings++; if (rnd() < 0.22) q.x.skips++; else { q.x.votes++; if (rnd() < 0.3 + q.p.skill * 0.45) q.x.good++; else if (q.t === "crewmate" && rnd() < 0.1 && al.some(o => o.role === "jester")) q.x.jester = true; } }
        const ju = al.find(q => q.role === "judge"); let out = null;
        if (ju && round > 1 && !ju.x.judged && rnd() < 0.6) { ju.x.judged = 1; const bad = al.find(q => q.t !== "crewmate"); if (rnd() < 0.65) { ju.x.judgeOk = 1; out = bad; } else out = ju; }
        else if (rnd() < 0.62) out = rnd() < 0.56 ? shuffle(al.filter(q => q.t !== "crewmate"))[0] : pick(al);
        if (out) { out.alive = false; out.why = "Vote"; if (out.t === "crewmate" && !(ju && ju.x.judged)) al.filter(q => q.t === "impostor" && rnd() < 0.6).forEach(q => q.x.out++); out.x.round = round; out.x.lived = time; if (out.role === "jester") { win = "neutral"; break; } }
        if (!imp()) win = "crewmate"; else if (imp() * 2 >= live().length) win = "impostor"; else if (round >= 5) win = rnd() < 0.7 ? "crewmate" : "impostor";
      }
      if (win !== "neutral" && live(q => q.t === "neutral" && q.role !== "jester").length && rnd() < 0.4) win = "neutral";
      for (const q of pl) {
        const won = q.t === win, x = q.x, crew = q.t === "crewmate", imp = q.t === "impostor";
        const tot = q.noTask ? 0 : 10, done = q.noTask ? 0 : q.alive && rnd() < 0.6 ? 10 : int(2, 9);
        const detail = [
          [won ? "win" : "loss", q.t === "neutral" ? won ? 40 : -10 : won ? 20 : -20],
          ["votes", crew ? Math.min(6, 2 * x.good) : 0], ["jester", crew && x.jester ? -5 : 0], ["ejections", imp ? 3 * x.out : 0], ["kills", imp ? Math.min(8, 2 * q.kills) : 0],
          ["judge_ok", 3 * x.judgeOk], ["judge_bad", -3 * (x.judged - x.judgeOk)], ["sheriff_ok", 4 * (x.hits || 0)], ["sheriff_bad", -4 * ((x.shots || 0) - (x.hits || 0))],
          ["guess_ok", 4 * (x.guessOk || 0)], ["guess_bad", -4 * ((x.guess || 0) - (x.guessOk || 0))],
          ["tasks_all", tot && done === tot ? 10 : 0], ["tasks_half", tot && done < tot && 2 * done >= tot ? 5 : 0], ["alive", q.alive ? 3 : 0]
        ].filter(d => d[1]);
        const p = q.p, total = detail.reduce((t, d) => t + d[1], 0), before = p.elo, placement = p.games < PLACEMENT;
        p.streak = won ? Math.max(p.streak, 0) + 1 : Math.min(p.streak, 0) - 1;
        const streak = 1 + Math.min(won ? 2 : 5, Math.abs(p.streak) - 1) / 10;
        const points = Math.sign(won - 0.5) * Math.round(Math.max(1, won ? total : -total) * streak * (placement ? PLACEMENT_FACTOR : 1));
        p.elo = Math.max(0, before + points); p.games++; p.wins += won;
        rows.push({ game_id: `ex${n}-${g}`, player_id: p.id, season: n, map_id: map, ended_at: new Date(+start + time * 1000).toISOString(), length: time, color: x.color, role: q.role, team: q.t, add_ons: q.add, won,
          death: q.alive ? null : q.why === "Vote" ? "vote" : "kill", killed_by: q.by || null, death_round: x.round || null, lived: q.alive ? time : Math.min(x.lived, time), first_death: !!x.first, kills: q.kills, tasks_done: done, tasks_total: tot, task_time: tot && done === tot ? int(250, 620) : null,
          votes: x.votes, good_votes: crew ? x.good : 0, skips: x.skips, verdicts: x.judged, verdicts_ok: x.judgeOk, sheriff_kills: x.shots || 0, sheriff_ok: x.hits || 0, guesses: x.guess || 0, guesses_ok: x.guessOk || 0, reports: x.reports, buzzes: x.buzz, placement, points, detail, streak_factor: streak, elo_before: before, elo_after: p.elo });
      }
    }
    P.filter(p => p.games >= PLACEMENT).forEach(p => placed.add(n + p.id));
    if (n === NOW) current.push(...P.map(p => ({ id: p.id, last_name: p.last_name, games: p.games, wins: p.wins, streak: p.streak, elo: placed.has(n + p.id) ? p.elo : null })));
    else history.push(...P.filter(p => placed.has(n + p.id)).map(p => ({ player_id: p.id, season: n, elo: p.elo, games: p.games, wins: p.wins })));
  }
  const season = { season: NOW, starts_at: startOf(NOW).toISOString(), ends_at: startOf(NOW + 1).toISOString() };
  return {
    season, history, players: current,
    rows: rows.map(r => placed.has(r.season + r.player_id) ? r : { ...r, points: null, detail: null, streak_factor: null, elo_before: null, elo_after: null })
  };
};
