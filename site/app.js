"use strict";
const cfg = window.LADDER_CONFIG || {};
const demo = new URLSearchParams(location.search).has("exemple") || !(cfg.supabaseUrl && cfg.supabaseAnonKey);
const TEAMS = { impostor: ["Impostor", "Impostors"], crewmate: ["Crewmate", "Crewmates"], neutral: ["Neutral", "Neutrals"], addon: ["Add-on", "Add-ons"], coven: ["Coven", "Coven"] };
const CAMPS = ["crewmate", "impostor", "neutral"];
const MAPS = { 0: "The Skeld", 1: "MIRA HQ", 2: "Polus", 3: "Skeld inversé", 4: "Airship", 5: "The Fungle" };
const COLORS = { Rouge: "#d8434a", Bleu: "#4a6cf0", Vert: "#2f9e57", Rose: "#e58fc0", Orange: "#ee8a3a", Jaune: "#ecd95a", Blanc: "#e6eaf0", Violet: "#8d6be0", Marron: "#8a6038", Cyan: "#4fd6d6" };
const UI = {
  ladder: "M4 28V17h7v11M12.5 28V6h7v22M21 28V12h7v16", roles: "M4 5h10v10H4zM18 5h10v10H18zM4 19h10v9H4zM18 19h10v9H18z",
  user: "M16 5a5.5 5.5 0 1 0 .01 0zM6 28c0-7 4-10 10-10s10 3 10 10", star: "M16 4l3.7 7.6 8.3 1.2-6 5.9 1.4 8.3-7.4-3.9-7.4 3.9 1.4-8.3-6-5.9 8.3-1.2z", x: "M8 8l16 16M24 8L8 24", ask: "M16 4a12 12 0 1 0 .01 0zM12 13c0-5 8-5 8 0 0 3-4 3-4 6M16 23h.01"
};
const TABS = [["resume", "Résumé"], ["stats", "Stats détaillées"], ["roles", "Rôles et cartes"], ["parties", "Dernières parties"], ["ranked", "Ranked"]];

const $ = id => document.getElementById(id);
const esc = s => String(s ?? "").replace(/[&<>"']/g, c => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" }[c]));
const svg = (d, c = "currentColor", s = 16, w = 2.5) => `<svg aria-hidden="true" viewBox="0 0 32 32" width="${s}" height="${s}" fill="none" stroke="${c}" stroke-width="${w}" stroke-linecap="round" stroke-linejoin="round"><path d="${d}"></path></svg>`;
const col = t => TEAMS[t] ? `var(--${t})` : "var(--t3)";
const dot = (c, s = 8) => `<span class="dot" aria-hidden="true" style="--c:${c};width:${s}px;height:${s}px"></span>`;
const av = (n, l = "") => `<span class="av ${l}" aria-hidden="true">${esc([...String(n)][0]?.toUpperCase() ?? "?")}</span>`;
const NONE = `<span class="none">–</span>`;
const pct = (a, b) => b ? Math.round(100 * a / b) + " %" : NONE;
const mmss = s => s == null || Number.isNaN(s) ? NONE : `${Math.floor(s / 60)}:${String(Math.round(s % 60) % 60).padStart(2, "0")}`;
const dec = n => n.toLocaleString("fr-FR", { maximumFractionDigits: 1 });
const signed = n => `<span class="${n > 0 ? "up" : n < 0 ? "down" : "dim"}">${n > 0 ? "+" : n < 0 ? "−" : ""}${Math.abs(n)}</span>`;
const sum = (a, f) => a.reduce((t, v) => t + (f(v) || 0), 0);
const mean = a => a.length ? sum(a, v => v) / a.length : null;
const plural = (n, w) => `${n} ${w}${n > 1 ? "s" : ""}`;
const count = (a, f) => { const m = new Map(); a.forEach(v => { const k = f(v); if (k != null) m.set(k, (m.get(k) || 0) + 1); }); return [...m].sort((x, y) => y[1] - x[1]); };
const slug = s => s.normalize("NFD").replace(/[\u0300-\u036f]/g, "").toLowerCase().replace(/[^a-z0-9]+/g, "-").replace(/^-|-$/g, "");
// Les codes ami ne doivent pas apparaître dans les adresses : on en tire un identifiant court.
const pid = code => { let h = 5381; for (const c of String(code)) h = (Math.imul(h, 33) ^ c.codePointAt(0)) >>> 0; return h.toString(36); };

let roles = [], players = null, rows = [], error = null;
const S = { camp: "rating", pq: "", sel: null, team: "all", rq: "", role: null };

