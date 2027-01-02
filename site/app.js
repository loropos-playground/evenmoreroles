"use strict";
const cfg = window.LADDER_CONFIG || {};
const TEAMS = { impostor: ["Imposteur", "Imposteurs"], crewmate: ["Coéquipier", "Coéquipiers"], neutral: ["Neutre", "Neutres"], addon: ["Add-on", "Add-ons"], coven: ["Coven", "Coven"] };
// Rôles du jeu de base, qui n’ont pas de fiche dans roles.json.
const VANILLA = { impostor: "Imposteur", engineer: "Ingénieur", scientist: "Scientifique", guardianangel: "Ange gardien", shapeshifter: "Métamorphe", phantom: "Fantôme" };
const CAMPS = ["crewmate", "impostor", "neutral"];
const COLORS = { Rouge: "#d8434a", Bleu: "#4a6cf0", Vert: "#2f9e57", Rose: "#e58fc0", Orange: "#ee8a3a", Jaune: "#ecd95a", Blanc: "#e6eaf0", Violet: "#8d6be0", Marron: "#8a6038", Cyan: "#4fd6d6", Noir: "#4a5058", "Citron vert": "#6fe04b", Bordeaux: "#7a2f3f", "Rose pâle": "#f0c9d8", Banane: "#f3e6a4", Gris: "#8793a0", Beige: "#a39379", Corail: "#ec7a78" };
// Le barème affiché ici doit rester le même que celui de supabase/schema.sql.
const START = 300, PLACEMENT = 5, PLACEMENT_FACTOR = 2.5, MIN_PLAYERS = 10, MAX_PLAYERS = 12;
const DIVISIONS = [["Fer", 0, "#8d8580"], ["Bronze", 100, "#c08457"], ["Argent", 250, "#b4bfcc"], ["Or", 450, "#e3b341"], ["Platine", 700, "#4fc3b0"], ["Diamant", 1000, "#7aa5ff"], ["Maître", 1350, "#b98cf0"], ["Grand Maître", 1750, "#f0716f"], ["Challenger", 2250, "#f7e08a"]];
const REASONS = { win: () => "Victoire", loss: () => "Défaite", votes: v => v.good_votes > 1 ? `${v.good_votes} bons votes` : "1 bon vote", jester: () => "Vote contre le Bouffon", jester_out: () => "Bouffon éjecté", ejections: (v, n) => n > 3 ? `${n / 3} Coéquipiers éjectés` : "Coéquipier éjecté", kills: v => plural(v.kills - (v.mark_kills ?? 0), "kill"), mark_kills: v => v.mark_kills > 1 ? `${v.mark_kills} kills par marque` : "Kill par marque", judge_ok: () => "Jugement réussi", judge_bad: () => "Jugement raté", sheriff_ok: () => "Tir réussi (Shérif)", sheriff_bad: () => "Tir raté (Shérif)", guess_ok: v => v.guesses_ok > 1 ? `${v.guesses_ok} rôles devinés` : "Rôle deviné", guess_bad: () => "Mauvaise réponse (Devin)", tasks_all: () => "Toutes ses tâches", tasks_half: () => "Moitié de ses tâches", alive: () => "Vivant à la fin" };
const UI = {
  stats: "M16 4a12 12 0 1 0 12 12H16zM21 3a11 11 0 0 1 8 8h-8z", ladder: "M4 28V17h7v11M12.5 28V6h7v22M21 28V12h7v16", roles: "M4 5h10v10H4zM18 5h10v10H18zM4 19h10v9H4zM18 19h10v9H18z",
  user: "M16 5a5.5 5.5 0 1 0 .01 0zM6 28c0-7 4-10 10-10s10 3 10 10", star: "M16 4l3.7 7.6 8.3 1.2-6 5.9 1.4 8.3-7.4-3.9-7.4 3.9 1.4-8.3-6-5.9 8.3-1.2z", x: "M8 8l16 16M24 8L8 24", ask: "M16 4a12 12 0 1 0 .01 0zM12 13c0-5 8-5 8 0 0 3-4 3-4 6M16 23h.01", points: "M5 27h22M7 21l6-7 5 4 8-11M20 7h6v6", badge: "M16 3l11 6v14l-11 6-11-6V9z", open: "M12 6h14v14M26 6L7 25", ranked: "M16 3l10 4v8c0 7-4 11-10 14C10 26 6 22 6 15V7zM11.5 15.5l3.2 3.2 6-6.5"
};
// Icônes des chiffres d’une fiche : [dessin, couleur].
const RED = "var(--impostor)", BLUE = "var(--crewmate)", GREEN = "var(--up)", GOLD = "var(--addon)", GREY = "var(--t2)";
const CLOCK = "M16 4a12 12 0 1 0 .01 0zM16 9v7l5 3", TROPHY = "M10 5h12v8a6 6 0 0 1-12 0zM10 7H5c0 5 2 7 5 7M22 7h5c0 5-2 7-5 7M16 19v7M11 27h10", SQUARE = "M5 5h22v22H5z";
const I = {
  games: ["M10 6l15 10-15 10z", GREY], wins: ["M16 4a12 12 0 1 0 .01 0zM11 16l4 4 7-8", GREEN], alive: ["M16 27S4 20 4 12a6 6 0 0 1 12-2 6 6 0 0 1 12 2c0 8-12 15-12 15z", GREEN],
  kills: ["M16 6a10 10 0 1 0 .01 0zM16 2v8M16 22v8M2 16h8M22 16h8", RED], killed: ["M16 4C9 4 5 8.5 5 14c0 4 2 6 4 7v6h14v-6c2-1 4-3 4-7 0-5.5-4-10-11-10zM12 15h.01M20 15h.01M14 27v-4M18 27v-4", RED],
  vote: ["M6 14h20v13H6zM10 14V5h12v9M13 9l2 2 4-4", BLUE], streak: ["M16 4c1 6 8 8 8 15a8 8 0 0 1-16 0c0-3 2-5 3-7 1 2 2 3 3 3 1-4 0-8 2-11z", GOLD], best: [TROPHY, GOLD], medal: ["M16 13a7.5 7.5 0 1 0 .01 0zM12 14L7 4M20 14l5-10", GOLD],
  special: [UI.star, GOLD], ejected: ["M13 5H6v22h7M12 16h15M21 10l6 6-6 6", RED], addon: ["M16 4a12 12 0 1 0 .01 0zM16 10v12M10 16h12", GOLD],
  first: ["M8 28V5M8 6h17l-4 5 4 5H8", RED], round1: [SQUARE + "M14 13l3-2v10", RED], round2: [SQUARE + "M13 13c0-3 6-3 6 0 0 2-6 5-6 8h6", RED], clock: [CLOCK, GREY], part: ["M9 4h14M9 28h14M11 4c0 7 10 17 10 24M21 4c0 7-10 17-10 24", GREEN],
  skip: ["M5 7l11 9-11 9zM17 7l11 9-11 9z", GREY], report: ["M5 13v6h5l12 6V7l-12 6zM27 13v6", BLUE], button: ["M16 4a8 8 0 0 0-8 8v7l-3 4h22l-3-4v-7a8 8 0 0 0-8-8zM13 28h6", RED],
  tasks: ["M7 6h18v22H7zM12 3h8v5h-8zM12 18l3 3 5-6", BLUE], timer: ["M16 8a10 10 0 1 0 .01 0zM16 13v5M13 3h6", BLUE], record: [TROPHY, GOLD],
  elo: [UI.points, BLUE], rank: [UI.ladder, GREY]
};
// Le Shérif attend la V2 : ses points et ses statistiques reviennent dès que sa fiche repasse en V1.
const isPlayable = id => roleOf(id).version !== 2;
const roleIcon = id => { const r = roleOf(id); return [r.icon, col(r.team)]; };
const TABS = [["resume", "Résumé"], ["stats", "Stats détaillées"], ["roles", "Rôles"], ["parties", "Dernières parties"], ["ranked", "Elo et saisons"]];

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
// Matchs de placement déjà comptés. La base donne « placed » depuis la règle du premier tour ; avant, toutes les parties comptaient.
const placed = p => p.placed ?? p.games;
const signed = n => `<span class="${n > 0 ? "up" : n < 0 ? "down" : "dim"}">${n > 0 ? "+" : n < 0 ? "−" : ""}${Math.abs(n)}</span>`;
const sum = (a, f) => a.reduce((t, v) => t + (f(v) || 0), 0);
const mean = a => a.length ? sum(a, v => v) / a.length : null;
const plural = (n, w) => `${n} ${w}${n > 1 ? "s" : ""}`;
const count = (a, f) => { const m = new Map(); a.forEach(v => { const k = f(v); if (k != null) m.set(k, (m.get(k) || 0) + 1); }); return [...m].sort((x, y) => y[1] - x[1]); };
// Sans accents ni majuscules : chercher « sherif » trouve « Shérif ».
const plain = s => s.normalize("NFD").replace(/[\u0300-\u036f]/g, "").toLowerCase();
const nf = new Intl.NumberFormat("fr-FR"), num = n => nf.format(n);
const factor = n => "×" + String(+n).replace(".", ",");
const longDay = d => new Date(d).toLocaleDateString("fr-FR", { day: "numeric", month: "long", year: "numeric", timeZone: "Europe/Paris" });
const divAt = elo => DIVISIONS.findLastIndex(d => elo >= d[1]);
const badge = (i, s = 16) => svg(UI.badge, DIVISIONS[i][2], s, 3.5);
const division = elo => `<span class="divi">${badge(divAt(elo))}${DIVISIONS[divAt(elo)][0]}</span>`;

let roles = [], rk = null, players = null, rows = [], season = null, history = [], error = null;
let latest = null; // identifiant de la dernière partie reçue
const S = { pq: "", sel: null, team: "all", rq: "", role: null };

