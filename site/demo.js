// Parties d'exemple, affichées seulement avec ?exemple dans l'adresse.
// Elles ont la même forme que les lignes de game_players, plus le champ `x` pour les stats que le mod ne mesure pas encore.
window.demoData = roles => {
  let seed = 20261226;
  const rnd = () => { seed = (seed + 0x6D2B79F5) | 0; let t = Math.imul(seed ^ (seed >>> 15), 1 | seed); t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t; return ((t ^ (t >>> 14)) >>> 0) / 4294967296; };
  const pick = a => a[Math.floor(rnd() * a.length)], int = (a, b) => a + Math.floor(rnd() * (b - a + 1)), shuffle = a => a.map(v => [rnd(), v]).sort((x, y) => x[0] - y[0]).map(v => v[1]);
  const names = ["Robin", "Nova", "Kiwi", "Orion", "Mango", "Pixel", "Luna", "Bolt", "Sushi", "Echo"];
  const colors = ["Cyan", "Rose", "Vert", "Violet", "Orange", "Jaune", "Blanc", "Bleu", "Rouge", "Marron"];
  const by = t => roles.filter(r => r.team === t).map(r => r.name);
  const P = names.map((n, i) => ({ friend_code: "ex-" + n.toLowerCase(), last_name: n, rating: 1000, rating_crewmate: 1000, rating_impostor: 1000, rating_neutral: 1000, games_played: 0, wins: 0, kills: 0, skill: 0.72 - i * 0.045, plays: 0.97 - i * 0.05, color: colors[i] }));
  const rows = [], total = 64, day = 864e5, end = new Date(); end.setHours(23, 20, 0, 0); if (end > new Date()) end.setTime(end - day);
  for (let g = 0; g < total; g++) {
    const start = new Date(end - Math.floor((total - 1 - g) / 4) * day - (3 - (g % 4)) * 1500e3 - int(0, 300) * 1000);
    let team = shuffle(P.filter(p => rnd() < p.plays)); while (team.length < 7) team = shuffle(P).slice(0, 8);
    const map = pick([2, 2, 2, 2, 4, 5, 0]), hasN = rnd() < 0.55;
    const deck = { impostor: shuffle(by("impostor")), neutral: shuffle(by("neutral")), crewmate: shuffle(by("crewmate").filter(r => r !== "Crewmate")) };
    const pl = team.map((p, i) => {
      const t = i < 2 ? "impostor" : i === 2 && hasN ? "neutral" : "crewmate";
      const noTask = t !== "crewmate";
      const role = t === "crewmate" && rnd() < 0.15 ? "Crewmate" : deck[t].pop();
      return { p, t, role, alive: true, kills: 0, add: rnd() < 0.2 ? [pick(by("addon"))] : [], x: { color: rnd() < 0.7 ? p.color : pick(colors), votes: 0, good: 0, skips: 0, meetings: 0, reports: 0, buzz: 0, sabo: noTask ? null : Math.round(rnd() * 40), judged: 0, judgeOk: 0 }, noTask: noTask || role === "Sheriff" };
    });
    let win = null, round = 0, first = true, time = 0;
    const live = f => pl.filter(q => q.alive && (!f || f(q)));
    const kill = (k, v) => { v.alive = false; v.why = "Kill"; v.by = k.p.friend_code; k.kills++; v.x.round = round; v.x.lived = time + int(30, 130); if (first) { v.x.first = true; first = false; } };
    while (!win) {
      round++;
      for (const k of shuffle(live(q => q.t === "impostor"))) { const v = shuffle(live(q => q.t !== "impostor"))[0]; if (v && rnd() < 0.35 + k.p.skill * 0.5) kill(k, v); }
      const sh = live(q => q.role === "Sheriff")[0]; if (sh && round > 1 && sh.kills < 2 && rnd() < 0.4) { const v = live(q => q.t !== "crewmate")[0]; if (v) kill(sh, v); }
      time += int(110, 190);
      const imp = () => live(q => q.t === "impostor").length;
      if (!imp()) { win = "crewmate"; break; }
      if (imp() * 2 >= live().length) { win = "impostor"; break; }
      const al = live(); pick(al).x[rnd() < 0.72 ? "reports" : "buzz"]++;
      for (const q of al) { q.x.meetings++; if (rnd() < 0.22) q.x.skips++; else { q.x.votes++; if (rnd() < 0.3 + q.p.skill * 0.45) q.x.good++; } }
      const ju = al.find(q => q.role === "Judge"); let out = null;
      if (ju && round > 1 && !ju.x.judged && rnd() < 0.6) { ju.x.judged = 1; const bad = al.find(q => q.t !== "crewmate"); if (rnd() < 0.65) { ju.x.judgeOk = 1; out = bad; } else out = ju; }
      else if (rnd() < 0.62) out = rnd() < 0.56 ? shuffle(al.filter(q => q.t !== "crewmate"))[0] : pick(al);
      if (out) { out.alive = false; out.why = "Vote"; out.x.round = round; out.x.lived = time; if (out.role === "Jester") { win = "neutral"; break; } }
      if (!imp()) win = "crewmate"; else if (imp() * 2 >= live().length) win = "impostor"; else if (round >= 5) win = rnd() < 0.7 ? "crewmate" : "impostor";
    }
    const old = new Map(pl.map(q => [q, q.p.rating]));
    for (const q of pl) {
      const op = pl.filter(o => o.t !== q.t || (q.t === "neutral" && o !== q)).map(o => old.get(o)), avg = op.reduce((a, b) => a + b, 0) / op.length;
      const won = q.t === win, d = 32 * ((won ? 1 : 0) - 1 / (1 + 10 ** ((avg - old.get(q)) / 400)));
      const tot = q.noTask ? 0 : 10, done = q.noTask ? 0 : q.alive && rnd() < 0.6 ? 10 : int(2, 9);
      q.p.rating += d; q.p["rating_" + q.t] += d; q.p.games_played++; q.p.wins += won ? 1 : 0; q.p.kills += q.kills;
      if (done === 10) q.x.taskTime = int(250, 620);
      q.x.lived = q.alive ? time : Math.min(q.x.lived, time); q.x.length = time;
      rows.push({ game_id: "ex" + g, friend_code: q.p.friend_code, name: q.p.last_name, role: q.role, add_ons: q.add, team: q.t, won, survived: q.alive, kills: q.kills, tasks_done: done, tasks_total: tot, ejected: q.why === "Vote", death_reason: q.why || null, killed_by: q.by || null, rating_before: old.get(q), rating_after: old.get(q) + d, map_id: map, ended_at: new Date(+start + time * 1000).toISOString(), x: q.x });
    }
  }
  return { players: P.map(({ skill, plays, color, ...p }) => ({ ...p, ...Object.fromEntries(Object.keys(p).filter(k => k.startsWith("rating")).map(k => [k, Math.round(p[k])])) })), rows };
};