/* ---------- données ---------- */
const roleKey = s => String(s).replace(/EHR$/, "").toLowerCase().replace(/[^a-z]/g, "");
function roleOf(name) {
  const k = roleKey(name);
  return roles.find(r => roleKey(r.name) === k) || { name: String(name).replace(/EHR$/, "").replace(/([a-z])([A-Z])/g, "$1 $2"), icon: UI.ask };
}
async function all(path) {
  const out = [];
  for (let from = 0; ; from += 1000) {
    const res = await fetch(`${cfg.supabaseUrl.replace(/\/$/, "")}/rest/v1/${path}&limit=1000&offset=${from}`, { headers: { apikey: cfg.supabaseAnonKey } });
    if (!res.ok) throw new Error(`erreur ${res.status}`);
    const part = await res.json();
    out.push(...part);
    if (part.length < 1000) return out;
  }
}
async function load() {
  try {
    const r = await fetch("roles.json");
    if (!r.ok) throw new Error(`erreur ${r.status}`);
    roles = await r.json();
    let d;
    if (demo) d = window.demoData(roles);
    else {
      const [p, g] = await Promise.all([
        all("leaderboard?select=*&order=rating.desc,friend_code"),
        all("game_players?select=game_id,friend_code,name,role,add_ons,team,won,survived,kills,tasks_done,tasks_total,ejected,death_reason,killed_by,rating_before,rating_after,games(map_id,started_at,ended_at)&order=game_id,friend_code")
      ]);
      d = { players: p, rows: g.map(({ games, ...v }) => ({ ...v, map_id: games?.map_id, ended_at: games?.ended_at })) };
    }
    rows = d.rows.sort((a, b) => new Date(b.ended_at) - new Date(a.ended_at));
    players = d.players.map(p => ({ ...p, id: pid(p.friend_code), rows: rows.filter(v => v.friend_code === p.friend_code) }));
  } catch (e) { error = e; console.error(e); }
  render();
}
const ranked = (k = "rating") => [...players].sort((a, b) => b[k] - a[k] || b.wins - a.wins).map((p, i) => ({ ...p, rank: i + 1 }));

/* ---------- favoris : gardés dans le navigateur, sans compte ---------- */
const FK = "emr-favoris";
let favs = [];
const readFavs = () => { try { const v = JSON.parse(localStorage.getItem(FK)); favs = Array.isArray(v) ? v.filter(f => f && (f.t === "p" || f.t === "r") && f.id && f.n) : []; } catch { favs = []; } };
const isFav = (t, id) => favs.some(f => f.t === t && f.id === id);
function toggleFav(t, id, n) {
  readFavs();
  favs = isFav(t, id) ? favs.filter(f => !(f.t === t && f.id === id)) : [...favs, { t, id, n }];
  try { localStorage.setItem(FK, JSON.stringify(favs)); } catch { /* navigation privée : gardé jusqu'au rechargement */ }
  side();
  document.querySelectorAll("button[data-fav]").forEach(b => { if (b.dataset.fav === t && b.dataset.id === id) b.outerHTML = star(t, id, n); });
}
const star = (t, id, n) => { const on = isFav(t, id); return `<button type="button" class="btn" aria-pressed="${on}" data-fav="${t}" data-id="${esc(id)}" data-n="${esc(n)}">${svg(UI.star, "currentColor", 16, 2.4)}${on ? "En favori" : "Ajouter aux favoris"}</button>`; };