/* ---------- données ---------- */
const roleKey = s => String(s).replace(/EHR$/, "").toLowerCase().replace(/[^a-z]/g, "");
// Un rôle est enregistré sous son identifiant anglais, qui ne change pas ; son nom français n’est que de l’affichage.
function roleOf(name) {
  const k = roleKey(name);
  return roles.find(r => roleKey(r.id) === k) || { name: VANILLA[k] ?? String(name).replace(/EHR$/, "").replace(/([a-z])([A-Z])/g, "$1 $2"), icon: UI.ask };
}
async function all(path) {
  const out = [];
  for (let from = 0; ; from += 1000) {
    const res = await fetch(`${cfg.supabaseUrl.replace(/\/$/, "")}/rest/v1/${path}&limit=1000&offset=${from}`, { headers: { apikey: cfg.supabaseAnonKey } });
    if (!res.ok) throw Object.assign(new Error(`erreur ${res.status}`), { status: res.status });
    const part = await res.json();
    out.push(...part);
    if (part.length < 1000) return out;
  }
}
async function get(file) {
  const r = await fetch(file);
  if (!r.ok) throw new Error(`erreur ${r.status}`);
  return r.json();
}
async function data() {
  const [p, g, h, n] = await Promise.all([all("leaderboard?select=*&order=id"), all("match_results?select=*&order=game_id,player_id"), all("season_history?select=*&order=season,player_id"), all("season_info?select=*&order=season")]);
  return { players: p, rows: g, history: h, season: n[0] };
}
// La base cache déjà l’Elo et les points d’un joueur en placement. Le site les retire aussi, pour ne jamais les montrer.
const HIDDEN = { points: null, detail: null, streak_factor: null, elo_before: null, elo_after: null };
function take(d) {
  const wait = new Set(d.players.filter(p => p.elo == null || placed(p) < PLACEMENT).map(p => p.id));
  season = d.season; history = d.history;
  rows = d.rows.map(v => v.season === season.season && wait.has(v.player_id) ? { ...v, ...HIDDEN } : v).sort((a, b) => new Date(b.ended_at) - new Date(a.ended_at));
  latest = rows[0]?.game_id ?? null;
  players = d.players.map(p => ({ ...p, elo: wait.has(p.id) ? null : p.elo, rows: rows.filter(v => v.player_id === p.id) }));
}
async function load() {
  try {
    [roles, rk] = await Promise.all([get("roles.json"), get("ranked.json")]);
    // Par camp, puis par ordre alphabétique, avec les rôles de la V2 à la fin de chaque camp.
    roles.sort((a, b) => TR.indexOf(a.team) - TR.indexOf(b.team) || a.version - b.version || a.name.localeCompare(b.name, "fr"));
    const at = id => roles.findIndex(r => r.id === id), sort = l => l.sort((a, b) => at(a) - at(b));
    sort(rk.neutrals); rk.compositions.forEach(([, , ...camp]) => camp.forEach(sort));
    take(await data());
  } catch (e) { error = e; console.error(e); }
  render();
}

/* ---------- actualisation : le site regarde seul si une partie est arrivée ---------- */
const EVERY = 60000;
let busy = false;
async function check() {
  if (busy || !players || error || document.hidden) return;
  busy = true;
  try {
    const res = await fetch(`${cfg.supabaseUrl.replace(/\/$/, "")}/rest/v1/match_results?select=game_id&order=ended_at.desc,game_id.desc&limit=1`, { headers: { apikey: cfg.supabaseAnonKey } });
    if (res.ok) {
      const [g] = await res.json();
      if ((g?.game_id ?? null) !== latest) {
        const old = new Set(rows.map(v => v.game_id));
        take(await data());
        refresh();
        const fresh = new Set(rows.map(v => v.game_id).filter(id => !old.has(id))).size;
        if (fresh) toast(fresh > 1 ? `${fresh} nouvelles parties reçues` : "Nouvelle partie reçue");
      }
    }
  } catch (e) { console.warn("Actualisation impossible, nouvel essai plus tard.", e); }
  busy = false;
}
function toast(t) {
  const el = $("toast");
  el.textContent = t; el.classList.add("on");
  clearTimeout(toast.t); toast.t = setTimeout(() => el.classList.remove("on"), 8000);
}
// Redessine la page sans déranger la lecture : défilement, recherche en cours et partie dépliée restent en place.
function refresh() {
  if (PAGES[route().a]) { side(); return; }
  const at = [".list", ".det"].map(q => document.querySelector(q)?.scrollTop ?? 0), y = scrollY, open = [...document.querySelectorAll(".more:not([hidden])")].map(m => m.dataset.game);
  const q = document.activeElement?.id === "q" && [document.activeElement.selectionStart, document.activeElement.selectionEnd];
  render();
  open.forEach(id => { const m = document.querySelector(`.more[data-game="${CSS.escape(id)}"]`); if (m) { m.hidden = false; document.querySelector(`[data-open="${m.id}"]`).setAttribute("aria-expanded", "true"); } });
  if (q) { $("q").focus({ preventScroll: true }); $("q").setSelectionRange(...q); }
  [".list", ".det"].forEach((k, i) => document.querySelector(k)?.scrollTo(0, at[i]));
  scrollTo(0, y);
}
const ranked = () => players.filter(p => p.elo != null).sort((a, b) => b.elo - a.elo || b.wins - a.wins || a.last_name.localeCompare(b.last_name)).map((p, i) => ({ ...p, rank: i + 1 }));
const placing = () => players.filter(p => p.elo == null && p.games > 0).sort((a, b) => placed(b) - placed(a) || b.games - a.games || a.last_name.localeCompare(b.last_name));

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
  document.querySelectorAll("button[data-fav]").forEach(b => { if (b.dataset.fav === t && b.dataset.id === id) b.outerHTML = (b.classList.contains("ib") ? miniStar : star)(t, id, n); });
}
const star = (t, id, n) => { const on = isFav(t, id); return `<button type="button" class="btn" aria-pressed="${on}" data-fav="${t}" data-id="${esc(id)}" data-n="${esc(n)}">${svg(UI.star, "currentColor", 16, 2.4)}${on ? "En favori" : "Ajouter aux favoris"}</button>`; };

const miniStar = (t, id, n) => { const on = isFav(t, id), l = on ? "Retirer des favoris" : "Ajouter aux favoris"; return `<button type="button" class="ib" title="${l}" aria-label="${l} : ${esc(n)}" aria-pressed="${on}" data-fav="${t}" data-id="${esc(id)}" data-n="${esc(n)}">${svg(UI.star, "currentColor", 16, 2.4)}</button>`; };
// Boutons au bout d’une ligne, visibles au survol. Une étoile active reste visible.
const quick = (t, id, n) => `<div class="quick">${miniStar(t, id, n)}<a class="ib" href="#/${t === "r" ? "role" : "joueur"}/${esc(id)}" title="Ouvrir la fiche" aria-label="Ouvrir la fiche : ${esc(n)}">${svg(UI.open, "currentColor", 16, 2.6)}</a></div>`;