/* ---------- navigation ---------- */
const route = () => { const [a = "", b = "", c = ""] = location.hash.replace(/^#\/?/, "").split("/").map(v => { try { return decodeURIComponent(v); } catch { return v; } }); return { a, b, c }; };
function side() {
  const { a, b } = route();
  const list = favs.filter(f => f.t === "r" ? roles.some(r => slug(r.name) === f.id) : !players || players.some(p => p.id === f.id));
  const here = f => (f.t === "p" ? a === "joueur" : a === "role") && b === f.id;
  const inFav = list.some(here);
  const top = [["", "Classement", UI.ladder, ["", "joueur"]], ["roles", "Rôles", UI.roles, ["roles", "role"]]];
  $("side").innerHTML = `<a class="brand" href="#/"><svg aria-hidden="true" viewBox="0 0 24 24" width="22" height="22"><rect width="24" height="24" rx="6" fill="#f7f8f8"></rect><path d="M5 7h14M5 17h14" stroke="#08090a" stroke-width="2" stroke-linecap="round"></path><circle cx="9" cy="12" r="1.8" fill="#08090a"></circle><circle cx="15" cy="12" r="1.8" fill="#08090a"></circle></svg>Even More Roles</a>
  <nav class="nav" aria-label="Navigation principale">${top.map(([h, t, i, m]) => `<a class="it" href="#/${h}" ${m.includes(a) && !inFav ? `aria-current="${a === h ? "page" : "true"}"` : ""}>${svg(i, "currentColor", 16, 2.6)}<span>${t}</span></a>`).join("")}</nav>
  <nav class="fav" aria-label="Favoris"><h2>Favoris</h2>${list.map(f => {
    const r = f.t === "r" && roles.find(v => slug(v.name) === f.id), n = r ? r.name : players?.find(p => p.id === f.id)?.last_name ?? f.n;
    return `<div class="fr ${here(f) ? "on" : ""}"><a class="it" href="#/${r ? "role" : "joueur"}/${esc(f.id)}" ${here(f) ? 'aria-current="page"' : ""}>${r ? svg(r.icon, col(r.team)) : svg(UI.user, "var(--t3)")}<span>${esc(n)}</span></a><button type="button" class="fx" data-rm="${f.t}" data-id="${esc(f.id)}" data-n="${esc(n)}" aria-label="Retirer ${esc(n)} des favoris">${svg(UI.x, "currentColor", 14, 3)}</button></div>`;
  }).join("") || "<p>Clique sur l’étoile d’une fiche pour la garder ici. Pas besoin de compte.</p>"}</nav>`;
}
let last = null;
function render() {
  const { a, b, c } = route();
  side();
  const pane = $("pane");
  let v;
  if (error) v = ["Erreur", `<div class="msg"><p>Impossible de charger les données (${esc(error.message)}).</p><p class="acts"><button type="button" class="btn" data-retry>Réessayer</button></p></div>`];
  else if (!players) v = ["Chargement", `<p class="msg">Chargement…</p>`];
  else if (a === "roles") v = rolesView();
  else if (a === "role") v = roleView(b);
  else if (a === "joueur") v = playerView(b, c || "resume");
  else v = ladderView();
  document.title = `${v[0]} · Even More Roles`;
  const banner = demo ? `<div class="demo"><span>Joueurs et parties d’exemple.</span>${cfg.supabaseUrl ? `<a href="./">Voir le vrai classement</a>` : ""}</div>` : "";
  const keep = last && last.a === a && last.b === b ? pane.querySelector(".list")?.scrollTop : 0;
  pane.innerHTML = banner + v[1];
  if (last && !(last.a === a && last.b === b)) { window.scrollTo(0, 0); pane.focus({ preventScroll: true }); }
  else if (keep && last.c === c) pane.querySelector(".list")?.scrollTo(0, keep);
  last = { a, b, c };
  if (a === "roles") fillRoles(); else if (!a && players && !error) fillLadder();
}
const chips = (cur, list) => `<div class="chips" role="group" aria-label="Filtrer par camp">${list.map(([id, l, c]) => `<button type="button" class="chip" data-chip="${id}" aria-pressed="${id === cur}">${dot(c)}${l}</button>`).join("")}</div>`;
const search = (l, q) => `<label class="srch"><input type="search" id="q" aria-label="${l}" placeholder="${l}" value="${esc(q)}" autocomplete="off"></label>`;
const crumb = (t, h, n) => `<nav class="crumb" aria-label="Fil d’Ariane"><a href="#/${h}">${t}</a><i>/</i><b>${esc(n)}</b></nav>`;

/* ---------- classement ---------- */
function ladderView() {
  return ["Classement", `<header class="head"><h1>Classement</h1>${chips(S.camp, [["rating", "Global", "var(--t1)"], ...CAMPS.map(k => ["rating_" + k, TEAMS[k][0], col(k)])])}${search("Chercher un joueur", S.pq)}</header>
  <div class="cols"><div class="list"><table class="t"><thead><tr><th class="n" scope="col">#</th><th scope="col">Joueur</th><th class="n" scope="col">Elo</th>${CAMPS.map(k => `<th class="n lg xl" scope="col">${TEAMS[k][0]}</th>`).join("")}<th class="n" scope="col">Parties</th><th class="n" scope="col">Victoires</th><th class="n lg" scope="col">Kills</th></tr></thead><tbody id="rows"></tbody></table><p class="msg" id="empty" hidden></p>
  <section class="how"><h2>Comment l’Elo est calculé</h2><dl><div><dt>1000</dt><dd>Elo de départ de chaque joueur</dd></div><div><dt>± 32</dt><dd>points au maximum par partie, selon le niveau des adversaires</dd></div><div><dt>4 joueurs</dt><dd>minimum, en mode Standard, pour qu’une partie compte</dd></div></dl><p class="note">Even More Roles est un mod de fans, non affilié à Innersloth LLC.</p></section></div>
  <aside class="det lg" id="det" aria-label="Détail du joueur"></aside></div>`];
}
function fillLadder() {
  const list = ranked(S.camp), q = S.pq.trim().toLowerCase(), vis = list.filter(p => p.last_name.toLowerCase().includes(q));
  const s = list.find(p => p.id === S.sel) || list[0];
  $("rows").innerHTML = vis.map(p => `<tr class="row ${p === s ? "on" : ""}"><td class="n dim">${p.rank}</td><th scope="row"><div class="who">${av(p.last_name)}<button type="button" class="hit" data-player="${p.id}">${esc(p.last_name)}</button></div></th><td class="n"><b>${p[S.camp]}</b></td>${CAMPS.map(k => `<td class="n lg xl">${p["rating_" + k]}</td>`).join("").replaceAll("undefined", "–")}<td class="n">${p.games_played}</td><td class="n">${pct(p.wins, p.games_played)}</td><td class="n lg">${p.kills}</td></tr>`).join("");
  $("empty").hidden = vis.length > 0;
  $("empty").textContent = list.length ? "Aucun joueur ne porte ce nom." : "Aucune partie classée pour l’instant.";
  $("det").innerHTML = s ? `<div class="top">${av(s.last_name, "l")}<h2 class="big">${esc(s.last_name)}</h2><p>Rang ${s.rank} au classement ${S.camp === "rating" ? "Global" : TEAMS[S.camp.slice(7)][0]}</p><p class="elo">${s[S.camp]}</p><div class="acts"><a class="btn" href="#/joueur/${s.id}">Ouvrir la fiche</a>${star("p", s.id, s.last_name)}</div></div>
  <section class="sec"><h2>Elo par camp</h2><dl>${CAMPS.map(k => `<div class="kv">${dot(col(k))}<dt class="w">${TEAMS[k][0]}</dt><dd>${signed(s["rating_" + k] - 1000)}</dd><dd style="width:48px">${s["rating_" + k]}</dd></div>`).join("")}</dl></section>
  <section class="sec"><h2>Résultats</h2><div class="bar" style="margin:6px 0 10px"><i style="width:${100 * s.wins / s.games_played}%"></i></div><dl><div class="kv"><dt>Victoires</dt><dd>${s.wins}</dd></div><div class="kv"><dt>Défaites</dt><dd>${s.games_played - s.wins}</dd></div><div class="kv"><dt>Kills</dt><dd>${s.kills}</dd></div></dl></section>` : "";
}

/* ---------- fiche joueur ---------- */
const cells = (...groups) => `<div class="cells">${groups.map(g => `<dl>${g.map(([a, b]) => `<div><dt>${b}</dt><dd>${a ?? NONE}</dd></div>`).join("")}</dl>`).join("")}</div>`;
const li = (a, b, c = "") => `<li class="li"><span>${a}</span><span>${b}${c === "" ? "" : `<span class="dim">${c}</span>`}</span></li>`;
const pan = (t, x) => `<section class="pan"><h2>${t}</h2>${x}</section>`;
const day = d => new Date(d).toLocaleDateString("fr-FR", { day: "2-digit", month: "2-digit" });
const when = d => `${day(d)} ${new Date(d).toLocaleTimeString("fr-FR", { hour: "2-digit", minute: "2-digit" })}`;
const roleCell = n => { const r = roleOf(n); return `<div class="who">${svg(r.icon, col(r.team), 18)}${esc(r.name)}</div>`; };
const nameOf = code => players.find(p => p.friend_code === code)?.last_name;
function playerView(id, tab) {
  const p = ranked().find(v => v.id === id);
  if (!p) return ["Joueur introuvable", `<div class="msg"><p>Ce joueur n’est pas dans le classement.</p><p class="acts"><a class="btn" href="#/">Voir le classement</a></p></div>`];
  if (!TABS.some(t => t[0] === tab)) tab = "resume";
  const g = p.rows, colors = count(g, v => v.x?.color);
  const body = { resume: tabResume, stats: tabStats, roles: tabRoles, parties: tabGames, ranked: tabRanked }[tab](p, g, colors);
  return [p.last_name, `<header class="head">${crumb("Classement", "", p.last_name)}<div class="right">${star("p", p.id, p.last_name)}</div></header>
  <div class="cols"><div class="list"><div class="sheet"><div class="id">${colors.length ? dot(COLORS[colors[0][0]], 48) : av(p.last_name, "l")}<div><h1>${esc(p.last_name)}</h1><p>${colors.length ? `Couleur préférée : ${colors[0][0]} (${plural(colors[0][1], "partie")})` : `Rang ${p.rank} au classement global`}</p></div></div>
  <nav class="tabs" aria-label="Sections de la fiche">${TABS.map(([k, l]) => `<a href="#/joueur/${p.id}${k === "resume" ? "" : "/" + k}" ${k === tab ? 'aria-current="page"' : ""}>${l}</a>`).join("")}</nav>${body}${body.includes(NONE) && !demo && tab !== "parties" ? `<p class="note">« – » : pas encore de donnée, ou stat que le mod ne mesure pas encore.</p>` : ""}</div></div></div>`];
}
function tabResume(p, g) {
  let cur = 0, best = 0, run = 0;
  while (cur < g.length && g[cur].won === g[0].won) cur++;
  [...g].reverse().forEach(v => { run = v.won ? run + 1 : 0; best = Math.max(best, run); });
  const rec = [...g].sort((a, b) => b.kills - a.kills)[0], crew = g.filter(v => v.team === "crewmate"), votes = sum(crew, v => v.x?.votes);
  const foe = count(g.filter(v => nameOf(v.killed_by)), v => v.killed_by)[0];
  const prey = count(rows.filter(v => v.killed_by && v.killed_by === p.friend_code), v => v.friend_code)[0];
  const imp = new Map(g.filter(v => v.team === "impostor").map(v => [v.game_id, v.won])), duo = {};
  rows.forEach(v => { if (v.team === "impostor" && v.friend_code !== p.friend_code && imp.has(v.game_id)) { const d = duo[v.friend_code] ??= [0, 0]; d[1]++; if (imp.get(v.game_id)) d[0]++; } });
  const mate = Object.entries(duo).filter(d => d[1][0]).sort((a, b) => b[1][0] - a[1][0] || a[1][1] - b[1][1])[0];
  const who = c => `<b style="font-weight:500">${esc(nameOf(c) ?? "?")}</b>`;
  return cells([[p.games_played, "parties"], [pct(p.wins, p.games_played), "victoires"], [p.kills, "kills"], [pct(g.filter(v => v.survived).length, g.length), "parties finies vivant"]],
    [[pct(sum(crew, v => v.x?.good), votes), "bons votes (Crewmate)"], [cur ? `<span class="${g[0].won ? "up" : "down"}">${plural(cur, g[0].won ? "victoire" : "défaite")}</span>` : null, "série en cours"], [plural(best, "victoire"), "meilleure série"], [rec ? plural(rec.kills, "kill") : null, rec?.kills ? `record en une partie (${new Date(rec.ended_at).toLocaleDateString("fr-FR")})` : "record en une partie"]])
    + `<div class="pans">${pan("Victoires par camp", `<ul>${CAMPS.map(k => { const t = g.filter(v => v.team === k), w = t.filter(v => v.won).length; return `<li class="lb"><div>${dot(col(k))}<span class="nm">${TEAMS[k][0]}</span><b>${pct(w, t.length)}</b><span class="q">${w}/${t.length}</span></div><div class="bar"><i style="--c:${col(k)};width:${t.length ? 100 * w / t.length : 0}%"></i></div></li>`; }).join("")}</ul>`)}
    ${pan("Rivalités", `<ul>${li(`Bête noire <span class="dim">l’a tué le plus</span>`, foe ? who(foe[0]) : NONE, foe ? `${foe[1]} fois` : "")}${li("Victime préférée", prey ? who(prey[0]) : NONE, prey ? `${prey[1]} fois` : "")}${li("Meilleur duo d’Impostors", mate ? who(mate[0]) : NONE, mate ? `${mate[1][0]}/${mate[1][1]} victoires` : "")}</ul>`)}</div>`;
}
function tabStats(p, g) {
  const X = g.map(v => v.x).filter(Boolean), n = X.length, imp = g.filter(v => v.team === "impostor"), add = g.filter(v => v.add_ons?.length), tot = f => n ? sum(X, f) : null;
  const j = tot(v => v.judged), times = X.map(v => v.taskTime).filter(Boolean), sab = X.map(v => v.sabo).filter(v => v != null), sk = tot(v => v.skips), sabo = mean(sab);
  const h = (t, c, f = "") => `<h2 class="h ${f}">${t}</h2>${cells(c)}`;
  return h("Jeu", [[imp.length ? dec(sum(imp, v => v.kills) / imp.length) : null, "kills par partie en Impostor"], [pct(g.filter(v => !["crewmate", "impostor"].includes(roleKey(v.role))).length, g.length), "parties avec un rôle spécial"], [g.filter(v => !v.survived && !v.ejected && v.death_reason !== "Disconnected").length, "fois tué"], [g.filter(v => v.ejected).length, "fois éjecté"], [`${add.filter(v => v.won).length}/${add.length}`, "avec un add-on (victoires / parties)"]], "f")
    + h("Survie", [[pct(tot(v => v.first ? 1 : 0), n), "premier mort de la partie"], [pct(tot(v => v.round === 1), n), "mort au tour 1"], [pct(tot(v => v.round === 2), n), "mort au tour 2"], [n ? mmss(mean(X.map(v => v.lived))) : null, "temps de survie moyen"], [n ? pct(mean(X.map(v => v.lived / v.length)), 1) : null, "de la partie passée vivant, en moyenne"]])
    + h("Votes, meetings et Judge", [[n ? pct(sk, sk + sum(X, v => v.votes)) : null, "votes « passer »"], [j ? `${pct(tot(v => v.judgeOk), j)} <small>${tot(v => v.judgeOk)}/${j}</small>` : null, "jugements réussis (Judge)"], [tot(v => v.reports), "corps signalés"], [tot(v => v.buzz), "meetings d’urgence lancés"]])
    + h("Tâches et sabotages", [[pct(sum(g, v => v.tasks_done), sum(g, v => v.tasks_total)), "tâches terminées"], [mmss(mean(times)), "pour finir ses tâches, en moyenne"], [times.length ? mmss(Math.min(...times)) : null, "record des tâches"], [sabo == null ? null : Math.round(sabo) + " %", "sabotages réparés, en moyenne"]]);
}
function tabRoles(p, g, colors) {
  const maps = count(g, v => MAPS[v.map_id] ?? "Autre carte").map(([m, c]) => [m, c, g.filter(v => (MAPS[v.map_id] ?? "Autre carte") === m && v.won).length]);
  const best = [...maps].filter(m => m[2]).sort((a, b) => b[2] / b[1] - a[2] / a[1] || b[1] - a[1])[0];
  const adds = count(g.flatMap(v => v.add_ons || []), v => v).map(([a, c]) => [a, c, g.filter(v => v.add_ons?.includes(a) && v.won).length]);
  const tr = count(g, v => roleOf(v.role).name).map(([r, c]) => {
    const m = g.filter(v => roleOf(v.role).name === r), w = m.filter(v => v.won).length, crew = m[0].team === "crewmate", t = m.map(v => v.x?.taskTime).filter(Boolean), j = sum(m, v => v.x?.judged);
    return `<tr><th scope="row">${roleCell(r)}</th><td class="n">${c}</td><td class="n">${pct(w, c)} <span class="dim">(${w})</span></td><td class="n">${sum(m, v => v.kills)}</td><td class="n">${pct(m.filter(v => v.survived).length, c)}</td><td class="n">${crew ? pct(sum(m, v => v.x?.good), sum(m, v => v.x?.votes)) : NONE}</td><td class="n">${mmss(mean(t))}</td><td class="n">${j ? `${pct(sum(m, v => v.x.judgeOk), j)} <span class="dim">(${j})</span>` : NONE}</td></tr>`;
  }).join("");
  return cells([[maps[0] ? esc(maps[0][0]) : null, maps[0] ? `carte préférée (${plural(maps[0][1], "partie")})` : "carte préférée"], [best ? esc(best[0]) : null, best ? `meilleure carte (${pct(best[2], best[1])} de victoires)` : "meilleure carte"]])
    + `<h2 class="h">Ses rôles</h2><div class="box"><table class="t"><thead><tr><th scope="col">Rôle</th>${["Parties", "Victoires", "Kills", "Fini vivant", "Bons votes", "Tâches (moy.)", "Judge réussi"].map(t => `<th class="n" scope="col">${t}</th>`).join("")}</tr></thead><tbody>${tr}</tbody></table></div>
    <div class="pans">${pan("Cartes", `<ul>${maps.map(m => li(esc(m[0]), plural(m[1], "partie"), pct(m[2], m[1]))).join("")}</ul>`)}${pan("Couleurs", colors.length ? `<ul>${colors.slice(0, 5).map(c => li(dot(COLORS[c[0]], 10) + c[0], c[1])).join("")}</ul>` : `<p class="note" style="margin:0 0 10px">Le mod ne mesure pas encore les couleurs.</p>`)}${pan("Add-ons", adds.length ? `<ul>${adds.map(a => { const r = roleOf(a[0]); return li(svg(r.icon, col(r.team), 18) + esc(r.name), plural(a[1], "partie"), pct(a[2], a[1])); }).join("")}</ul><p class="note" style="margin:4px 0 8px">Le pourcentage est le taux de victoire.</p>` : `<p class="note" style="margin:0 0 10px">Aucune partie avec un add-on.</p>`)}</div>`;
}
const result = v => `<span class="${v.won ? "up" : "down"}">${v.won ? "Victoire" : "Défaite"}</span>`;
function death(v) {
  if (v.survived) return "Vivant";
  const t = v.x?.round ? `T${v.x.round}, ` : "", k = nameOf(v.killed_by);
  const s = v.ejected ? "éjecté" : v.death_reason === "Disconnected" ? "déconnecté" : k ? `tué par ${esc(k)}` : "tué";
  return `<span class="dim">${t + (t ? s : s[0].toUpperCase() + s.slice(1))}</span>`;
}
function tabGames(p, g) {
  return `<div class="box"><table class="t"><thead><tr><th scope="col">Date</th><th scope="col">Carte</th><th scope="col">Rôle</th><th scope="col">Résultat</th><th class="n" scope="col">Kills</th><th scope="col">Mort</th><th class="n" scope="col">Tâches</th></tr></thead><tbody>${g.slice(0, 20).map(v => `<tr><td>${when(v.ended_at)}</td><td>${esc(MAPS[v.map_id] ?? "Autre carte")}</td><td>${roleCell(v.role).replace("</div>", v.x?.judgeOk ? ' <span class="up" style="font-size:13px">jugement réussi</span></div>' : "</div>")}</td><td>${result(v)}</td><td class="n">${v.kills}</td><td>${death(v)}</td><td class="n">${v.tasks_total ? `${v.tasks_done}/${v.tasks_total}${v.x?.taskTime ? " · " + mmss(v.x.taskTime) : ""}` : NONE}</td></tr>`).join("")}</tbody></table></div><p class="note">${g.length > 1 ? `Ses ${Math.min(20, g.length)} dernières parties.` : "Sa seule partie."} Les points sont dans l’onglet Ranked.</p>`;
}
function tabRanked(p, g) {
  const r = g.slice(0, 10), pts = r.length ? [Math.round(r[r.length - 1].rating_before), ...r.map(v => Math.round(v.rating_after)).reverse()] : [];
  return cells([[p.rating, "Elo global"], [`${p.rank}<small>${p.rank === 1 ? "er" : "e"}</small>`, "au classement"], ...CAMPS.map(k => [p["rating_" + k], dot(col(k)) + TEAMS[k][0]])])
    + `<h2 class="h" style="margin-bottom:0">${r.length > 1 ? `Elo sur les ${r.length} dernières parties classées` : "Elo de sa partie classée"}</h2>${chart(pts, r)}<h2 class="h">Points par partie</h2><div class="box"><table class="t"><thead><tr><th scope="col">Date</th><th scope="col">Rôle</th><th class="n" scope="col">Points</th><th class="n" scope="col">Elo</th></tr></thead><tbody>${r.map(v => `<tr><td>${when(v.ended_at)}</td><td>${roleCell(v.role)}</td><td class="n">${signed(Math.round(v.rating_after) - Math.round(v.rating_before))}</td><td class="n"><b>${Math.round(v.rating_after)}</b></td></tr>`).join("")}</tbody></table></div>`;
}
function chart(pts, r) {
  if (pts.length < 2) return "";
  const step = Math.max(...pts) - Math.min(...pts) > 80 ? 40 : 20, lo = Math.floor((Math.min(...pts) - 4) / step) * step, hi = Math.max(lo + 2 * step, Math.ceil((Math.max(...pts) + 4) / step) * step);
  const y = v => 100 - 100 * (v - lo) / (hi - lo), d = "M" + pts.map((v, i) => `${(100 * i / (pts.length - 1)).toFixed(2)} ${y(v).toFixed(2)}`).join("L"), lines = [];
  for (let v = lo; v <= hi; v += step) lines.push(`<div class="g" style="top:${y(v)}%"><span>${v}</span></div>`);
  const end = pts[pts.length - 1];
  return `<div class="chart" role="img" aria-label="Elo de ${pts[0]} à ${end}, maximum ${Math.max(...pts)}, minimum ${Math.min(...pts)}.">${lines.join("")}<svg aria-hidden="true" viewBox="0 0 100 100" preserveAspectRatio="none"><path d="${d}L100 100L0 100Z" fill="#6fa8f5" fill-opacity=".09"></path><path d="${d}" fill="none" stroke="#6fa8f5" stroke-width="2" stroke-linejoin="round" vector-effect="non-scaling-stroke"></path></svg><span class="pt" style="left:calc(100% - 48px);top:${y(end)}%"></span></div><div class="cap"><span>${day(r[r.length - 1].ended_at)}</span><span>${r.length > 1 ? day(r[0].ended_at) : ""}</span></div>`;
}

/* ---------- rôles ---------- */
const TR = ["impostor", "crewmate", "neutral", "addon"];
function rolesView() {
  return ["Rôles", `<header class="head"><h1>Rôles</h1>${chips(S.team, [["all", "Tous", "var(--t1)"], ...TR.map(k => [k, TEAMS[k][1], col(k)])])}${search("Chercher un rôle", S.rq)}</header><div class="cols"><div class="list" id="rows"></div><aside class="det lg" id="det" aria-label="Détail du rôle"></aside></div>`];
}
function fillRoles() {
  const q = S.rq.trim().toLowerCase(), vis = roles.filter(r => (S.team === "all" || r.team === S.team) && (!q || (r.name + " " + r.desc).toLowerCase().includes(q)));
  const s = vis.find(r => r.name === S.role) || vis[0];
  $("rows").innerHTML = TR.map(k => { const l = vis.filter(r => r.team === k); return l.length ? `<section><h2 class="gh">${dot(col(k))}${TEAMS[k][1]} <span class="dim">${l.length}</span></h2><ul>${l.map(r => `<li class="role row ${r === s ? "on" : ""}">${svg(r.icon, col(k), 18)}<button type="button" class="hit" data-role="${esc(r.name)}">${esc(r.name)}</button><p>${esc(r.desc)}</p>${r.props?.[0] ? `<small class="lg xl">${esc(r.props[0][0])} <b>${esc(r.props[0][1])}</b></small>` : ""}</li>`).join("")}</ul></section>` : ""; }).join("") || `<p class="msg">Aucun rôle ne correspond. Essaie un autre mot ou un autre camp.</p>`;
  $("det").innerHTML = s ? `<div class="top">${svg(s.icon, col(s.team), 44)}<h2 class="big">${esc(s.name)}</h2><p>${esc(s.desc)}</p><div class="acts"><a class="btn" href="#/role/${slug(s.name)}">Ouvrir la fiche</a>${star("r", slug(s.name), s.name)}</div></div>${props(s)}` : "";
}
const props = r => `<section class="sec"><h2>Propriétés</h2><dl><div class="kv"><dt>Camp</dt><dd style="color:${col(r.team)}">${TEAMS[r.team][0]}</dd></div>${(r.props || []).map(([a, b]) => `<div class="kv"><dt>${esc(a)}</dt><dd>${esc(b)}</dd></div>`).join("")}</dl></section>`;
function roleView(id) {
  const r = roles.find(v => slug(v.name) === id);
  if (!r) return ["Rôle introuvable", `<div class="msg"><p>Ce rôle n’existe pas.</p><p class="acts"><a class="btn" href="#/roles">Voir les rôles</a></p></div>`];
  const has = v => r.team === "addon" ? v.add_ons?.some(a => roleKey(a) === roleKey(r.name)) : roleKey(v.role) === roleKey(r.name);
  const top = players.map(p => { const m = p.rows.filter(has); return { p, n: m.length, w: m.filter(v => v.won).length }; }).filter(v => v.w).sort((a, b) => b.w - a.w || a.n - b.n).slice(0, 3);
  const same = roles.filter(v => v.team === r.team), at = same.indexOf(r);
  const near = r.near?.map(n => roles.find(v => v.name === n)).filter(Boolean) ?? [1, 2, 3, 4].map(i => same[(at + i) % same.length]).filter((v, i, l) => v !== r && l.indexOf(v) === i);
  return [r.name, `<header class="head">${crumb("Rôles", "roles", r.name)}<div class="right">${star("r", id, r.name)}</div></header><div class="cols"><div class="list"><article class="art">${svg(r.icon, col(r.team), 56, 2)}<h1>${esc(r.name)}</h1><p class="lead">${esc(r.lead ?? r.desc)}</p>
  ${r.steps ? `<h2>Comment ça se joue</h2><ol>${r.steps.map((s, i) => `<li><i>${i + 1}</i><span>${esc(s)}</span></li>`).join("")}</ol>` : ""}${r.win ? `<p class="win"><b>Pour gagner :</b> ${esc(r.win)}</p>` : ""}
  ${r.options ? `<h2>Réglages du lobby</h2><div class="bx"><table class="t"><thead><tr><th scope="col">Réglage</th><th class="n" scope="col">Valeur</th><th class="n" scope="col">Possible</th></tr></thead><tbody>${r.options.map(o => `<tr><th scope="row">${esc(o[0])}</th><td class="n"><b>${esc(o[1])}</b></td><td class="n dim">${esc(o[2])}</td></tr>`).join("")}</tbody></table></div>` : ""}</article></div>
  <aside class="det" aria-label="Propriétés du rôle">${props(r)}${top.length ? `<section class="sec"><h2>Meilleurs joueurs</h2><ul class="near">${top.map(t => `<li><a href="#/joueur/${t.p.id}">${av(t.p.last_name)}<span style="flex:1">${esc(t.p.last_name)}</span><span class="dim">${t.w} sur ${t.n}</span></a></li>`).join("")}</ul><p class="note" style="margin-top:8px">Victoires sur parties jouées</p></section>` : ""}<section class="sec"><h2>Dans le même genre</h2><ul class="near">${near.map(v => `<li><a href="#/role/${slug(v.name)}">${svg(v.icon, col(v.team), 18)}${esc(v.name)}</a></li>`).join("")}</ul></section></aside></div>`];
}

/* ---------- événements ---------- */
const small = matchMedia("(max-width: 820px)");
document.addEventListener("click", e => {
  const b = e.target.closest("button");
  if (!b) return;
  const d = b.dataset;
  if (d.fav) { toggleFav(d.fav, d.id, d.n); document.querySelector(`button[data-fav="${d.fav}"][data-id="${CSS.escape(d.id)}"]`)?.focus(); }
  else if (d.rm) toggleFav(d.rm, d.id, d.n);
  else if (d.player) { if (small.matches) location.hash = `#/joueur/${d.player}`; else { S.sel = d.player; fillLadder(); document.querySelector(`[data-player="${d.player}"]`)?.focus(); } }
  else if (d.role) { if (small.matches) location.hash = `#/role/${slug(d.role)}`; else { S.role = d.role; const l = $("rows"), y = l.scrollTop; fillRoles(); l.scrollTop = y; document.querySelector(`[data-role="${CSS.escape(d.role)}"]`)?.focus({ preventScroll: true }); } }
  else if (d.chip) {
    document.querySelectorAll("[data-chip]").forEach(c => c.setAttribute("aria-pressed", c === b));
    if (route().a === "roles") { S.team = d.chip; fillRoles(); $("rows").scrollTop = 0; } else { S.camp = d.chip; fillLadder(); }
  } else if ("retry" in d) { error = null; render(); load(); }
});
document.addEventListener("input", e => { if (e.target.id !== "q") return; if (route().a === "roles") { S.rq = e.target.value; fillRoles(); } else { S.pq = e.target.value; fillLadder(); } });
addEventListener("hashchange", render);
addEventListener("storage", e => { if (e.key === FK) { readFavs(); render(); } });
readFavs();
render();
load();