/* ---------- navigation ---------- */
const route = () => { const [a = "", b = "", c = ""] = location.hash.replace(/^#\/?/, "").split("/").map(v => { try { return decodeURIComponent(v); } catch { return v; } }); return { a, b, c }; };
function side() {
  const { a, b } = route();
  const list = favs.filter(f => f.t === "r" ? roles.some(r => r.id === f.id) : !players || players.some(p => p.id === f.id));
  const here = f => (f.t === "p" ? a === "joueur" : a === "role") && b === f.id;
  const inFav = list.some(here);
  const top = [["", "Classement", UI.ladder, ["", "joueur"]], ["stats", "Statistiques", UI.stats, ["stats"]], ["roles", "Rôles", UI.roles, ["roles", "role"]], ["points", "Système de points", UI.points, ["points"]], ["ranked", "Réglages Ranked", UI.ranked, ["ranked"]]];
  $("side").innerHTML = `<a class="brand" href="#/"><svg aria-hidden="true" viewBox="0 0 24 24" width="22" height="22"><rect width="24" height="24" rx="6" fill="#f7f8f8"></rect><path d="M5 7h14M5 17h14" stroke="#08090a" stroke-width="2" stroke-linecap="round"></path><circle cx="9" cy="12" r="1.8" fill="#08090a"></circle><circle cx="15" cy="12" r="1.8" fill="#08090a"></circle></svg>Even More Roles</a>
  <nav class="nav" aria-label="Navigation principale">${top.map(([h, t, i, m]) => `<a class="it" href="#/${h}" ${m.includes(a) && !inFav ? `aria-current="${a === h ? "page" : "true"}"` : ""}>${svg(i, "currentColor", 16, 2.6)}<span>${t}</span></a>`).join("")}</nav>
  <nav class="fav" aria-label="Favoris"><h2>Favoris</h2>${list.map(f => {
    const r = f.t === "r" && roles.find(v => v.id === f.id), n = r ? r.name : players?.find(p => p.id === f.id)?.last_name ?? f.n;
    return `<div class="fr ${here(f) ? "on" : ""}"><a class="it" href="#/${r ? "role" : "joueur"}/${esc(f.id)}" ${here(f) ? 'aria-current="page"' : ""}>${r ? svg(r.icon, col(r.team)) : svg(UI.user, "var(--t3)")}<span>${esc(n)}</span></a><button type="button" class="fx" data-rm="${f.t}" data-id="${esc(f.id)}" data-n="${esc(n)}" aria-label="Retirer ${esc(n)} des favoris">${svg(UI.x, "currentColor", 14, 3)}</button></div>`;
  }).join("") || "<p>Clique sur l’étoile d’une fiche pour la garder ici. Pas besoin de compte.</p>"}</nav>`;
}
let last = null;
/* ---------- sommaire : chaque section a son adresse, par exemple #/points/series ---------- */
const PAGES = { points: r => r.b, ranked: r => r.b, role: r => r.c };
const sec = (id, title, tag = "h2") => `<${tag} id="s-${id}">${title}</${tag}>`;
const tocList = (base, items) => `<ul>${items.map(([id, t, sub]) => `<li${sub ? ' class="sub"' : ""}><a href="#/${base}/${id}" data-toc="${id}">${t}</a></li>`).join("")}</ul>`;
const toc = (base, items) => `<nav class="sec toc" aria-label="Sur cette page"><h2>Sur cette page</h2>${tocList(base, items)}</nav>`;
// Sur téléphone, le sommaire reste en haut de l’écran, replié.
const tocSmall = (base, items) => `<details class="tocm"><summary>Sur cette page<span></span></summary><nav aria-label="Sur cette page">${tocList(base, items)}</nav></details>`;
function goTo(id) {
  document.querySelector(".tocm")?.removeAttribute("open");
  const h = $("s-" + id);
  if (h) h.scrollIntoView(); else { document.querySelector(".list")?.scrollTo(0, 0); window.scrollTo(0, 0); }
  spy(h && id);
}
// Met en avant la section lue. Une section trop courte pour monter en haut de l’écran reste active juste après un clic.
let picked = null;
function spy(id) {
  const marks = [...document.querySelectorAll("[id^='s-']")], links = document.querySelectorAll("[data-toc]");
  if (!links.length) return;
  if (id) { picked = id; setTimeout(() => { picked = null; }, 400); }
  const cur = picked ?? (marks.findLast(h => h.getBoundingClientRect().top < 150) ?? marks[0])?.id.slice(2);
  links.forEach(l => { if (l.dataset.toc === cur) l.setAttribute("aria-current", "true"); else l.removeAttribute("aria-current"); });
  const label = document.querySelector(".tocm summary span");
  if (label) label.textContent = [...links].find(l => l.dataset.toc === cur)?.textContent ?? "";
}

function render() {
  const { a, b, c } = route(), part = PAGES[a]?.({ b, c });
  if (last?.done && last.a === a && PAGES[a] && (a !== "role" || last.b === b)) { last = { ...last, b, c }; goTo(part); return; }
  side();
  const pane = $("pane");
  let v;
  if (error && !(a === "points" || a === "ranked" && rk)) v = ["Erreur", `<div class="msg"><p>Impossible de charger les données (${esc(error.message)}).</p><p class="acts"><button type="button" class="btn" data-retry>Réessayer</button></p></div>`];
  else if (a === "points") v = pointsView();
  else if (a === "ranked" && rk) v = rankedView();
  else if (!players) v = ["Chargement", `<p class="msg">Chargement…</p>`];
  else if (a === "stats") v = statsView();
  else if (a === "roles") v = rolesView();
  else if (a === "role") v = roleView(b);
  else if (a === "joueur") v = playerView(b, c || "resume");
  else v = ladderView();
  document.title = `${v[0]} · Even More Roles`;
  const keep = last && last.a === a && last.b === b ? pane.querySelector(".list")?.scrollTop : 0;
  pane.innerHTML = v[1];
  if (last && !(last.a === a && last.b === b)) { window.scrollTo(0, 0); pane.focus({ preventScroll: true }); }
  else if (keep && last.c === c) pane.querySelector(".list")?.scrollTo(0, keep);
  last = { a, b, c, done: !!(players || error) };
  if (PAGES[a]) { if (part) goTo(part); else spy(); }
  if (players && !error) { if (a === "roles") fillRoles(); else if (!a) fillLadder(); }
}
const chips = (cur, list) => `<div class="chips" role="group" aria-label="Filtrer par camp">${list.map(([id, l, c]) => `<button type="button" class="chip" data-chip="${id}" aria-pressed="${id === cur}">${dot(c)}${l}</button>`).join("")}</div>`;
const search = (l, q) => `<label class="srch"><input type="search" id="q" aria-label="${l}" placeholder="${l}" value="${esc(q)}" autocomplete="off"></label>`;
const crumb = (t, h, n) => `<nav class="crumb" aria-label="Fil d’Ariane"><a href="#/${h}">${t}</a><i>/</i><b>${esc(n)}</b></nav>`;

/* ---------- classement ---------- */
function ladderView() {
  return ["Classement", `<header class="head"><h1>Classement</h1><span class="dim">Saison ${season.season}, jusqu’au ${longDay(new Date(season.ends_at) - 1)}</span>${search("Chercher un joueur", S.pq)}</header>
  <div class="cols"><div class="list"><table class="t" id="placed"><thead><tr><th class="n" scope="col">#</th><th scope="col">Joueur</th><th scope="col">Division</th><th class="n" scope="col">Elo</th><th class="n" scope="col">Dernière<span class="lg xl"> partie</span></th><th class="n lg w2" scope="col">Parties</th><th class="n lg w2" scope="col">Victoires</th><th class="n lg w3" scope="col">Série</th><th class="lg xl" scope="col"><span class="vh">Actions</span></th></tr></thead><tbody id="rows"></tbody></table><p class="msg" id="empty" hidden></p>
  <section id="placing" hidden><h2 class="gh">En placement</h2><ul id="placingRows"></ul></section>
  <section class="how"><h2>Comment ça marche</h2><dl><div><dt>${PLACEMENT} parties</dt><dd>de placement avant de voir son Elo</dd></div><div><dt>${DIVISIONS.length} divisions</dt><dd>de Fer à Challenger</dd></div><div><dt>${MIN_PLAYERS} à ${MAX_PLAYERS} joueurs</dt><dd>en mode Ranked pour qu’une partie compte</dd></div></dl><p class="acts"><a class="btn" href="#/points">Voir le système de points</a><a class="btn" href="#/ranked">Voir les réglages Ranked</a></p><p class="note">Even More Roles est un mod de fans, non affilié à Innersloth LLC.</p></section></div>
  <aside class="det lg" id="det" aria-label="Détail du joueur"></aside></div>`];
}
const streakText = n => n ? `<span class="${n > 0 ? "up" : "down"}">${plural(Math.abs(n), n > 0 ? "victoire" : "défaite")}</span>` : NONE;
function progress(elo) {
  const i = divAt(elo), next = DIVISIONS[i + 1], from = DIVISIONS[i][1];
  return `<div class="bar" style="--c:${DIVISIONS[i][2]}"><i style="width:${next ? 100 * (elo - from) / (next[1] - from) : 100}%"></i></div><p class="note">${next ? `Encore ${plural(next[1] - elo, "point")} avant ${next[0]}` : "Division la plus haute"}</p>`;
}
const steps = n => `<span class="steps" role="img" aria-label="${n} parties de placement sur ${PLACEMENT}">${Array.from({ length: PLACEMENT }, (_, i) => `<i class="${i < n ? "on" : ""}"></i>`).join("")}</span>`;
// Les parties d’un joueur sont triées de la plus récente à la plus ancienne.
const lastPoints = p => { const v = p.rows.find(g => g.season === season.season); return v?.points == null ? NONE : signed(v.points); };
function fillLadder() {
  const list = ranked(), wait = placing(), q = S.pq.trim().toLowerCase(), hit = p => p.last_name.toLowerCase().includes(q);
  const vis = list.filter(hit), visWait = wait.filter(hit), s = [...list, ...wait].find(p => p.id === S.sel) || list[0] || wait[0];
  const name = p => `<div class="who">${av(p.last_name)}<button type="button" class="hit" data-player="${p.id}">${esc(p.last_name)}</button></div>`;
  $("rows").innerHTML = vis.map(p => `<tr class="row ${p.id === s.id ? "on" : ""}"><td class="n dim">${p.rank}</td><th scope="row">${name(p)}</th><td>${division(p.elo)}</td><td class="n"><b>${num(p.elo)}</b></td><td class="n">${lastPoints(p)}</td><td class="n lg w2">${p.games}</td><td class="n lg w2">${pct(p.wins, p.games)}</td><td class="n lg w3">${streakText(p.streak)}</td><td class="lg xl">${quick("p", p.id, p.last_name)}</td></tr>`).join("");
  $("placed").hidden = !vis.length;
  $("empty").hidden = vis.length > 0 || visWait.length > 0 && !!q;
  $("empty").textContent = q ? "Aucun joueur ne porte ce nom." : wait.length ? "Personne n’a encore fini son placement cette saison." : "Aucune partie classée cette saison pour l’instant.";
  $("placing").hidden = !visWait.length;
  $("placingRows").innerHTML = visWait.map(p => `<li class="role row wait ${p.id === s.id ? "on" : ""}">${name(p)}${steps(placed(p))}<small>${placed(p)}/${PLACEMENT}</small><div class="lg">${quick("p", p.id, p.last_name)}</div></li>`).join("");
  $("det").innerHTML = s ? `<div class="top">${av(s.last_name, "l")}<h2 class="big">${esc(s.last_name)}</h2>${s.elo == null ? `<p>En placement (${placed(s)}/${PLACEMENT})</p>${steps(placed(s))}<p class="dim">Son Elo reste caché jusqu’à son ${PLACEMENT}e match de placement.</p>` : `<p>${division(s.elo)}</p><p class="elo">${num(s.elo)}</p><p>Rang ${s.rank}</p>`}<div class="acts"><a class="btn" href="#/joueur/${s.id}">Ouvrir la fiche</a>${star("p", s.id, s.last_name)}</div></div>
  ${s.elo == null ? "" : `<section class="sec"><h2>Prochaine division</h2>${progress(s.elo)}</section>`}
  <section class="sec"><h2>Cette saison</h2><dl><div class="kv"><dt>Victoires</dt><dd>${s.wins}</dd></div><div class="kv"><dt>Défaites</dt><dd>${s.games - s.wins}</dd></div><div class="kv"><dt>Série en cours</dt><dd>${streakText(s.streak)}</dd></div>${s.elo == null ? "" : `<div class="kv"><dt>Dernière partie</dt><dd>${lastPoints(s)}</dd></div>`}</dl></section>` : "";
}

/* ---------- fiche joueur ---------- */
const cells = (...groups) => `<div class="cells">${groups.map(g => `<dl>${g.map(([a, b, i]) => `<div><dt>${b}</dt><dd>${i ? svg(i[0], i[1], 20, 2.4) : ""}<span>${a ?? NONE}</span></dd></div>`).join("")}</dl>`).join("")}</div>`;
const li = (a, b, c = "") => `<li class="li"><span>${a}</span><span>${b}${c === "" ? "" : `<span class="dim">${c}</span>`}</span></li>`;
const pan = (t, x) => `<section class="pan"><h2>${t}</h2>${x}</section>`;
const day = d => new Date(d).toLocaleDateString("fr-FR", { day: "2-digit", month: "2-digit" });
const when = d => `${day(d)} ${new Date(d).toLocaleTimeString("fr-FR", { hour: "2-digit", minute: "2-digit" })}`;
const roleCell = (n, team) => { const r = roleOf(n); return `<div class="who">${svg(r.icon, col(r.team ?? team), 18)}${esc(r.name)}</div>`; };
const nameOf = id => id && players.find(p => p.id === id)?.last_name;
function playerView(id, tab) {
  const p = ranked().find(v => v.id === id) || players.find(v => v.id === id);
  if (!p) return ["Joueur introuvable", `<div class="msg"><p>Ce joueur n’est pas dans le classement.</p><p class="acts"><a class="btn" href="#/">Voir le classement</a></p></div>`];
  if (!TABS.some(t => t[0] === tab)) tab = "resume";
  const g = p.rows, colors = count(g, v => v.color || null);
  const body = { resume: tabResume, stats: tabStats, roles: tabRoles, parties: tabGames, ranked: tabRanked }[tab](p, g, colors);
  const state = p.elo == null ? `En placement (${placed(p)}/${PLACEMENT})` : `${division(p.elo)} · ${num(p.elo)} Elo · rang ${p.rank}`;
  return [p.last_name, `<header class="head">${crumb("Classement", "", p.last_name)}<div class="right">${star("p", p.id, p.last_name)}</div></header>
  <div class="cols"><div class="list"><div class="sheet"><div class="id">${colors.length ? dot(COLORS[colors[0][0]] ?? "var(--t3)", 48) : av(p.last_name, "l")}<div><h1>${esc(p.last_name)}</h1><p>${state}</p></div></div>
  <nav class="tabs" aria-label="Sections de la fiche">${TABS.map(([k, l]) => `<a href="#/joueur/${p.id}${k === "resume" ? "" : "/" + k}" ${k === tab ? 'aria-current="page"' : ""}>${l}</a>`).join("")}</nav>${body}</div></div></div>`];
}
const ordinal = n => `${n}<small>${n === 1 ? "er" : "e"}</small>`;
function tabResume(p, g) {
  let best = 0, run = 0;
  [...g].reverse().forEach(v => { run = v.won ? run + 1 : 0; best = Math.max(best, run); });
  const crew = g.filter(v => v.team === "crewmate"), votes = sum(crew, v => v.votes), impG = g.filter(v => v.team === "impostor");
  // Un Shérif ou un Devin qui se trompe meurt de sa main : ce n’est pas un rival.
  const foe = count(g.filter(v => v.killed_by !== p.id && nameOf(v.killed_by)), v => v.killed_by)[0];
  const prey = count(rows.filter(v => v.killed_by && v.killed_by === p.id && v.player_id !== p.id), v => v.player_id)[0];
  const imp = new Map(impG.map(v => [v.game_id, v.won])), duo = {};
  rows.forEach(v => { if (v.team === "impostor" && v.player_id !== p.id && imp.has(v.game_id)) { const d = duo[v.player_id] ??= [0, 0]; d[1]++; if (imp.get(v.game_id)) d[0]++; } });
  const mate = Object.entries(duo).filter(d => d[1][0]).sort((a, b) => b[1][0] - a[1][0] || a[1][1] - b[1][1])[0];
  const who = c => `<a class="lk" href="#/joueur/${esc(c)}">${esc(nameOf(c) ?? "?")}</a>`;
  const wins = g.filter(v => v.won).length;
  return (p.elo == null ? `<div class="pan prog"><h2>Matchs de placement</h2>${steps(placed(p))}<p class="note">${p.games ? `Encore ${plural(PLACEMENT - placed(p), "partie")} avant de découvrir son Elo.` : "Aucune partie classée cette saison."}</p></div>` : `<div class="pan prog"><h2>${division(p.elo)}</h2>${progress(p.elo)}</div>`)
    + cells([[g.length, "parties, toutes saisons", I.games], [pct(wins, g.length), "victoires", I.wins], [pct(g.filter(v => !v.death).length, g.length), "parties finies vivant", I.alive], [impG.length ? dec(sum(impG, v => v.kills) / impG.length) : null, "kills par partie en Imposteur", I.kills]],
    [[pct(sum(crew, v => v.good_votes), votes), "bons votes (Coéquipier)", I.vote], [streakText(p.streak), "série en cours", I.streak], [plural(best, "victoire"), "meilleure série", I.best], [g.length ? plural(Math.max(...g.map(v => v.kills)), "kill") : null, "record en une partie", I.medal]])
    + `<div class="pans">${pan("Victoires par camp", `<ul>${CAMPS.map(k => { const t = g.filter(v => v.team === k), w = t.filter(v => v.won).length; return `<li class="lb"><div>${dot(col(k))}<span class="nm">${TEAMS[k][0]}</span><b>${pct(w, t.length)}</b><span class="q">${w}/${t.length}</span></div><div class="bar"><i style="--c:${col(k)};width:${t.length ? 100 * w / t.length : 0}%"></i></div></li>`; }).join("")}</ul>`)}
    ${pan("Rivalités", `<ul>${li(`Bête noire <span class="dim">l’a tué le plus</span>`, foe ? who(foe[0]) : NONE, foe ? `${foe[1]} fois` : "")}${li("Victime préférée", prey ? who(prey[0]) : NONE, prey ? `${prey[1]} fois` : "")}${li("Meilleur duo d’Imposteurs", mate ? who(mate[0]) : NONE, mate ? `${mate[1][0]}/${mate[1][1]} victoires` : "")}</ul>`)}</div>`;
}
function tabStats(p, g) {
  const n = g.length, add = g.filter(v => v.add_ons?.length), tot = f => sum(g, f), part = f => pct(g.filter(f).length, n);
  const ju = tot(v => v.verdicts), sh = tot(v => v.sheriff_kills), sk = tot(v => v.skips), vo = tot(v => v.votes), times = g.map(v => v.task_time).filter(Boolean);
  const h = (t, c, f = "") => `<h2 class="h ${f}">${t}</h2>${cells(c)}`, ratio = (a, b) => b ? `${pct(a, b)} <small>${a}/${b}</small>` : null;
  return h("Jeu", [[tot(v => v.kills), "kills", I.kills], [part(v => !["crewmate", "impostor"].includes(roleKey(v.role))), "parties avec un rôle spécial", I.special], [g.filter(v => v.death === "kill").length, "fois tué", I.killed], [g.filter(v => v.death === "vote" || v.death === "judge").length, "fois éjecté", I.ejected], [`${add.filter(v => v.won).length}/${add.length}`, "avec un add-on (victoires / parties)", I.addon]], "f")
    + h("Survie", [[part(v => v.first_death), "premier mort de la partie", I.first], [part(v => v.death_round === 1), "mort au tour 1", I.round1], [part(v => v.death_round === 2), "mort au tour 2", I.round2], [n ? mmss(mean(g.map(v => v.lived))) : null, "temps de survie moyen", I.clock], [n ? pct(mean(g.map(v => v.length ? Math.min(1, v.lived / v.length) : 1)), 1) : null, "de la partie passée vivant, en moyenne", I.part]])
    + h("Votes et meetings", [[pct(sk, sk + vo), "votes « passer »", I.skip], [tot(v => v.reports), "corps signalés", I.report], [tot(v => v.buzzes), "meetings d’urgence lancés", I.button], [g.some(v => v.jester_out != null) ? tot(v => v.jester_out) : null, "votes qui ont éjecté le Bouffon", roleIcon("jester")]])
    + h(isPlayable("sheriff") ? "Juge et Shérif" : "Juge", [[ratio(tot(v => v.verdicts_ok), ju), "jugements réussis", roleIcon("judge")], ...(isPlayable("sheriff") ? [[ratio(tot(v => v.sheriff_ok), sh), "tirs réussis", roleIcon("sheriff")]] : [])])
    + h("Tâches", [[pct(tot(v => v.tasks_done), tot(v => v.tasks_total)), "tâches terminées", I.tasks], [times.length ? mmss(mean(times)) : null, "pour finir ses tâches, en moyenne", I.timer], [times.length ? mmss(Math.min(...times)) : null, "record des tâches", I.record]]);
}
function tabRoles(p, g, colors) {
  const adds = count(g.flatMap(v => v.add_ons || []), v => v).map(([a, c]) => [a, c, g.filter(v => v.add_ons?.includes(a) && v.won).length]);
  const tr = count(g, v => roleKey(v.role)).map(([r, c]) => {
    const m = g.filter(v => roleKey(v.role) === r), w = m.filter(v => v.won).length, crew = m[0].team === "crewmate", t = m.map(v => v.task_time).filter(Boolean);
    return `<tr><th scope="row">${roleCell(r, m[0].team)}</th><td class="n">${c}</td><td class="n">${pct(w, c)} <span class="dim">(${w})</span></td><td class="n">${sum(m, v => v.kills)}</td><td class="n">${pct(m.filter(v => !v.death).length, c)}</td><td class="n">${crew ? pct(sum(m, v => v.good_votes), sum(m, v => v.votes)) : NONE}</td><td class="n">${t.length ? mmss(mean(t)) : NONE}</td></tr>`;
  }).join("");
  return `<h2 class="h">Ses rôles</h2><div class="box"><table class="t"><thead><tr><th scope="col">Rôle</th>${["Parties", "Victoires", "Kills", "Fini vivant", "Bons votes", "Tâches (moy.)"].map(t => `<th class="n" scope="col">${t}</th>`).join("")}</tr></thead><tbody>${tr}</tbody></table></div>
    <div class="pans">${pan("Couleurs", `<ul>${colors.slice(0, 5).map(c => li(dot(COLORS[c[0]] ?? "var(--t3)", 10) + esc(c[0]), c[1])).join("")}</ul>`)}${pan("Add-ons", adds.length ? `<ul>${adds.map(a => { const r = roleOf(a[0]); return li(svg(r.icon, col(r.team), 18) + esc(r.name), plural(a[1], "partie"), pct(a[2], a[1])); }).join("")}</ul><p class="note" style="margin:4px 0 8px">Le pourcentage est le taux de victoire.</p>` : `<p class="note" style="margin:0 0 10px">Aucune partie avec un add-on.</p>`)}</div>`;
}
const result = v => `<span class="${v.won ? "up" : "down"}">${v.won ? "Victoire" : "Défaite"}</span>`;
// Un joueur mort puis parti garde sa vraie cause de mort : left_game dit s’il a quitté.
const quit = v => v.left_game ?? v.death === "left";
function death(v) {
  if (!v.death || v.death === "left") return quit(v) ? `<span class="dim">A quitté</span>` : "Vivant";
  const k = nameOf(v.killed_by) ?? v.killer_name;
  const s = { vote: "éjecté", judge: "éjecté par un Juge", other: "mort avec son amoureux" }[v.death] ?? (v.killed_by === v.player_id ? "mort de sa propre erreur" : k ? `tué par ${esc(k)}` : "tué");
  return `<span class="dim">${v.death_round ? `T${v.death_round}, ${s}` : s[0].toUpperCase() + s.slice(1)}${quit(v) ? ", puis a quitté" : ""}</span>`;
}
// Le détail des points : « Victoire +20 », « 2 bons votes +4 »… puis les multiplicateurs.
function detail(v) {
  if (v.spared) return `<ul class="pts"><li>${v.death === "other" ? "Mort avec son amoureux" : "Tué"} au premier tour <b>0 point</b></li></ul>`;
  return `<ul class="pts">${v.detail.map(([k, n]) => `<li>${k === "loss" && quit(v) ? "Partie quittée" : esc(REASONS[k]?.(v, n) ?? k)} ${signed(n)}</li>`).join("")}${+v.streak_factor > 1 ? `<li>Série de ${v.won ? "victoires" : "défaites"} <b>${factor(v.streak_factor)}</b></li>` : ""}${v.placement ? `<li>Placement <b>${factor(PLACEMENT_FACTOR)}</b></li>` : ""}</ul>`;
}
function tabGames(p, g) {
  if (!g.length) return `<p class="dim">Aucune partie classée.</p>`;
  const list = g.slice(0, 20), pts = list.some(v => v.points != null), wait = list.some(v => v.points == null);
  return `<div class="box"><table class="t"><thead><tr><th scope="col">Date</th><th scope="col">Rôle</th><th scope="col">Résultat</th>${pts ? `<th class="n" scope="col">Points</th>` : ""}<th class="n" scope="col">Kills</th><th scope="col">Mort</th><th class="n" scope="col">Tâches</th></tr></thead><tbody>${list.map((v, i) => `<tr class="row"><td>${v.points == null ? when(v.ended_at) : `<button type="button" class="hit" data-open="d${i}" aria-expanded="false" aria-controls="d${i}">${when(v.ended_at)}</button>`}</td><td>${roleCell(v.role, v.team)}</td><td>${result(v)}</td>${pts ? `<td class="n">${v.points == null ? NONE : `<b>${signed(v.points)}</b>`}</td>` : ""}<td class="n">${v.kills}</td><td>${death(v)}</td><td class="n">${v.tasks_total ? `${v.tasks_done}/${v.tasks_total}` : NONE}</td></tr>${v.points == null ? "" : `<tr class="more" id="d${i}" data-game="${esc(v.game_id)}" hidden><td colspan="7">${detail(v)}</td></tr>`}`).join("")}</tbody></table></div><p class="note">${g.length > 1 ? `Ses ${list.length} dernières parties.` : "Sa seule partie."}${pts ? " Clique sur une partie pour voir le détail de ses points." : ""}${wait ? ` Les points restent cachés pendant les ${PLACEMENT} matchs de placement.` : ""}${wait && list.some(v => v.spared && v.points == null) ? " Une partie où il est tué au premier tour ne compte pas dans ces matchs." : ""}</p>`;
}
// Les saisons durent 3 mois et se suivent : leurs dates se déduisent de la saison en cours.
function seasonDates(n) {
  const start = k => { const d = new Date(season.starts_at); d.setUTCMonth(d.getUTCMonth() + 3 * (k - season.season)); return d; };
  const f = d => d.toLocaleDateString("fr-FR", { day: "numeric", month: "short", year: "numeric", timeZone: "Europe/Paris" });
  return `${f(start(n))} au ${f(new Date(start(n + 1) - 432e5))}`;
}
function finalRank(h) {
  const all = history.filter(v => v.season === h.season);
  return `${ordinal(1 + all.filter(v => v.elo > h.elo || v.elo === h.elo && v.wins > h.wins).length)} <span class="dim">sur ${all.length}</span>`;
}
function tabRanked(p, g) {
  const cur = g.filter(v => v.season === season.season && v.points != null), r = cur.slice(0, 20), past = history.filter(h => h.player_id === p.id).sort((a, b) => b.season - a.season);
  const pts = r.length ? [r[r.length - 1].elo_before, ...r.map(v => v.elo_after).reverse()] : [];
  const now = p.elo == null ? `<div class="pan prog"><h2>Matchs de placement</h2>${steps(placed(p))}<p class="note">Son Elo et sa courbe apparaîtront après ses ${PLACEMENT} matchs de placement.</p></div>`
    : cells([[num(p.elo), "Elo", I.elo], [division(p.elo), "division"], [ordinal(p.rank), "au classement", I.rank], [num(Math.max(...cur.map(v => v.elo_after))), "meilleur Elo de la saison", I.best]])
      + `<h2 class="h" style="margin-bottom:0">Elo sur ses ${r.length} dernières parties de la saison</h2>${chart(pts, r)}`;
  return now + `<h2 class="h">Saisons passées</h2>${past.length ? `<div class="box"><table class="t past"><thead><tr><th scope="col">Saison</th><th scope="col">Division finale</th><th class="n" scope="col">Elo final</th><th class="n" scope="col">Rang final</th><th class="n" scope="col">Parties</th><th class="n" scope="col">Victoires</th></tr></thead><tbody>${past.map(h => `<tr><th scope="row">Saison ${h.season}<small>${seasonDates(h.season)}</small></th><td>${division(h.elo)}</td><td class="n"><b>${num(h.elo)}</b></td><td class="n">${finalRank(h)}</td><td class="n">${h.games}</td><td class="n">${pct(h.wins, h.games)}</td></tr>`).join("")}</tbody></table></div>` : `<p class="dim">Sa division finale s’affichera ici à la fin de la saison.</p>`}<p class="acts" style="margin-top:24px"><a class="btn" href="#/points">Voir le système de points</a></p>`;
}
function chart(pts, r) {
  if (pts.length < 2) return "";
  const span = Math.max(...pts) - Math.min(...pts), step = [20, 50, 100, 200, 500].find(v => span / v <= 4) ?? 1000, lo = Math.max(0, Math.floor((Math.min(...pts) - 4) / step) * step), hi = Math.max(lo + 2 * step, Math.ceil((Math.max(...pts) + 4) / step) * step);
  const y = v => 100 - 100 * (v - lo) / (hi - lo), d = "M" + pts.map((v, i) => `${(100 * i / (pts.length - 1)).toFixed(2)} ${y(v).toFixed(2)}`).join("L"), lines = [];
  for (let v = lo; v <= hi; v += step) lines.push(`<div class="g" style="top:${y(v)}%"><span>${v}</span></div>`);
  const end = pts[pts.length - 1];
  return `<div class="chart" role="img" aria-label="Elo de ${pts[0]} à ${end}, maximum ${Math.max(...pts)}, minimum ${Math.min(...pts)}.">${lines.join("")}<svg aria-hidden="true" viewBox="0 0 100 100" preserveAspectRatio="none"><path d="${d}L100 100L0 100Z" fill="#6fa8f5" fill-opacity=".09"></path><path d="${d}" fill="none" stroke="#6fa8f5" stroke-width="2" stroke-linejoin="round" vector-effect="non-scaling-stroke"></path></svg><span class="pt" style="left:calc(100% - 48px);top:${y(end)}%"></span></div><div class="cap"><span>${day(r[r.length - 1].ended_at)}</span><span>${r.length > 1 ? day(r[0].ended_at) : ""}</span></div>`;
}

/* ---------- statistiques : camps et rôles ---------- */
function statsView() {
  const wins = new Map(rows.filter(v => v.won).map(v => [v.game_id, v.team])), games = wins.size;
  const bar = (mark, name, c, a, b) => `<li class="lb"><div>${mark}<span class="nm">${name}</span><span class="dim"><b>${pct(a, b)}</b>${b ? ` · ${num(a)}/${num(b)}` : ""}</span></div><div class="bar"><i style="--c:${c};width:${b ? 100 * a / b : 0}%"></i></div></li>`;
  // Un add-on se joue en plus du rôle : il a sa propre ligne, sans kills.
  const line = (k, team, m) => ({ k, team, n: m.length, w: m.filter(v => v.won).length, kills: team === "addon" ? null : sum(m, v => v.kills) });
  const played = count(rows, v => roleKey(v.role)).map(([k]) => { const m = rows.filter(v => roleKey(v.role) === k); return line(k, roleOf(k).team ?? m[0].team, m); });
  const adds = count(rows.flatMap(v => v.add_ons || []), roleKey).map(([k]) => line(k, "addon", rows.filter(v => v.add_ons?.some(a => roleKey(a) === k))));
  const list = [...played.filter(v => !["crewmate", "impostor"].includes(v.k)), ...adds].sort((a, b) => b.n - a.n);
  const neutral = list.filter(v => v.team === "neutral"), icon = k => { const r = roleOf(k); return svg(r.icon, col(r.team), 18); }, tot = f => sum(rows, f);
  // Le Méchant Devin devine aussi : ses essais ne comptent pas ici.
  const nice = f => sum(rows.filter(v => roleKey(v.role) === "niceguesser"), f);
  const best = list.filter(v => v.team === "impostor").sort((a, b) => b.w / b.n - a.w / a.n || b.n - a.n).slice(0, 3);
  const name = v => { const r = roleOf(v.k); return `<div class="who">${svg(r.icon, col(v.team), 18)}${r.id ? `<a class="hit" href="#/role/${r.id}">${esc(r.name)}</a>` : esc(r.name)}</div>`; };
  const body = !rows.length ? `<p class="dim">Aucune partie classée pour l’instant. Les statistiques apparaîtront après la première.</p>` : `<div class="pans three">
    ${pan("Qui gagne ?", `<ul>${CAMPS.map(k => bar(dot(col(k)), TEAMS[k][1], col(k), [...wins.values()].filter(t => t === k).length, games)).join("")}</ul>`)}
    ${pan("Rôles Neutres", neutral.length ? `<ul>${neutral.map(v => bar(icon(v.k), esc(roleOf(v.k).name), col("neutral"), v.w, v.n)).join("")}</ul>` : `<p class="note" style="margin:0 0 10px">Aucune partie avec un Neutre.</p>`)}
    <div class="col">${pan(isPlayable("sheriff") ? "Juge, Shérif et Gentil Devin" : "Juge et Gentil Devin", `<ul>${bar(icon("judge"), "Jugements réussis", col("crewmate"), tot(v => v.verdicts_ok), tot(v => v.verdicts))}${isPlayable("sheriff") ? bar(icon("sheriff"), "Tirs réussis", col("crewmate"), tot(v => v.sheriff_ok), tot(v => v.sheriff_kills)) : ""}${bar(icon("nice-guesser"), "Rôles devinés", col("crewmate"), nice(v => v.guesses_ok), nice(v => v.guesses))}</ul>`)}
    ${pan("Meilleurs rôles Imposteur", best.length ? `<p class="note">Par % de victoires.</p><ul>${best.map(v => bar(icon(v.k), esc(roleOf(v.k).name), col("impostor"), v.w, v.n)).join("")}</ul>` : `<p class="note" style="margin:0 0 10px">Aucune partie avec un rôle Imposteur.</p>`)}</div></div>
    <h2 class="h">Rôles spéciaux</h2>${list.length ? `<div class="box"><table class="t st"><thead><tr><th scope="col">Rôle</th><th class="lg" scope="col">Camp</th>${["Fois joué", "Victoires", "Kills"].map(t => `<th class="n" scope="col">${t}</th>`).join("")}</tr></thead><tbody>${list.map(v => `<tr class="row"><th scope="row">${name(v)}</th><td class="lg"><span class="tag" style="--c:${col(v.team)}">${TEAMS[v.team][0]}</span></td><td class="n">${num(v.n)}</td><td class="n">${pct(v.w, v.n)}</td><td class="n">${v.kills == null ? NONE : num(v.kills)}</td></tr>`).join("")}</tbody></table></div>` : `<p class="dim">Aucun rôle spécial joué pour l’instant.</p>`}`;
  return ["Statistiques", `<div class="cols"><div class="list"><div class="sheet"><div class="ttl"><h1>Statistiques</h1><p>Camps et rôles sur toutes les parties classées.</p></div>${body}</div></div></div>`];
}

/* ---------- système de points ---------- */
function pointsView() {
  const P = n => signed(n);
  const table = (head, body) => `<div class="bx"><table class="t"><thead><tr>${head.map(([h, n]) => `<th scope="col" ${n ? 'class="n"' : ""}>${h}</th>`).join("")}</tr></thead><tbody>${body.join("")}</tbody></table></div>`;
  const act = (name, pts, note) => `<li><div><b>${name}</b>${note ? `<p>${note}</p>` : ""}</div><span>${pts}</span></li>`;
  const group = (id, t, c, l) => `${sec(id, dot(c) + t, "h3")}<ul class="acl">${l.join("")}</ul>`;
  const ends = season ? ` La saison ${season.season} se termine le ${longDay(new Date(season.ends_at) - 1)}.` : "";
  const items = [["divisions", "Les divisions"], ["placement", "Les matchs de placement"], ["resultat", "Le résultat de la partie"], ["actions", "Tes actions"], ["tous", "Tout le monde", 1], ["coequipier", "Coéquipier", 1], ["imposteur", "Imposteur", 1], ["juge", "Juge", 1], ...(isPlayable("sheriff") ? [["sherif", "Shérif", 1]] : []), ["devin", "Gentil Devin", 1], ["series", "Les séries"], ["premier-tour", "Tué au premier tour"], ["exemple", "Un exemple"], ["saisons", "Les saisons"], ["regles", "Les règles à connaître"]];
  return ["Système de points", `<header class="head"><h1>Système de points</h1></header><div class="cols"><div class="list">${tocSmall("points", items)}<article class="art">
  <h1>Comment gagner de l’Elo</h1><p class="lead">Une victoire fait monter, une défaite fait descendre. Ce que tu fais pendant la partie décide de combien.</p>

  ${sec("divisions", "Les divisions")}<p>Chaque joueur a un seul Elo, tous rôles confondus. Il redescend de division dès qu’il passe sous son palier.</p>
  ${table([["Division"], ["Elo", 1], ["Points pour monter", 1]], DIVISIONS.map((d, i) => { const n = DIVISIONS[i + 1]; return `<tr><th scope="row"><span class="divi">${badge(i, 20)}${d[0]}</span></th><td class="n">${n ? `${num(d[1])} à ${num(n[1] - 1)}` : `${num(d[1])} et plus`}</td><td class="n">${n ? n[1] - d[1] : NONE}</td></tr>`; }))}

  ${sec("placement", "Les matchs de placement")}<p>Au début de chaque saison, ton Elo est caché pendant tes ${PLACEMENT} premières parties classées. Tu pars de ${START} points, et tes gains comme tes pertes sont multipliés par ${String(PLACEMENT_FACTOR).replace(".", ",")}. Ta division apparaît après la ${PLACEMENT}e partie. Une partie où tu es <a class="lk" href="#/points/premier-tour">tué au premier tour</a> ne compte pas dans ces ${PLACEMENT} matchs.</p>

  ${sec("resultat", "1. Le résultat de la partie")}<p>Un Neutre gagne rarement, donc sa victoire rapporte plus et sa défaite coûte moins. Un <a class="lk" href="#/role/cupid">amoureux</a> qui ne gagne plus avec son camp a les mêmes points qu’un Neutre, sans points de vote, de kill ni de tâches.</p>
  ${table([["Camp"], ["Victoire", 1], ["Défaite", 1]], [["crewmate", 20, -20], ["impostor", 20, -20], ["neutral", 40, -10]].map(([k, w, l]) => `<tr><th scope="row"><span class="divi">${dot(col(k))}${TEAMS[k][0]}</span></th><td class="n"><b>${P(w)}</b></td><td class="n"><b>${P(l)}</b></td></tr>`))}

  ${sec("actions", "2. Tes actions")}<p>Elles s’ajoutent au résultat, que tu gagnes ou que tu perdes.</p>
  ${group("tous", "Tout le monde", "var(--t1)", [act("Finir la partie vivant", P(3))])}
  ${group("coequipier", "Coéquipier", col("crewmate"), [act("Finir toutes ses tâches", P(10), "Même une fois mort, en les faisant ou avec /task."), act("Finir la moitié de ses tâches", P(5), "Remplacé par le +10 si tu les finis toutes."), act("Voter un Imposteur ou un Neutre", P(2), "Par meeting, 6 points au maximum. Compte même s’il n’est pas éjecté."), act("Voter le Bouffon", P(-5), "Une seule fois par partie, même s’il n’est pas éjecté."), act("Faire éjecter le Bouffon", P(-5), "Si tu as voté pour lui à cette réunion. S’ajoute aux 5 points perdus pour le vote : 10 points en tout.")])}
  ${group("imposteur", "Imposteur", col("impostor"), [act("Faire un kill", P(2), "8 points au maximum par partie."), act("Kill par marque", P(3), "Pour chaque joueur tué par une marque de la Sorcière, à la place des 2 points d’un kill. Sans maximum."), act("Faire éjecter un Coéquipier", P(3), "À chaque éjection, si tu as voté pour lui.")])}
  ${group("juge", "Juge", col("crewmate"), [act("Juger un Imposteur ou un Neutre", P(3)), act("Juger un Coéquipier", P(-3))])}
  ${isPlayable("sheriff") ? group("sherif", "Shérif", col("crewmate"), [act("Tuer un Imposteur ou un Neutre", P(4)), act("Tuer un Coéquipier", P(-4))]) : ""}
  ${group("devin", "Gentil Devin", col("crewmate"), [act("Deviner le bon rôle", P(4)), act("Se tromper de rôle", P(-4))])}

  ${sec("series", "3. Les séries")}<p>Le total de la partie est multiplié selon ta série en cours.</p>
  ${table([["Parties de suite"], ...["1", "2", "3", "4", "5", "6 et +"].map(n => [n, 1])], [["Victoires", [1, 1.1, 1.2, 1.2, 1.2, 1.2]], ["Défaites", [1, 1.1, 1.2, 1.3, 1.4, 1.5]]].map(([n, l]) => `<tr><th scope="row">${n}</th>${l.map(v => `<td class="n">${factor(v)}</td>`).join("")}</tr>`))}

  ${sec("premier-tour", "Tué au premier tour")}<p>Si un autre joueur te tue avant la première réunion, tu ne gagnes et ne perds aucun point, que ton camp gagne ou perde. C’est pareil si tu meurs à ce moment avec ton amoureux.</p>
  <ul class="rules"><li>La partie compte quand même comme une victoire ou une défaite, et ta série suit le résultat de ton camp.</li><li>Elle ne compte pas dans tes ${PLACEMENT} matchs de placement.</li><li>Si tu quittes avant la fin, c’est une défaite normale.</li><li>Mourir de ta propre erreur ou être éjecté à la première réunion ne change rien : tes points sont calculés comme d’habitude.</li></ul>

  ${sec("exemple", "Un exemple")}<p>Un Coéquipier gagne sa 3e partie de suite. Il a fait deux bons votes, fini toutes ses tâches et survécu.</p>
  <ul class="pts big"><li>Victoire ${P(20)}</li><li>2 bons votes ${P(4)}</li><li>Toutes ses tâches ${P(10)}</li><li>Vivant à la fin ${P(3)}</li><li>Série de victoires <b>×1,2</b></li></ul><p class="tot">37 × 1,2 = <b class="up">+44 points</b></p>

  ${sec("saisons", "Les saisons")}<p>Une saison dure 3 mois. À la fin, tout le monde repart en placement à ${START} points. Tes stats restent, et ta fiche garde ta division finale.${ends}</p>

  ${sec("regles", "Les règles à connaître")}<ul class="rules"><li>Une partie est classée si l’hôte a coché Ranked, de ${MIN_PLAYERS} à ${MAX_PLAYERS} joueurs. L’hôte doit être autorisé, et les parties amicales ne comptent pas. <a class="lk" href="#/ranked">Voir les réglages Ranked</a></li><li>Une victoire rapporte toujours au moins 1 point, et une défaite en coûte toujours au moins 1, sauf si tu es <a class="lk" href="#/points/premier-tour">tué au premier tour</a>.</li><li>Quitter avant la fin, même une fois mort, compte comme une défaite, même si ton camp gagne. Tes points d’actions sont annulés, ta série de victoires s’arrête, et une série de défaites s’allonge. Une déconnexion ou un crash compte pareil.</li><li>L’Elo ne descend jamais sous 0.</li><li>Un joueur sans code ami peut jouer, mais il n’a pas d’Elo.</li></ul>
  </article></div><aside class="det lg">${toc("points", items)}</aside></div>`];
}

/* ---------- réglages Ranked ---------- */
function rankedView() {
  const icon = r => svg(r.icon, col(r.team), 18), byId = id => roles.find(r => r.id === id);
  const cell = l => `<td><ul class="rl">${l.map(id => { const r = byId(id); return `<li><a href="#/role/${id}">${icon(r)}${esc(r.name)}</a></li>`; }).join("")}</ul></td>`;
  const lines = l => `<dl class="set">${l.map(([n, v, note]) => `<div><dt>${esc(n)}${note ? `<small>${esc(note)}</small>` : ""}</dt><dd>${esc(v)}</dd></div>`).join("")}</dl>`;
  const camps = TR.map(k => [k, roles.filter(r => r.team === k && rk.roles[r.id])]);
  const items = [["bref", "En bref"], ["compositions", "Les compositions"], ["neutres", "Les Neutres", 1], ["addon", "L’add-on secret", 1], ["partie", "Réglages de la partie"], ...rk.game.map(([t], i) => ["partie-" + i, t, 1]), ["mod", "Réglages du mod"], ["roles", "Réglages des rôles"], ...camps.map(([k]) => ["roles-" + k, TEAMS[k][1], 1])];
  return ["Réglages Ranked", `<header class="head"><h1>Réglages Ranked</h1></header><div class="cols"><div class="list">${tocSmall("ranked", items)}<article class="art">
  <h1>Les mêmes règles pour tous</h1><p class="lead">En Ranked, le mod impose les rôles et les réglages. L’hôte ne choisit que le nombre de Neutres, donc toutes les parties classées se valent.</p>

  ${sec("bref", "En bref")}${cells([[`${MIN_PLAYERS} à ${MAX_PLAYERS}`, "joueurs"], ["2", "Imposteurs"], ["1 à 3", "Neutres, au choix de l’hôte"], ["Polus", "la seule carte"]])}
  <p class="note">Les autres joueurs sont Coéquipiers : 4 ont un pouvoir, et il en reste au moins 1 sans pouvoir.</p>

  ${sec("compositions", "Les compositions")}<p>Le mod tire une de ces ${rk.compositions.length} compositions au hasard, jamais deux fois la même de suite, et y ajoute de 1 à 3 Neutres. Tout le lobby les voit dans le chat avant la partie. Dans le lobby, l’hôte peut en tirer une autre en écrivant /roll.</p>
  <div class="bx"><table class="t comp"><thead><tr><th scope="col">Composition</th>${["impostor", "crewmate"].map(k => `<th scope="col">${TEAMS[k][1]}</th>`).join("")}</tr></thead><tbody>${rk.compositions.map(([n, d, ...camp]) => `<tr><th scope="row">${esc(n)}<small>${esc(d)}</small></th>${camp.map(cell).join("")}</tr>`).join("")}</tbody></table></div>
  ${sec("neutres", "Les Neutres", "h3")}<p>L’hôte choisit leur nombre : 1, 2 ou 3, et 2 au départ. Ils sont tirés au hasard parmi ces ${rk.neutrals.length} rôles, quelle que soit la composition. Quel que soit leur nombre, le Bouffon sort dans une partie sur quatre, et <a class="lk" href="#/role/cupid">Cupidon</a> joue dans une partie sur trois. Chacun des trois autres sort dans 9 % des parties avec 1 Neutre, 42 % avec 2 et 76 % avec 3. Un couple tiré au hasard peut prendre la place de Cupidon. Le chat annonce alors quand même Cupidon.</p><ul class="rl draw">${rk.neutrals.map(id => { const r = byId(id); return `<li><a href="#/role/${id}">${icon(r)}${esc(r.name)}</a></li>`; }).join("")}</ul>
  ${sec("addon", "L’add-on secret", "h3")}<p>Un add-on s’ajoute en secret, tiré au hasard entre ${camps[3][1].map(r => `<a class="lk" href="#/role/${r.id}">${esc(r.name)}</a>`).join(" et ")}. Il n’est pas annoncé dans le chat.</p>

  ${sec("partie", "Réglages de la partie")}${rk.game.map(([t, l], i) => sec("partie-" + i, t, "h3") + lines(l)).join("")}

  ${sec("mod", "Réglages du mod")}${lines(rk.mod)}

  ${sec("roles", "Réglages des rôles")}<p>La valeur entre parenthèses est celle d’une partie amicale, quand elle est différente.</p>
  ${camps.map(([k, l]) => sec("roles-" + k, dot(col(k)) + TEAMS[k][1], "h3") + l.map(r => `<section class="rs"><h4><a href="#/role/${r.id}">${icon(r)}${esc(r.name)}</a></h4><dl class="set">${r.options.map(([n, d], i) => `<div><dt>${esc(n)}</dt><dd>${rk.roles[r.id][i] === d ? "" : `<span class="dim">(${esc(d)})</span> `}${esc(rk.roles[r.id][i])}</dd></div>`).join("")}</dl></section>`).join("")).join("")}
  </article></div><aside class="det lg">${toc("ranked", items)}</aside></div>`];
}

/* ---------- rôles ---------- */
const TR = ["impostor", "crewmate", "neutral", "addon"];
function rolesView() {
  return ["Rôles", `<header class="head"><h1>Rôles</h1>${chips(S.team, [["all", "Tous", "var(--t1)"], ...TR.map(k => [k, TEAMS[k][1], col(k)])])}${search("Chercher un rôle", S.rq)}</header><div class="cols"><div class="list" id="rows"></div><aside class="det lg" id="det" aria-label="Détail du rôle"></aside></div>`];
}
function fillRoles() {
  const q = plain(S.rq.trim()), vis = roles.filter(r => (S.team === "all" || r.team === S.team) && (!q || plain(`${r.name} ${r.id.replace(/-/g, " ")} ${r.desc}`).includes(q)));
  const s = vis.find(r => r.id === S.role) || vis[0];
  $("rows").innerHTML = TR.map(k => { const l = vis.filter(r => r.team === k); return l.length ? `<section><h2 class="gh">${dot(col(k))}${TEAMS[k][1]} <span class="dim">${l.length}</span></h2><ul>${l.map(r => `<li class="role row ${r === s ? "on" : ""}">${svg(r.icon, col(k), 18)}<button type="button" class="hit" data-role="${r.id}">${esc(r.name)}</button><p>${esc(r.desc)}</p>${r.version === 2 ? `<small class="lg">Arrive en <b>V2</b></small>` : ""}<div class="lg">${quick("r", r.id, r.name)}</div></li>`).join("")}</ul></section>` : ""; }).join("") || `<p class="msg">Aucun rôle ne correspond. Essaie un autre mot ou un autre camp.</p>`;
  $("det").innerHTML = s ? `<div class="top">${svg(s.icon, col(s.team), 44)}<h2 class="big">${esc(s.name)}</h2><p>${esc(s.desc)}</p><div class="acts"><a class="btn" href="#/role/${s.id}">Ouvrir la fiche</a>${star("r", s.id, s.name)}</div></div>${props(s)}${s.options ? `<section class="sec"><h2>Réglages par défaut</h2><dl>${s.options.map(([a, b]) => `<div class="kv"><dt>${esc(a)}</dt><dd>${esc(b)}</dd></div>`).join("")}</dl></section>` : ""}` : "";
}
const props = r => `<section class="sec"><h2>Propriétés</h2><dl><div class="kv"><dt>Camp</dt><dd style="color:${col(r.team)}">${TEAMS[r.team][0]}</dd></div><div class="kv"><dt>Version</dt><dd>${r.version === 2 ? "Arrive en V2" : "V1"}</dd></div></dl></section>`;
const modes = m => !m ? "" : `${sec("ecran", "À l’écran")}<dl class="modes">${(m[0] === m[1] ? [["Avec ou sans le mod", m[0]]] : [["Avec le mod", m[0]], ["Sans le mod", m[1]]]).map(([a, b]) => `<div><dt>${a}</dt><dd>${esc(b)}</dd></div>`).join("")}</dl>`;
function roleView(id) {
  const r = roles.find(v => v.id === id);
  if (!r) return ["Rôle introuvable", `<div class="msg"><p>Ce rôle n’existe pas.</p><p class="acts"><a class="btn" href="#/roles">Voir les rôles</a></p></div>`];
  const has = v => r.team === "addon" ? v.add_ons?.some(a => roleKey(a) === roleKey(r.id)) : roleKey(v.role) === roleKey(r.id);
  const top = players.map(p => { const m = p.rows.filter(has); return { p, n: m.length, w: m.filter(v => v.won).length }; }).filter(v => v.w).sort((a, b) => b.w - a.w || a.n - b.n).slice(0, 3);
  const same = roles.filter(v => v.team === r.team), at = same.indexOf(r);
  const near = r.near?.map(n => roles.find(v => v.id === n)).filter(Boolean) ?? [1, 2, 3, 4].map(i => same[(at + i) % same.length]).filter((v, i, l) => v !== r && l.indexOf(v) === i);
  const comps = rk.compositions.filter(([, , ...camp]) => camp.flat().includes(r.id)), imposed = rk.roles[r.id];
  // Sa description cite une valeur Ranked différente de celle d'une partie amicale.
  const fromRanked = imposed?.some((v, i) => v !== r.options[i][1] && /^\d/.test(v) && new RegExp(`(^|[^\\d,])${parseFloat(v.replace(",", ".")).toString().replace(".", ",")}([^\\d,]|$)`).test(r.desc));
  const drawn = rk.neutrals.includes(r.id) ? [rk.neutrals, "de 1 à 3 Neutres, au choix de l’hôte"] : r.team === "addon" && imposed ? [roles.filter(v => v.team === "addon" && rk.roles[v.id]).map(v => v.id), "1 add-on, gardé secret"] : null;
  const list = l => `<ul class="rl">${l.filter(v => v !== r.id).map(v => roles.find(x => x.id === v)).map(v => `<li><a href="#/role/${v.id}">${svg(v.icon, col(v.team), 18)}${esc(v.name)}</a></li>`).join("")}</ul>`, more = `<p class="note"><a class="lk" href="#/ranked">Voir tous les réglages Ranked</a></p>`;
  const items = [...(r.rules ? [["regles", "Règles"]] : []), ...(r.modes ? [["ecran", "À l’écran"]] : []), ...(r.win ? [["gagner", "Pour gagner"]] : []), ...(r.options ? [["reglages", "Réglages"]] : []), ...(comps.length || drawn ? [["ranked", "En Ranked"]] : [])];
  return [r.name, `<header class="head">${crumb("Rôles", "roles", r.name)}<div class="right">${star("r", id, r.name)}</div></header><div class="cols"><div class="list">${items.length > 1 ? tocSmall("role/" + r.id, items) : ""}<article class="art">${svg(r.icon, col(r.team), 56, 2)}<h1>${esc(r.name)}</h1><p class="lead">${esc(r.desc)}</p>${fromRanked ? `<p class="note">Les nombres sont ceux des parties Ranked.</p>` : ""}
  ${r.rules ? `${sec("regles", "Règles")}<ul class="rules">${r.rules.map(s => `<li>${esc(s)}</li>`).join("")}</ul>` : ""}${modes(r.modes)}${r.win ? `${sec("gagner", "Pour gagner")}<p>${esc(r.win)}</p>` : ""}
  ${r.options ? `${sec("reglages", "Réglages")}<div class="bx"><table class="t"><thead><tr><th scope="col">Réglage</th>${imposed ? `<th class="n" scope="col">Ranked</th>` : ""}<th class="n" scope="col">Amicale</th><th class="n" scope="col">Possible</th></tr></thead><tbody>${r.options.map((o, i) => `<tr><th scope="row">${esc(o[0])}</th>${imposed ? `<td class="n"><b>${esc(imposed[i])}</b></td>` : ""}<td class="n">${esc(o[1])}</td><td class="n dim">${esc(o[2])}</td></tr>`).join("")}</tbody></table></div><p class="note">${imposed ? "En Ranked, ces valeurs sont imposées. En amicale, l’hôte les change comme il veut dans le lobby." : "L’hôte règle tout dans le lobby, avant la partie."} Un rôle activé est toujours dans la partie, s’il reste une place dans son camp.</p>` : ""}
  ${comps.length ? `${sec("ranked", "En Ranked")}<p>Ce rôle est dans ${comps.length > 1 ? `${comps.length} compositions` : "une composition"}. De 1 à 3 Neutres tirés au hasard s’y ajoutent, au choix de l’hôte.</p><ul class="cps">${comps.map(([n, , ...camp]) => `<li><h3>${esc(n)}</h3>${list(camp.flat())}</li>`).join("")}</ul>${more}` : ""}${drawn ? `${sec("ranked", "En Ranked")}<p>À chaque partie, le mod tire au hasard ${drawn[1]}, quelle que soit la composition. ${r.id === "jester" ? "Ce rôle sort dans une partie sur quatre. Les autres sont :" : r.id === "cupid" ? "Ce rôle joue dans une partie sur trois. Un couple tiré au hasard peut prendre sa place. Le chat annonce alors quand même Cupidon. Un couple au hasard est présent dans environ une partie sur quatre. Les autres Neutres sont :" : "Ce rôle peut sortir, ou bien :"}</p>${list(drawn[0])}${more}` : ""}</article></div>
  <aside class="det" aria-label="Propriétés du rôle">${items.length > 1 ? `<div class="lg">${toc("role/" + r.id, items)}</div>` : ""}${props(r)}${top.length ? `<section class="sec"><h2>Meilleurs joueurs</h2><ul class="near">${top.map(t => `<li><a href="#/joueur/${t.p.id}">${av(t.p.last_name)}<span style="flex:1">${esc(t.p.last_name)}</span><span class="dim">${t.w} sur ${t.n}</span></a></li>`).join("")}</ul><p class="note" style="margin-top:8px">Victoires sur parties jouées</p></section>` : ""}<section class="sec"><h2>Dans le même genre</h2><ul class="near">${near.map(v => `<li><a href="#/role/${v.id}">${svg(v.icon, col(v.team), 18)}${esc(v.name)}</a></li>`).join("")}</ul></section></aside></div>`];
}

/* ---------- événements ---------- */
const small = matchMedia("(max-width: 820px)");
document.addEventListener("click", e => {
  const b = e.target.closest("button");
  if (!b) return;
  const d = b.dataset;
  if (d.fav) { const same = () => [...document.querySelectorAll(`button[data-fav="${d.fav}"][data-id="${CSS.escape(d.id)}"]`)], i = same().indexOf(b); toggleFav(d.fav, d.id, d.n); same()[i]?.focus({ preventScroll: true }); }
  else if (d.rm) toggleFav(d.rm, d.id, d.n);
  else if (d.player) { if (small.matches) location.hash = `#/joueur/${d.player}`; else { S.sel = d.player; fillLadder(); document.querySelector(`[data-player="${d.player}"]`)?.focus(); } }
  else if (d.role) { if (small.matches) location.hash = `#/role/${d.role}`; else { S.role = d.role; const l = $("rows"), y = l.scrollTop; fillRoles(); l.scrollTop = y; document.querySelector(`[data-role="${CSS.escape(d.role)}"]`)?.focus({ preventScroll: true }); } }
  else if (d.chip) {
    document.querySelectorAll("[data-chip]").forEach(c => c.setAttribute("aria-pressed", c === b));
    S.team = d.chip; fillRoles(); $("rows").scrollTop = 0;
  } else if (d.open) { const r = $(d.open); r.hidden = !r.hidden; b.setAttribute("aria-expanded", !r.hidden); }
  else if ("retry" in d) { error = null; last = null; render(); load(); }
});
document.addEventListener("input", e => { if (e.target.id !== "q") return; if (route().a === "roles") { S.rq = e.target.value; fillRoles(); } else { S.pq = e.target.value; fillLadder(); } });
addEventListener("hashchange", render);
// Le défilement ne remonte pas dans la page : il faut l’écouter à la descente.
document.addEventListener("scroll", () => spy(), { capture: true, passive: true });
addEventListener("storage", e => { if (e.key === FK) { readFavs(); render(); } });
readFavs();
render();
load();
setInterval(check, EVERY);
document.addEventListener("visibilitychange", check);
