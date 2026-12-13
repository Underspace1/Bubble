'use strict';
// Bulle — web app locale. Parle au serveur de l'exe (API + flux temps réel).

// ---------------------------------------------------------------- jeton & API
const params = new URLSearchParams(location.search);
if (params.get('jeton')) { sessionStorage.setItem('jeton', params.get('jeton')); history.replaceState(null, '', '/' + location.hash); }
const JETON = sessionStorage.getItem('jeton') || '';
// ?apercu : captures d'écran (README) — pas de guide, pas d'animations
if (params.has('apercu')) { localStorage.setItem('bienvenue', '1'); document.documentElement.classList.add('apercu'); }

async function api(chemin, methode, corps) {
  const r = await fetch('/api/' + chemin, {
    method: methode || 'GET',
    headers: { 'X-Jeton': JETON, 'Content-Type': 'application/json' },
    body: corps === undefined ? undefined : JSON.stringify(corps)
  });
  if (!r.ok) {
    let msg = 'API ' + chemin + ' : ' + r.status;
    try { const j = await r.json(); if (j.erreur) msg = j.erreur; } catch (e) { }
    throw new Error(msg);
  }
  return r.json();
}
const action = (nom, corps) => api('action/' + nom, 'POST', corps || {});

// ---------------------------------------------------------------- état
const S = {
  pets: [], entrees: [], parCle: {}, raretes: [], maj: null,
  etat: null, trade: null, route: 'values',
  f: { q: '', rar: '', shiny: false, mythic: false, xl: false, tri: 'value', avecValue: true },
  inv: { q: '', tri: 'value' }
};
const ORDRE = ['normal', 'shiny', 'mythic', 'shinymythic', 'xl', 'shinyxl', 'mythicxl', 'shinymythicxl'];
const NOMVAR = { normal: 'Normal', shiny: 'Shiny', mythic: 'Mythic', shinymythic: 'Shiny Mythic', xl: 'XL', shinyxl: 'Shiny XL', mythicxl: 'Mythic XL', shinymythicxl: 'Shiny Mythic XL' };
const ORDRE_RAR = ['Secret', 'Infinity', 'Celestial', 'Void', 'Super Legendary', 'Legendary', 'Epic', 'Unique', 'Rare', 'Common'];
const base = v => (v || 'normal').replace(/xl$/, '') || 'normal';

// ---------------------------------------------------------------- icônes (trait fin)
// Icônes : Phosphor Icons (licence MIT, phosphoricons.com) — poids « Light », « Fill » pour les états pleins.
const IC = {
  search: 'e30c', gem: 'e1ec', box: 'e390', calc: 'e538', clock: 'e1a0', layers: 'e466', star: 'e46a', sparkle: 'e6a2',
  flame: 'e624', expand: 'e0a6', plus: 'e3d4', minus: 'e32a', x: 'e4f6', trash: 'e4a6', arrow: 'e06c', up: 'e13c', down: 'e136',
  dash: 'e32a', refresh: 'e094', download: 'e20c', target: 'e1d6', scan: 'ebb6', check: 'e182', ext: 'e5de', save: 'e248',
  swap: 'e0a0', pause: 'e39e', play: 'e3d0', info: 'e2ce', chevron: 'e136', cpu: 'e610', key: 'e2d8', alert: 'e4e0', db: 'e1de',
  sliders: 'e434', home: 'e2c2', trend: 'e156', hausse: 'e4ae', baisse: 'e4ac', user: 'e4c4', bell: 'e0ce', shield: 'e40c',
  share: 'e408', balance: 'e750', eye: 'e220', upload: 'e4c0', palette: 'e6c8'
};
const ic = (n, cls) => `<i class="i ${cls || ''}" aria-hidden="true">&#x${IC[n] || IC.info};</i>`;
document.querySelectorAll('[data-ic]').forEach(e => e.outerHTML = ic(e.dataset.ic));

// ---------------------------------------------------------------- outils
const $ = (s, r) => (r || document).querySelector(s);
const $$ = (s, r) => [...(r || document).querySelectorAll(s)];
const esc = s => String(s == null ? '' : s).replace(/[&<>"']/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));
const fr = (x, d) => x.toLocaleString('fr-FR', { maximumFractionDigits: d, minimumFractionDigits: 0 });
function court(v) {
  v = v || 0; const a = Math.abs(v); let s;
  if (a >= 1e9) s = fr(a / 1e9, a >= 1e11 ? 0 : a >= 1e10 ? 1 : 2) + 'B';
  else if (a >= 1e6) s = fr(a / 1e6, a >= 1e8 ? 0 : a >= 1e7 ? 1 : 2) + 'M';
  else if (a >= 1e3) s = fr(a / 1e3, a >= 1e5 ? 0 : a >= 1e4 ? 1 : 2) + 'K';
  else s = fr(a, 0);
  return (v < 0 ? '−' : '') + s;
}
const signe = v => (v > 0 ? '+' : '') + court(v);
const pct = v => (v > 0 ? '+' : v < 0 ? '−' : '') + fr(Math.abs(v), 1) + ' %';
const long = v => Math.round(v || 0).toLocaleString('fr-FR');
const dateFr = s => { const d = new Date(s); return d.toLocaleDateString('fr-FR', { day: '2-digit', month: 'short' }) + ' · ' + d.toLocaleTimeString('fr-FR', { hour: '2-digit', minute: '2-digit' }); };
function depuis(s) {
  const m = (Date.now() - new Date(s)) / 60000;
  if (m < 1) return "à l'instant"; if (m < 60) return 'il y a ' + Math.round(m) + ' min';
  if (m < 1440) return 'il y a ' + Math.round(m / 60) + ' h'; return 'il y a ' + Math.round(m / 1440) + ' j';
}
// ---- Demande (note bgsi.io de 0 à 5)
const coulDem = d => d >= 4 ? '#54cc72' : d >= 3 ? '#a6d86a' : d >= 2.5 ? '#f4e17c' : d >= 1.5 ? '#ffca73' : d > 0 ? '#f27882' : '#6e6e76';
const libDem = d => d >= 4.5 ? 'Très forte' : d >= 3.5 ? 'Forte' : d >= 2.5 ? 'Bonne' : d >= 1.5 ? 'Correcte' : d > 0 ? 'Faible' : 'Inconnue';
const tauxDem = d => Math.round(Math.max(0, Math.min(5, d || 0)) / 5 * 100);
// Compacte : étoile + note
const demHTML = d => `<span class="dem" style="color:${coulDem(d)}" title="Demande ${d > 0 ? fr(d, 1) + '/5 · ' + libDem(d) : 'inconnue'}">${ic('star', 'plein')}${d > 0 ? fr(d, 1) : '–'}</span>`;
// Jauge à 5 segments (remplissage partiel pour les demi-points)
function jaugeDem(d, taille) {
  const c = coulDem(d);
  let s = '';
  for (let i = 0; i < 5; i++) {
    const r = Math.max(0, Math.min(1, (d || 0) - i));
    s += `<i><b style="width:${r * 100}%;background:${c}"></b></i>`;
  }
  return `<span class="jauge-dem ${taille || ''}" title="Demande ${d > 0 ? fr(d, 1) + '/5' : 'inconnue'}">${s}</span>`;
}
// Bloc complet : libellé + note + taux + jauge
const demBloc = (d, titre) => `<div class="dem-bloc"><div class="dem-haut"><b style="color:${coulDem(d)}">${titre ? `<small>${titre}</small>` : ''}${libDem(d)}</b><span>${d > 0 ? fr(d, 1) + '/5 · ' + tauxDem(d) + ' %' : '—'}</span></div>${jaugeDem(d, 'large')}</div>`;
const icone = a => a && a !== '0' ? '/icones/' + a + '.png' : '';
const PH = 'data:image/svg+xml,' + encodeURIComponent('<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 10 10"><rect width="10" height="10" fill="#1c1c1f"/><text x="5" y="6.6" font-size="5" text-anchor="middle" fill="#55555c" font-family="Segoe UI">?</text></svg>');
window.ph = img => { img.onerror = null; img.src = PH; };
const img = (a, cls) => `<img ${cls ? `class="${cls}"` : ''} loading="lazy" src="${icone(a) || PH}" onerror="ph(this)" alt="">`;
function verdictDe(donne, recoit) {
  const seuil = S.etat ? S.etat.reglages.seuil_equitable : 5;
  if (donne <= 0 && recoit <= 0) return 0;
  const p = donne > 0 ? (recoit - donne) / donne * 100 : 100;
  return p > seuil ? 1 : p < -seuil ? -1 : 0;
}
const coulV = v => v > 0 ? 'var(--green)' : v < 0 ? 'var(--red)' : 'var(--amber)';
const texteV = v => v > 0 ? 'Gagnant' : v < 0 ? 'Perdant' : 'Équitable';

// Chiffre animé : défile de la valeur affichée vers la nouvelle.
function animer(el, cible, fmt) {
  if (!el) return;
  fmt = fmt || court;
  const de = parseFloat(el.dataset.v || '0'), t0 = performance.now(), duree = 650;
  el.dataset.v = cible;
  cancelAnimationFrame(el._raf);
  if (document.hidden) { el.textContent = fmt(cible); return; } // fenêtre en arrière-plan : pas d'animation
  const pas = t => {
    const k = Math.min(1, (t - t0) / duree), e = 1 - Math.pow(1 - k, 3);
    el.textContent = fmt(de + (cible - de) * e);
    if (k < 1) el._raf = requestAnimationFrame(pas);
  };
  el._raf = requestAnimationFrame(pas);
}

// Notification ; avec « annuler », un bouton permet de revenir en arrière pendant 5 s.
function toast(texte, icone_, annuler) {
  const zone = $('#toasts');
  while (zone.children.length >= 3) zone.firstChild.remove();
  const t = document.createElement('div');
  t.className = 'toast';
  t.innerHTML = ic(icone_ || 'check') + '<span>' + esc(texte) + '</span>' + (annuler ? '<button class="annuler">Annuler</button>' : '');
  zone.appendChild(t);
  const fin = () => { t.classList.add('sort'); setTimeout(() => t.remove(), 260); };
  const minuteur = setTimeout(fin, annuler ? 5000 : 2400);
  if (annuler) t.querySelector('.annuler').onclick = () => { clearTimeout(minuteur); annuler(); fin(); };
}

// ---------------------------------------------------------------- catalogue
function chargerCatalogue(c) {
  S.pets = c.pets || []; S.maj = c.maj; S.entrees = []; S.parCle = {};
  for (const p of S.pets) for (const k of ORDRE) {
    const v = p.v[k]; if (!v) continue;
    const [val, est, dem, tend, asset] = v;
    const e = { p, nom: p.n, var: k, val: val > 0 ? val : est, est: !(val > 0) && est > 0, dem, tend, asset, rar: p.r,
      txt: (p.n + ' ' + NOMVAR[k] + ' ' + p.r).toLowerCase() };
    S.entrees.push(e); S.parCle[p.n + '|' + k] = e;
  }
  const r = new Set(c.raretes || []);
  S.raretes = ORDRE_RAR.filter(x => r.has(x)).concat([...r].filter(x => !ORDRE_RAR.includes(x)));
  fondFlou();
}
const trouver = (nom, v) => S.parCle[nom + '|' + (v || 'normal')];
const assetDe = (nom, v) => { const e = trouver(nom, v) || trouver(nom, base(v)); return e ? e.asset : ''; };
const valeurDe = (nom, v) => { const e = trouver(nom, v); return e ? e.val : 0; };

function fondFlou() {
  const top = S.entrees.filter(e => e.var === 'normal' && e.asset && e.val > 0).sort((a, b) => b.val - a.val).slice(0, 9);
  $('#fond').innerHTML = top.map((e, i) => `<img src="${icone(e.asset)}" onerror="this.remove()" style="left:${(i * 11.5 - 4) % 100}%;top:${(i % 3) * 120 - 60}px">`).join('');
}

// Rechercher dans le catalogue (mots ; « shiny », « mythic », « xl » ciblent la variante exacte)
function chercher(q, opts) {
  opts = opts || {};
  const mots = q.toLowerCase().split(/\s+/).filter(Boolean);
  const sh = mots.includes('shiny') || opts.shiny, my = mots.includes('mythic') || opts.mythic, xl = mots.includes('xl') || opts.xl;
  const autres = mots.filter(m => !['shiny', 'mythic', 'xl', 'normal'].includes(m));
  const cible = sh || my || xl ? (sh ? 'shiny' : '') + (my ? 'mythic' : '') + (xl ? 'xl' : '') : null;
  let l = S.entrees.filter(e => {
    if (opts.avecValue !== false && !(e.val > 0)) return false;
    if (opts.officielles && e.est) return false;
    if (opts.var && (opts.var === 'xl' ? !e.var.endsWith('xl') : e.var !== opts.var)) return false;
    if (opts.demMin && !(e.dem >= opts.demMin)) return false;
    if (cible && e.var !== (cible === 'xl' ? 'xl' : cible)) return false;
    if (opts.rar && e.rar !== opts.rar) return false;
    return autres.every(m => e.txt.includes(m));
  });
  const premier = autres[0] || '';
  const tri = opts.tri || 'value';
  l.sort((a, b) => {
    if (premier) { const pa = a.nom.toLowerCase().startsWith(premier) ? 0 : 1, pb = b.nom.toLowerCase().startsWith(premier) ? 0 : 1; if (pa !== pb) return pa - pb; }
    if (tri === 'asc') return a.val - b.val;
    if (tri === 'dem') return b.dem - a.dem || b.val - a.val;
    if (tri === 'nom') return a.nom.localeCompare(b.nom) || ORDRE.indexOf(a.var) - ORDRE.indexOf(b.var);
    return b.val - a.val;
  });
  return l;
}

const flecheTend = t => t ? `<span class="tend tend-${t}" title="${t > 0 ? 'En hausse' : 'En baisse'}">${ic(t > 0 ? 'hausse' : 'baisse')}</span>` : '';

function carte(e, i, extra) {
  return `<div class="carte" data-k="${esc(e.nom + '|' + e.var)}" style="animation-delay:${Math.min(i || 0, 40) * 14}ms">
    <div class="img">${img(e.asset)}${extra || ''}<button class="fav ${estFavori(e.nom, e.var) ? 'on' : ''}" data-fav="${esc(cleFav(e.nom, e.var))}" title="Favori : être prévenu si la value change">${ic('star')}</button></div>
    <div class="nom" title="${esc(e.nom)}">${esc(e.nom)}</div>
    <div class="sousnom"><span class="v-${base(e.var)}">${NOMVAR[e.var]}</span><span>${esc(e.rar)}</span></div>
    <div class="bas"><span class="val ${e.est ? 'est' : ''}">${e.est ? '≈ ' : ''}${court(e.val)}</span>${flecheTend(e.tend)}</div>
    <div class="ligne-dem">${jaugeDem(e.dem)}<span style="color:${coulDem(e.dem)}">${e.dem > 0 ? fr(e.dem, 1) : '–'}</span></div></div>`;
}

// Sélecteur maison (liste déroulante)
function select(el, libelle, options, valeur, change) {
  const lib = () => (options.find(o => o[0] === valeur) || options[0])[1];
  el.className = 'select';
  el.innerHTML = `<button class="bouton">${libelle ? `<span class="l">${libelle}</span>` : ''}<b>${esc(lib())}</b>${ic('chevron')}</button>`;
  el.firstChild.onclick = ev => {
    ev.stopPropagation();
    fermerMenus();
    const m = document.createElement('div');
    m.className = 'menu';
    m.innerHTML = options.map(o => `<button data-v="${esc(o[0])}" class="${o[0] === valeur ? 'on' : ''}">${esc(o[1])}</button>`).join('');
    m.onclick = e2 => {
      const b = e2.target.closest('button'); if (!b) return;
      valeur = b.dataset.v; el.querySelector('b').textContent = lib(); fermerMenus(); change(valeur);
    };
    el.appendChild(m);
  };
}
// Champ d'ajout rapide : suggestions au fil de la frappe, ↑ ↓ pour choisir, Entrée pour ajouter.
function ajoutRapide(input, surAjout) {
  const champ = input.closest('.champ');
  champ.style.position = 'relative';
  let res = [], sel = 0, menu = null;
  const fermer = () => { if (menu) { menu.remove(); menu = null; } };
  const ouvrir = () => {
    fermer();
    const q = input.value.trim();
    if (!q) return;
    res = chercher(q, {}).slice(0, 7);
    sel = 0;
    menu = document.createElement('div');
    menu.className = 'menu suggestions';
    menu.innerHTML = res.length ? res.map((e, i) => `<button data-i="${i}" class="${i === 0 ? 'on' : ''}">${img(e.asset)}<span class="sg-nom">${esc(e.nom)}<small class="v-${base(e.var)}">${NOMVAR[e.var]}</small></span><b>${court(e.val)}</b></button>`).join('')
      : '<div class="sg-vide">Aucun pet</div>';
    menu.onmousedown = ev => { const b = ev.target.closest('button'); if (!b) return; ev.preventDefault(); choisir_(+b.dataset.i); };
    champ.appendChild(menu);
  };
  const choisir_ = i => {
    const e = res[i]; if (!e) return;
    surAjout(e);
    toast((e.var !== 'normal' ? NOMVAR[e.var] + ' ' : '') + e.nom + ' ajouté', 'plus');
    input.value = ''; fermer();
  };
  input.addEventListener('input', ouvrir);
  input.addEventListener('blur', () => setTimeout(fermer, 120));
  input.addEventListener('keydown', ev => {
    if (!menu) return;
    if (ev.key === 'ArrowDown' || ev.key === 'ArrowUp') {
      ev.preventDefault();
      sel = (sel + (ev.key === 'ArrowDown' ? 1 : -1) + res.length) % Math.max(1, res.length);
      $$('button', menu).forEach((b, i) => b.classList.toggle('on', i === sel));
    }
    if (ev.key === 'Enter') { ev.preventDefault(); choisir_(sel); }
    if (ev.key === 'Escape') { fermer(); ev.stopPropagation(); }
  });
}

const fermerMenus = () => $$('.menu:not(.suggestions)').forEach(m => m.remove());
document.addEventListener('click', fermerMenus);

// ---------------------------------------------------------------- modales
function modale(titre, corps, pied, large) {
  const v = document.createElement('div');
  v.className = 'voile';
  v.innerHTML = `<div class="modale" style="${large ? 'width:min(980px,100%)' : ''}"><div class="tete"><h2>${titre}</h2><button class="bouton carre petit" data-fermer>${ic('x')}</button></div>
    <div class="corps">${corps}</div>${pied ? `<div class="pied">${pied}</div>` : ''}</div>`;
  const fermer = () => { if (v.classList.contains('sort')) return; v.classList.add('sort'); setTimeout(() => v.remove(), 200); document.removeEventListener('keydown', echap); };
  const echap = e => { if (e.key === 'Escape') fermer(); };
  v.addEventListener('mousedown', e => { if (e.target === v) fermer(); });
  v.querySelector('[data-fermer]').onclick = fermer;
  document.addEventListener('keydown', echap);
  $('#modales').appendChild(v);
  v.fermer = fermer;
  return v;
}

// Fiche détaillée d'un pet
function fiche(nom, variante) {
  const p = S.pets.find(x => x.n === nom); if (!p) return;
  let v = variante || 'normal';
  const vars = ORDRE.filter(k => p.v[k]);
  const m = modale(esc(p.n), '<div id="fc"></div>', `<button class="bouton" data-a="fav" style="margin-right:auto">${ic('star')}<span>Favori</span></button><button class="bouton" data-a="web">${ic('ext')}Voir sur bgsi.io</button>
    <button class="bouton" data-a="donne">${ic('calc')}Je donne</button><button class="bouton" data-a="recoit">${ic('calc')}Je reçois</button>
    <button class="bouton primaire" data-a="inv">${ic('plus')}Ajouter à l'inventaire</button>`);
  const rendre = () => {
    const e = trouver(nom, v);
    $('#fc', m).innerHTML = `<div class="fiche"><div class="grande">${img(e.asset)}</div><div>
      <h3>${esc(p.n)}</h3><div style="color:var(--muted)">${esc(p.r)}${p.l ? ' · limité' : ''}${p.t.length ? ' · ' + esc(p.t.join(', ')) : ''}</div>
      <div class="chiffres"><div><span>Value · ${NOMVAR[v]}</span><b class="${e.est ? 'est' : ''}">${e.val > 0 ? (e.est ? '≈ ' : '') + court(e.val) : '—'}</b>
        <small>${e.val > 0 ? long(e.val) + (e.est ? ' · estimation' : '') : 'pas de value'}</small></div>
      <div><span>Demande</span>${demBloc(e.dem)}</div>
      <div><span>Tendance</span><b class="tend-${e.tend}">${e.tend > 0 ? 'En hausse' : e.tend < 0 ? 'En baisse' : 'Stable'}</b></div></div></div></div>
      <table class="tableau"><thead><tr><th>Variante</th><th>Value</th><th>Demande</th><th></th></tr></thead><tbody>
      ${vars.filter(k => { const x = trouver(nom, k); return k === v || x.val > 0 || x.dem > 0; }).map(k => { const x = trouver(nom, k); return `<tr data-v="${k}" class="${k === v ? 'on' : ''}"><td><span class="v-${base(k)}">${NOMVAR[k]}</span></td>
        <td class="${x.est ? 'est' : ''}">${x.val > 0 ? (x.est ? '≈ ' : '') + court(x.val) : '—'}</td>
        <td><div class="dem-cellule">${jaugeDem(x.dem)}<span style="color:${coulDem(x.dem)}">${x.dem > 0 ? fr(x.dem, 1) + '/5' : '—'}</span><em>${libDem(x.dem)}</em></div></td>
        <td>${flecheTend(x.tend)}</td></tr>`; }).join('')}</tbody></table>`;
    $$('[data-v]', m).forEach(b => b.onclick = () => { v = b.dataset.v; rendre(); });
    const fb = m.querySelector('[data-a="fav"]');
    fb.classList.toggle('actif', estFavori(nom, v));
    fb.querySelector('span').textContent = estFavori(nom, v) ? 'Suivi' : 'Suivre';
  };
  rendre();
  m.querySelector('.pied').onclick = e => {
    const b = e.target.closest('[data-a]'); if (!b) return;
    const a = b.dataset.a;
    if (a === 'fav') { basculerFavori(nom, v); rendre(); }
    if (a === 'web') action('bgsi', { chemin: 'pet/' + p.n.toLowerCase().replace(/[^a-z0-9]+/g, '-').replace(/^-|-$/g, '') + '/' + v });
    if (a === 'inv') { ajouterLigne(S.etat.inventaire, nom, v, 1); sauverInventaire(); toast(NOMVAR[v] + ' ' + nom + ' ajouté à l\'inventaire'); }
    if (a === 'donne' || a === 'recoit') { ajouterLigne(S.etat.calc[a], nom, v, 1); sauverCalc(); toast(nom + (a === 'donne' ? ' → je donne' : ' → je reçois')); }
  };
}

// Sélecteur de pets : on clique autant de pets qu'on veut (comme sur le site), puis « Terminé ».
function choisir(titre, surChoix, opts) {
  opts = opts || {};
  let f = { q: opts.q || '', shiny: false, mythic: false, xl: false }, q = 1;
  const m = modale(titre, `<div class="picker">
    ${opts.entete || ''}
    <div class="barre"><label class="champ">${ic('search')}<input id="pq" placeholder="Rechercher un pet…" value="${esc(f.q)}" autocomplete="off"></label>
    <button class="bouton" data-t="shiny">${ic('sparkle')}Shiny</button><button class="bouton" data-t="mythic">${ic('flame')}Mythic</button><button class="bouton" data-t="xl">${ic('expand')}XL</button></div>
    <div class="grille" id="pg"></div></div>`,
    `${opts.vide ? `<button class="bouton" data-a="vide" style="margin-right:auto">Case vide / ignorer</button>` : ''}
     <span style="color:var(--muted);font-size:12.5px">Quantité</span><button class="bouton carre petit" data-a="m">${ic('minus')}</button><b id="pqte" style="min-width:20px;text-align:center">1</b><button class="bouton carre petit" data-a="p">${ic('plus')}</button>
     <button class="bouton ${opts.unique ? '' : 'primaire'}" data-a="ok">${opts.unique ? 'Annuler' : 'Terminé'}</button>`, true);
  const grille = $('#pg', m);
  const rendre = () => {
    let l = f.q || f.shiny || f.mythic || f.xl ? chercher(f.q, { shiny: f.shiny, mythic: f.mythic, xl: f.xl }) : [];
    if (!l.length && !f.q && opts.suggestions && opts.suggestions.length) l = opts.suggestions.map(s => trouver(s.nom, s.variante)).filter(Boolean);
    if (!f.q && !f.shiny && !f.mythic && !f.xl && !(opts.suggestions && opts.suggestions.length)) l = chercher('', {});
    grille.innerHTML = l.slice(0, 90).map((e, i) => carte(e, i)).join('') || '<div class="vide" style="grid-column:1/-1">Aucun pet ne correspond.</div>';
  };
  $('#pq', m).oninput = e => { f.q = e.target.value; rendre(); };
  $$('[data-t]', m).forEach(b => b.onclick = () => { f[b.dataset.t] = !f[b.dataset.t]; b.classList.toggle('actif', f[b.dataset.t]); rendre(); });
  grille.onclick = e => {
    const c = e.target.closest('.carte'); if (!c) return;
    const [nom, v] = c.dataset.k.split('|');
    surChoix(trouver(nom, v), q);
    if (opts.unique) { m.fermer(); return; }
    c.classList.remove('ajoute'); void c.offsetWidth; c.classList.add('ajoute');
    toast((q > 1 ? q + '× ' : '') + (v !== 'normal' ? NOMVAR[v] + ' ' : '') + nom + ' ajouté', 'plus');
  };
  m.querySelector('.pied').onclick = e => {
    const b = e.target.closest('[data-a]'); if (!b) return;
    if (b.dataset.a === 'm') q = Math.max(1, q - 1);
    if (b.dataset.a === 'p') q = Math.min(999, q + 1);
    $('#pqte', m).textContent = q;
    if (b.dataset.a === 'ok') m.fermer();
    if (b.dataset.a === 'vide') { surChoix(null, 0); m.fermer(); }
  };
  rendre();
  setTimeout(() => $('#pq', m).focus(), 50);
  return m;
}

// ---------------------------------------------------------------- données utilisateur
function ajouterLigne(l, nom, variante, q) {
  const x = l.find(y => y.nom === nom && y.variante === variante);
  if (x) x.quantite += q; else l.push({ nom, variante, quantite: q });
}
const sauverInventaire = () => api('inventaire', 'PUT', S.etat.inventaire).then(majPage);
const sauverHistorique = () => api('historique', 'PUT', S.etat.historique).then(majPage);
const sauverCalc = () => api('calc', 'PUT', S.etat.calc).then(majPage);
const totalLignes = l => l.reduce((s, x) => s + valeurDe(x.nom, x.variante) * x.quantite, 0);

function tuileLigne(x, i, cote) {
  const e = trouver(x.nom, x.variante) || { nom: x.nom, var: x.variante, val: 0, dem: 0, tend: 0, asset: assetDe(x.nom, x.variante) };
  const val = e.val * x.quantite;
  return `<div class="carte" data-i="${i}" data-c="${cote || ''}" style="animation-delay:${Math.min(i, 30) * 14}ms">
    <div class="img">${img(e.asset)}${x.quantite > 1 ? `<span class="badge qte">×${x.quantite}</span>` : ''}</div>
    <div class="actions"><button data-a="p" title="+1">${ic('plus')}</button><button data-a="m" title="−1">${ic('minus')}</button><button data-a="x" class="x" title="Retirer">${ic('x')}</button></div>
    <div class="nom" title="${esc(x.nom)}">${esc(x.nom)}</div>
    <div class="sousnom"><span class="v-${base(x.variante)}">${NOMVAR[x.variante]}</span></div>
    <div class="bas"><span class="val">${val > 0 ? court(val) : '?'}</span>${flecheTend(e.tend)}</div>
    <div class="ligne-dem">${jaugeDem(e.dem)}<span style="color:${coulDem(e.dem)}">${e.dem > 0 ? fr(e.dem, 1) : '–'}</span></div></div>`;
}

// clic sur les boutons +, −, × d'une tuile
function gererTuiles(conteneur, liste, sauver) {
  conteneur.onclick = e => {
    const b = e.target.closest('[data-a]'), c = e.target.closest('.carte'); if (!c) return;
    const l = typeof liste === 'function' ? liste(c.dataset.c) : liste;
    const x = l[+c.dataset.i]; if (!x) return;
    if (!b) { fiche(x.nom, x.variante); return; }
    if (b.dataset.a === 'p') x.quantite++;
    if (b.dataset.a === 'm') x.quantite--;
    if (b.dataset.a === 'x' || x.quantite <= 0) {
      const i = +c.dataset.i, copie = { ...x, quantite: Math.max(1, b.dataset.a === 'x' ? x.quantite : 1) };
      l.splice(i, 1);
      toast(x.nom + ' retiré', 'trash', () => { l.splice(i, 0, copie); sauver(); });
    }
    sauver();
  };
}

// ---------------------------------------------------------------- pages
const PAGES = {
  accueil: { titre: 'Accueil', ic: 'home', rendre: el => pageAccueil(el) },
  values: { titre: 'Values', ic: 'gem', rendre: pageValues },
  marche: { titre: 'Marché', ic: 'trend', rendre: el => pageMarche(el) },
  inventaire: { titre: 'Inventaire', ic: 'box', rendre: pageInventaire },
  calculateur: { titre: 'Calculateur', ic: 'calc', rendre: pageCalc },
  historique: { titre: 'Historique', ic: 'clock', rendre: pageHisto },
  overlay: { titre: 'Overlay', ic: 'layers', rendre: el => pageOverlay(el) },
  parametres: { titre: 'Paramètres', ic: 'sliders', rendre: (el, sous) => pageParametres(el, sous), cache: true }
};
$('#liens').innerHTML = Object.keys(PAGES).filter(k => !PAGES[k].cache).map(k => `<a href="#${k}" data-r="${k}">${ic(PAGES[k].ic)}<span>${PAGES[k].titre}</span></a>`).join('');
let majPageCourante = null;
function majPage() { if (majPageCourante) majPageCourante(); }

function afficher() {
  let h = decodeURIComponent(location.hash.slice(1));
  if (h.startsWith('corriger=')) { const id = h.slice(9); history.replaceState(null, '', '#overlay'); h = 'overlay'; setTimeout(() => corriger(id), 300); }
  // « parametres/compte », « values?chercher »
  const m = h.match(/^([a-z]+)(?:\/([a-z]+))?(?:\?(\w+))?$/) || [];
  const route = PAGES[m[1]] ? m[1] : 'accueil';
  if (S.route !== route || S.premiere === undefined) { if (S.premiere !== undefined) baver(); S.premiere = false; }
  S.route = route;
  deplacerGoutte(route);
  $$('#liens a').forEach(a => a.classList.toggle('actif', a.dataset.r === route));
  $('#btnParam').classList.toggle('actif', route === 'parametres');
  const el = $('#page');
  el.onclick = null;
  el.classList.remove('entre'); void el.offsetWidth; el.classList.add('entre');
  majPageCourante = null;
  window.scrollTo(0, 0);
  PAGES[route].rendre(el, m[2]);
  if (m[3] === 'chercher') setTimeout(() => { const c = $('#page .champ input'); if (c) c.focus(); }, 80);
}
window.addEventListener('hashchange', afficher);

// ---------------------------------------------------------------- transitions baveuses
const calme = () => matchMedia('(prefers-reduced-motion: reduce)').matches;
let baveEnCours = 0;
// Des gouttes de gum coulent sous la barre de navigation puis remontent (fusionnées par le filtre #goo).
function baver(instantFige) { // instantFige (0..1) : dessine une seule image, pour les vérifications
  if (calme()) return;
  const W = window.innerWidth, g = $('#baveG'), svg = $('#bave');
  svg.setAttribute('viewBox', `0 0 ${W} 240`);
  const n = Math.max(5, Math.round(W / 190)), gouttes = [];
  let html = `<rect x="-20" y="-30" width="${W + 40}" height="30"/>`;
  for (let i = 0; i < n; i++) {
    const x = (i + 0.2 + Math.random() * 0.6) * W / n, r = 8 + Math.random() * 8;
    const long = 22 + Math.random() * (i % 3 === 0 ? 110 : 46), retard = Math.random() * 0.12;
    gouttes.push({ r, long, retard, x });
    // goutte + filet qui la relie à la barre (le filtre les fait fusionner)
    html += `<circle cx="${x.toFixed(1)}" cy="-30" r="${r.toFixed(1)}"/><rect class="filet" x="${(x - r * 0.34).toFixed(1)}" y="-30" width="${(r * 0.68).toFixed(1)}" height="0" rx="${(r * 0.34).toFixed(1)}"/>`;
  }
  g.innerHTML = html;
  const rect = g.firstChild, cercles = [...g.querySelectorAll('circle')], filets = [...g.querySelectorAll('.filet')];
  const jeton = ++baveEnCours, t0 = performance.now(), duree = 820;
  const pas = now => {
    if (jeton !== baveEnCours) return;
    const t = instantFige !== undefined ? instantFige : Math.min(1, (now - t0) / duree);
    rect.setAttribute('height', String(30 + 10 * Math.sin(Math.PI * Math.min(1, t * 1.6))));
    gouttes.forEach((d, i) => {
      // descente (0 → 0,45) avec étirement, puis remontée accélérée
      const u = Math.max(0, Math.min(1, (t - d.retard) / (1 - d.retard)));
      const desc = u < 0.45 ? 1 - Math.pow(1 - u / 0.45, 3) : 1 - Math.pow((u - 0.45) / 0.55, 2);
      const y = -d.r + desc * (d.long + d.r);
      cercles[i].setAttribute('cy', y.toFixed(1));
      cercles[i].setAttribute('r', (d.r * (0.75 + 0.25 * desc)).toFixed(1));
      // le filet s'amincit quand la goutte s'étire, comme de la gum
      const ep = d.r * (1.15 - 0.4 * desc);
      filets[i].setAttribute('x', (d.x - ep / 2).toFixed(1));
      filets[i].setAttribute('width', ep.toFixed(1));
      filets[i].setAttribute('height', Math.max(0, y + 30).toFixed(1));
    });
    if (instantFige !== undefined) return;
    if (t < 1) requestAnimationFrame(pas); else g.innerHTML = '';
  };
  if (instantFige !== undefined) pas(performance.now()); else requestAnimationFrame(pas);
}

// Trait sous l'onglet actif : il s'étire comme de la gum vers le nouvel onglet, puis se rétracte.
function deplacerGoutte(route) {
  const nav = $('#liens'), a = nav.querySelector(`a[data-r="${route}"]`);
  let gt = nav.querySelector('.goutte-nav');
  if (!gt) { gt = document.createElement('span'); gt.className = 'goutte-nav'; gt.innerHTML = '<i></i>'; nav.appendChild(gt); }
  if (!a) { gt.style.opacity = '0'; return; }
  const x = a.offsetLeft + 12, w = a.offsetWidth - 24;
  const x0 = parseFloat(gt.dataset.x || x), w0 = parseFloat(gt.dataset.w || w);
  gt.dataset.x = x; gt.dataset.w = w; gt.style.opacity = '1';
  if (calme() || !gt.dataset.pret) { gt.style.left = x + 'px'; gt.style.width = w + 'px'; gt.dataset.pret = '1'; return; }
  const g_ = Math.min(x0, x), d_ = Math.max(x0 + w0, x + w);
  gt.animate([
    { left: x0 + 'px', width: w0 + 'px', height: '3px' },
    { left: g_ + 'px', width: (d_ - g_) + 'px', height: '2px', offset: 0.45 },
    { left: x + 'px', width: w + 'px', height: '4px', offset: 0.8 },
    { left: x + 'px', width: w + 'px', height: '3px' }
  ], { duration: 520, easing: 'cubic-bezier(.3,.7,.4,1)' });
  gt.style.left = x + 'px'; gt.style.width = w + 'px';
  gt.classList.remove('tombe'); void gt.offsetWidth; gt.classList.add('tombe');
}
window.addEventListener('resize', () => { const gt = $('#liens .goutte-nav'); if (gt) { delete gt.dataset.pret; deplacerGoutte(S.route); } });

// Petit écrasement élastique au clic sur les boutons, cartes et tuiles
document.addEventListener('pointerdown', e => {
  if (calme()) return;
  const el = e.target.closest('.bouton, .carte, .plus-tuile, .btn-overlay, .btn-rond, .proposition, .segment button');
  if (!el) return;
  el.classList.remove('gel'); void el.offsetWidth; el.classList.add('gel');
  el.addEventListener('animationend', () => el.classList.remove('gel'), { once: true });
});

// ---------- Values
function pageValues(el) {
  const f = S.f;
  if (f.var === undefined) { f.var = ''; f.demMin = 0; f.vue = 'grille'; }
  const seg = (id, opts, val) => `<div class="segment" id="${id}">${opts.map(o => `<button data-v="${o[0]}" class="${String(o[0]) === String(val) ? 'on' : ''}">${o[1]}</button>`).join('')}</div>`;
  el.innerHTML = `<div class="entete"><div><h1>Pet values<i>.</i></h1><div class="sous" id="vs"></div></div>
      ${seg('vvue', [['grille', ic('gem') + 'Grille'], ['liste', ic('sliders') + 'Liste']], f.vue)}</div>
    <div class="outils">
    <div class="barre">
      <label class="champ">${ic('search')}<input id="vq" placeholder="Rechercher un pet, ex. « king slime »   ( / )" value="${esc(f.q)}" autocomplete="off"></label>
      <div id="vtri"></div>
    </div>
    <div class="filtres">
      <div class="filtre"><span>Variante</span>${seg('vvar', [['', 'Toutes'], ['normal', 'Normal'], ['shiny', 'Shiny'], ['mythic', 'Mythic'], ['shinymythic', 'Shiny Mythic'], ['xl', 'XL']], f.var)}</div>
      <div class="filtre"><span>Demande</span>${seg('vdem', [[0, 'Toutes'], [2, '2+'], [3, '3+'], [4, '4+']], f.demMin)}</div>
      <button class="bascule ${f.avecValue ? 'on' : ''}" id="vav" title="Masquer les values estimées (≈)"><i></i>Values officielles</button>
    </div>
    <div class="onglets" id="vo"></div></div>
    <div id="vg"></div><div class="sentinelle" id="vfin"></div>`;
  select($('#vtri'), 'Tri', [['value', 'Value ↓'], ['asc', 'Value ↑'], ['dem', 'Demande ↓'], ['nom', 'Nom']], f.tri, v => { f.tri = v; lister(); });
  $('#vq').oninput = e => { f.q = e.target.value; lister(); };
  const segment = (id, cle, num) => $('#' + id).onclick = e => {
    const b = e.target.closest('button'); if (!b) return;
    f[cle] = num ? +b.dataset.v : b.dataset.v;
    $$('#' + id + ' button').forEach(x => x.classList.toggle('on', x === b));
    if (cle === 'vue') g.className = ''; lister();
  };
  segment('vvar', 'var'); segment('vdem', 'demMin', true); segment('vvue', 'vue');
  $('#vav').onclick = e => { f.avecValue = !f.avecValue; e.currentTarget.classList.toggle('on', f.avecValue); lister(); };
  const onglets = () => {
    $('#vo').innerHTML = [['', 'Toutes']].concat(S.raretes.map(r => [r, r])).map(o => `<button data-r="${esc(o[0])}" class="${o[0] === f.rar ? 'on' : ''}">${esc(o[1])}</button>`).join('');
  };
  $('#vo').onclick = e => { const b = e.target.closest('button'); if (!b) return; f.rar = b.dataset.r; onglets(); lister(); };
  onglets();
  let liste = [], n = 0;
  const g = $('#vg');
  const ligneTab = (e, i) => `<div class="ligne-pet" data-k="${esc(e.nom + '|' + e.var)}" style="animation-delay:${Math.min(i, 30) * 10}ms">
    <div class="lp-pet">${img(e.asset)}<div><b>${esc(e.nom)}</b><span>${esc(e.rar)}</span></div></div>
    <div class="v-${base(e.var)}">${NOMVAR[e.var]}</div>
    <div class="lp-val ${e.est ? 'est' : ''}">${e.est ? '≈ ' : ''}${court(e.val)} ${flecheTend(e.tend)}</div>
    <div class="dem-cellule">${jaugeDem(e.dem)}<span style="color:${coulDem(e.dem)}">${e.dem > 0 ? fr(e.dem, 1) + '/5' : '—'}</span><em>${libDem(e.dem)}</em></div>
    <div class="lp-taux" style="color:${coulDem(e.dem)}">${e.dem > 0 ? tauxDem(e.dem) + ' %' : ''}</div></div>`;
  const lot = () => {
    const suite = liste.slice(n, n + 72);
    g.insertAdjacentHTML('beforeend', suite.map((e, i) => f.vue === 'liste' ? ligneTab(e, i) : carte(e, i)).join(''));
    n += suite.length;
  };
  const lister = () => {
    liste = chercher(f.q, { var: f.var, demMin: f.demMin, rar: f.rar, tri: f.tri, avecValue: true, officielles: f.avecValue });
    n = 0;
    memoriserFiltres();
    g.className = f.vue === 'liste' ? 'tableau-pets' : 'grille';
    g.innerHTML = f.vue === 'liste' ? `<div class="lp-tete"><span>Pet</span><span>Variante</span><span data-tri="value">Value</span><span data-tri="dem">Demande</span><span>Taux</span></div>` : '';
    if (!liste.length) g.insertAdjacentHTML('beforeend', `<div class="vide" style="grid-column:1/-1">${S.entrees.length ? 'Aucun pet ne correspond.' : 'Values en cours de téléchargement…'}</div>`);
    else lot();
    const moy = liste.length ? liste.reduce((s, e) => s + (e.dem || 0), 0) / liste.length : 0;
    $('#vs').textContent = liste.length.toLocaleString('fr-FR') + ' résultats · demande moyenne ' + fr(moy, 1) + '/5' + (S.maj ? ' · values ' + depuis(S.maj) : '');
  };
  g.onclick = e => {
    const t = e.target.closest('[data-tri]');
    if (t) { f.tri = t.dataset.tri === f.tri ? (f.tri === 'value' ? 'asc' : 'value') : t.dataset.tri; select($('#vtri'), 'Tri', [['value', 'Value ↓'], ['asc', 'Value ↑'], ['dem', 'Demande ↓'], ['nom', 'Nom']], f.tri, v => { f.tri = v; lister(); }); lister(); return; }
    const c = e.target.closest('[data-k]'); if (!c) return; const [nom, v] = c.dataset.k.split('|'); fiche(nom, v);
  };
  new IntersectionObserver(es => { if (es[0].isIntersecting && n < liste.length) lot(); }, { rootMargin: '600px' }).observe($('#vfin'));
  lister();
  majPageCourante = null;
  setTimeout(() => $('#vq') && $('#vq').focus(), 50);
}

// ---------- Inventaire
function pageInventaire(el) {
  el.innerHTML = `<div class="entete"><div><h1>Inventaire<i>.</i></h1><div class="sous">Ta value totale, calculée avec la value list à jour</div></div>
    <div class="barre" style="margin:0"><button class="bouton" id="iscan">${ic('scan')}Scanner l'écran</button><button class="bouton" id="izone">${ic('target')}Zone d'inventaire</button></div></div>
    <div class="stats"><div class="stat"><div class="l">Value totale</div><div class="n" id="it">0</div><div class="s" id="itl"></div></div>
    <div class="stat"><div class="l">Pets</div><div class="n" id="in">0</div><div class="s" id="inl"></div></div>
    <div class="stat"><div class="l">Plus gros pet</div><div class="n" id="ig">—</div><div class="s" id="igl"></div></div>
    <div class="stat"><div class="l">Demande moyenne</div><div id="iz"></div></div></div>
    <div class="barre"><label class="champ">${ic('search')}<input id="iq" placeholder="Filtrer l'inventaire" value="${esc(S.inv.q)}"></label><div id="itri"></div>
    <button class="bouton danger" id="ivider">${ic('trash')}Vider</button></div>
    <div class="grille" id="ig2"></div>`;
  $('#iscan').onclick = () => { action('scanInventaire'); toast('Scan de l\'inventaire en jeu…', 'scan'); };
  $('#izone').onclick = () => action('calibrerInventaire');
  $('#ivider').onclick = () => {
    if (!S.etat.inventaire.length) return;
    const avant = S.etat.inventaire; S.etat.inventaire = []; sauverInventaire();
    toast('Inventaire vidé', 'trash', () => { S.etat.inventaire = avant; sauverInventaire(); });
  };
  $('#iq').oninput = e => { S.inv.q = e.target.value; maj(); };
  select($('#itri'), 'Tri', [['value', 'Value'], ['nom', 'Nom'], ['dem', 'Demande']], S.inv.tri, v => { S.inv.tri = v; maj(); });
  const g = $('#ig2');
  let vue = [];
  gererTuiles(g, () => S.etat.inventaire, sauverInventaire);
  g.addEventListener('click', e => { if (e.target.closest('.plus-tuile')) choisir('Ajouter à l\'inventaire', (en, q) => { ajouterLigne(S.etat.inventaire, en.nom, en.var, q); sauverInventaire(); }); }, true);
  const maj = () => {
    const inv = S.etat.inventaire;
    const v = x => valeurDe(x.nom, x.variante);
    const tot = totalLignes(inv), nb = inv.reduce((s, x) => s + x.quantite, 0);
    const top = inv.slice().sort((a, b) => v(b) - v(a))[0];
    animer($('#it'), tot); $('#itl').textContent = long(tot);
    animer($('#in'), nb, x => Math.round(x).toLocaleString('fr-FR')); $('#inl').textContent = inv.length + ' lignes différentes';
    $('#ig').textContent = top ? court(v(top)) : '—'; $('#igl').textContent = top ? (top.variante !== 'normal' ? NOMVAR[top.variante] + ' ' : '') + top.nom : '';
    const z = inv.filter(x => !(v(x) > 0)).length;
    $('#itl').textContent = long(tot) + (z ? ' · ' + z + ' sans value' : '');
    const dm = nb ? inv.reduce((s, x) => s + ((trouver(x.nom, x.variante) || {}).dem || 0) * x.quantite, 0) / nb : 0;
    $('#iz').innerHTML = nb ? demBloc(dm) : '<div class="s">—</div>';
    const q = S.inv.q.toLowerCase();
    vue = inv.map((x, i) => ({ x, i })).filter(o => !q || (o.x.nom + ' ' + NOMVAR[o.x.variante]).toLowerCase().includes(q));
    if (S.inv.tri === 'nom') vue.sort((a, b) => a.x.nom.localeCompare(b.x.nom));
    else if (S.inv.tri === 'dem') vue.sort((a, b) => ((trouver(b.x.nom, b.x.variante) || {}).dem || 0) - ((trouver(a.x.nom, a.x.variante) || {}).dem || 0));
    else vue.sort((a, b) => v(b.x) * b.x.quantite - v(a.x) * a.x.quantite);
    g.innerHTML = `<div class="plus-tuile" title="Ajouter des pets">${ic('plus')}</div>` + vue.map(o => tuileLigne(o.x, o.i)).join('');
  };
  maj();
  majPageCourante = maj;
}

// ---------- Calculateur
function pageCalc(el) {
  el.innerHTML = `<div class="entete"><div><h1>Calculateur<i>.</i></h1><div class="sous">Compare ce que tu donnes et ce que tu reçois</div></div>
    <div class="barre" style="margin:0"><button class="bouton" id="cov">${ic('layers')}Depuis l'overlay</button><button class="bouton" id="cinv">${ic('swap')}Inverser</button>
    <button class="bouton" id="ceq">${ic('balance')}Équilibrer</button><button class="bouton" id="cpart">${ic('share')}Partager</button>
    <button class="bouton primaire" id="csave">${ic('save')}Enregistrer</button></div></div>
    <div class="panneau bilan"><div class="cote"><div class="l">Tu donnes</div><div class="n" id="cd">0</div><div class="l" id="cdd"></div></div>
      <div class="milieu"><div class="verdicts"><span class="g">Gagnant</span><span class="e">Équitable</span><span class="p">Perdant</span></div>
      <div class="n" id="ce">0</div><div class="pct" id="cp">Ajoute des pets des deux côtés</div></div>
      <div class="cote d"><div class="l">Tu reçois</div><div class="n" id="cr">0</div><div class="l" id="crd"></div></div>
      <div class="jauge"><i id="cj"></i></div></div>
    <div class="info" id="cinfo"></div>
    <div class="offres"><div class="panneau offre"><div class="tete"><h2>Ton offre</h2><label class="champ mini">${ic('plus')}<input data-rapide="donne" placeholder="Ajouter un pet…" autocomplete="off"></label><button class="bouton petit" data-reset="donne">${ic('refresh')}Vider</button></div><div class="grille" id="cgd"></div></div>
    <div class="panneau offre"><div class="tete"><h2>Leur offre</h2><label class="champ mini">${ic('plus')}<input data-rapide="recoit" placeholder="Ajouter un pet…" autocomplete="off"></label><button class="bouton petit" data-reset="recoit">${ic('refresh')}Vider</button></div><div class="grille" id="cgr"></div></div></div>`;
  const c = () => S.etat.calc;
  $('#cov').onclick = () => {
    const t = S.trade;
    if (!t) { toast("L'overlay n'a pas encore vu de trade", 'info'); return; }
    const conv = l => l.filter(x => !x.vide && x.nom).map(x => ({ nom: x.nom, variante: x.variante, quantite: x.q }));
    S.etat.calc = { donne: conv(t.donne), recoit: conv(t.recoit) }; sauverCalc();
  };
  $('#cinv').onclick = () => { const x = c().donne; c().donne = c().recoit; c().recoit = x; sauverCalc(); };
  $('#ceq').onclick = () => equilibrer();
  $('#cpart').onclick = () => partagerTrade(c().donne, c().recoit);
  $('#csave').onclick = () => {
    if (!c().donne.length && !c().recoit.length) return;
    api('historique/ajout', 'POST', { donne: c().donne, recoit: c().recoit, note: 'calculateur' }).then(() => toast('Trade enregistré dans l\'historique', 'save'));
  };
  $$('[data-reset]', el).forEach(b => b.onclick = () => {
    const cote = b.dataset.reset, avant = c()[cote]; if (!avant.length) return;
    c()[cote] = []; sauverCalc();
    toast(cote === 'donne' ? 'Ton offre vidée' : 'Leur offre vidée', 'refresh', () => { c()[cote] = avant; sauverCalc(); });
  });
  // ajout rapide : on tape, Entrée ou clic ajoute le pet sans ouvrir le sélecteur
  $$('[data-rapide]', el).forEach(inp => ajoutRapide(inp, en => { ajouterLigne(c()[inp.dataset.rapide], en.nom, en.var, 1); sauverCalc(); }));
  for (const [id, cote] of [['#cgd', 'donne'], ['#cgr', 'recoit']]) {
    const g = $(id);
    gererTuiles(g, () => c()[cote], sauverCalc);
    g.addEventListener('click', e => { if (e.target.closest('.plus-tuile')) choisir(cote === 'donne' ? 'Ton offre' : 'Leur offre', (en, q) => { ajouterLigne(c()[cote], en.nom, en.var, q); sauverCalc(); }); }, true);
  }
  const maj = () => {
    const d = totalLignes(c().donne), r = totalLignes(c().recoit);
    const dem = l => { const n = l.reduce((s, x) => s + x.quantite, 0); return n ? l.reduce((s, x) => s + ((trouver(x.nom, x.variante) || {}).dem || 0) * x.quantite, 0) / n : 0; };
    animer($('#cd'), d); animer($('#cr'), r);
    const v = verdictDe(d, r), vide = !c().donne.length && !c().recoit.length;
    const e = $('#ce'); animer(e, r - d, signe); e.style.color = vide ? 'var(--muted)' : coulV(v);
    $$('.verdicts span', el).forEach((s, i) => s.classList.toggle('on', !vide && [1, 0, -1][i] === v));
    $('#cp').textContent = vide ? 'Ajoute des pets des deux côtés' : pct(d > 0 ? (r - d) / d * 100 : 100) + ' par rapport à ce que tu donnes';
    const dd = dem(c().donne), dr = dem(c().recoit);
    $('#cdd').innerHTML = c().donne.length ? demBloc(dd, 'Demande') : '';
    $('#crd').innerHTML = c().recoit.length ? demBloc(dr, 'Demande') : '';
    const info = $('#cinfo');
    if (c().donne.length && c().recoit.length && dr <= dd - 0.5) {
      info.className = 'info alerte';
      info.innerHTML = ic('alert') + `Tu reçois des pets moins demandés (${fr(dr, 1)}/5 contre ${fr(dd, 1)}/5) : ils seront plus durs à revendre${v >= 0 ? ', même si la value est bonne' : ', en plus d\'une value perdante'}.`;
    } else if (c().donne.length && c().recoit.length && dr >= dd + 0.5) {
      info.className = 'info bon';
      info.innerHTML = ic('check') + `Tu reçois des pets plus demandés (${fr(dr, 1)}/5 contre ${fr(dd, 1)}/5) : plus faciles à échanger ensuite.`;
    } else {
      info.className = 'info';
      info.innerHTML = ic('info') + 'Ajoute plusieurs pets d\'un coup : continue de cliquer dans le sélecteur, puis « Terminé ».';
    }
    const ratio = d + r > 0 ? r / (d + r) : 0.5, j = $('#cj');
    j.style.left = Math.min(50, ratio * 100) + '%'; j.style.width = Math.abs(ratio * 100 - 50) + '%'; j.style.background = coulV(v);
    $('#cgd').innerHTML = `<div class="plus-tuile">${ic('plus')}</div>` + c().donne.map((x, i) => tuileLigne(x, i, 'donne')).join('');
    $('#cgr').innerHTML = `<div class="plus-tuile">${ic('plus')}</div>` + c().recoit.map((x, i) => tuileLigne(x, i, 'recoit')).join('');
  };
  maj();
  majPageCourante = maj;
}

// ---------- Équilibreur : propose de quoi rendre le trade équitable
function equilibrer() {
  const c = S.etat.calc, d = totalLignes(c.donne), r = totalLignes(c.recoit);
  if (!c.donne.length && !c.recoit.length) { toast('Ajoute d\'abord des pets au trade', 'info'); return; }
  const ecart = r - d, seuil = S.etat.reglages.seuil_equitable;
  const pctEc = d > 0 ? ecart / d * 100 : 100;
  let titre, explication, propositions = [], cote;
  if (Math.abs(pctEc) <= seuil) { toast('Le trade est déjà équitable (' + pct(pctEc) + ')', 'balance'); return; }
  if (ecart < 0) {
    // tu perds : pets à demander en plus, cotés proche de l'écart, les plus demandés d'abord
    cote = 'recoit';
    titre = 'Demander en plus';
    explication = `Tu donnes ${court(-ecart)} de trop. Ces pets valent à peu près l'écart, triés par demande (plus faciles à revendre) :`;
    const cible = -ecart;
    propositions = S.entrees.filter(e => !e.est && e.val >= cible * 0.8 && e.val <= cible * 1.2 && !e.var.endsWith('xl'))
      .sort((a, b) => b.dem - a.dem || Math.abs(a.val - cible) - Math.abs(b.val - cible)).slice(0, 12).map(e => [e]);
  } else {
    // tu gagnes beaucoup : ce que tu peux ajouter depuis ton inventaire pour être réglo
    cote = 'donne';
    titre = 'Ajouter de ton inventaire';
    explication = `Tu reçois ${court(ecart)} de plus. Pour un trade équitable, tu peux ajouter de ton inventaire :`;
    const dispo = S.etat.inventaire.filter(x => !c.donne.some(y => y.nom === x.nom && y.variante === x.variante))
      .map(x => trouver(x.nom, x.variante)).filter(e => e && e.val > 0 && e.val <= ecart * 1.15).sort((a, b) => b.val - a.val).slice(0, 60);
    const combos = [];
    dispo.forEach(e => combos.push([e]));
    for (let i = 0; i < dispo.length; i++) for (let j = i + 1; j < dispo.length; j++) if (dispo[i].val + dispo[j].val <= ecart * 1.15) combos.push([dispo[i], dispo[j]]);
    propositions = combos.sort((a, b) => Math.abs(a.reduce((s, e) => s + e.val, 0) - ecart) - Math.abs(b.reduce((s, e) => s + e.val, 0) - ecart)).slice(0, 8);
    if (!propositions.length) explication = `Tu reçois ${court(ecart)} de plus, mais rien dans ton inventaire ne correspond. Ajoute tes pets dans l'inventaire (ou importe-les depuis ton compte).`;
  }
  const m = modale(ic('balance') + ' ' + titre, `<div class="sous" style="margin:0 0 14px">${explication}</div>
    <div class="propositions">${propositions.map((p, i) => `<button class="proposition" data-i="${i}">
      <div class="pp-img">${p.map(e => img(e.asset)).join('')}</div>
      <div class="pp-t"><b>${p.map(e => (e.var !== 'normal' ? NOMVAR[e.var] + ' ' : '') + esc(e.nom)).join(' + ')}</b><span>${demHTML(p.reduce((s, e) => s + e.dem, 0) / p.length)}</span></div>
      <b class="pp-v">${court(p.reduce((s, e) => s + e.val, 0))}</b></button>`).join('')}</div>`, '<button class="bouton" data-fermer2>Fermer</button>');
  m.querySelector('[data-fermer2]').onclick = () => m.fermer();
  m.querySelector('.corps').onclick = e => {
    const b = e.target.closest('.proposition'); if (!b) return;
    propositions[+b.dataset.i].forEach(x => ajouterLigne(c[cote], x.nom, x.var, 1));
    sauverCalc(); m.fermer(); toast('Ajouté à ' + (cote === 'donne' ? 'ton offre' : 'leur offre'), 'balance');
  };
}

// ---------- Carte de trade partageable (image copiée dans le presse-papiers)
async function partagerTrade(donne, recoit, quand) {
  if (!donne.length && !recoit.length) { toast('Le trade est vide', 'info'); return; }
  const rangs = Math.min(2, Math.ceil(Math.max(donne.length, recoit.length, 1) / 4));
  const W = 1000, H = 236 + rangs * 128 + (Math.max(donne.length, recoit.length) > 8 ? 30 : 0), cv = document.createElement('canvas');
  cv.width = W * 2; cv.height = H * 2;
  const g = cv.getContext('2d'); g.scale(2, 2);
  const police = (t, p) => (p || 800) + ' ' + t + 'px "Segoe UI Variable Display","Segoe UI",sans-serif';
  const charger = a => new Promise(res => { const i = new Image(); i.onload = () => res(i); i.onerror = () => res(null); i.src = icone(a) || PH; });
  const rond = (x, y, w, h, r) => { g.beginPath(); g.roundRect(x, y, w, h, r); };
  g.fillStyle = '#0d0d10'; g.fillRect(0, 0, W, H);
  g.fillStyle = '#16161a'; rond(24, 24, W - 48, H - 48, 22); g.fill();
  const logo = await new Promise(res => { const i = new Image(); i.onload = () => res(i); i.onerror = () => res(null); i.src = 'favicon.png'; });
  if (logo) g.drawImage(logo, 48, 44, 40, 40);
  g.fillStyle = '#f0f0f3'; g.font = police(24); g.fillText('Trade', 100, 72);
  g.fillStyle = '#6e6e76'; g.font = police(14, 500); g.fillText((quand ? new Date(quand) : new Date()).toLocaleDateString('fr-FR', { day: 'numeric', month: 'long', year: 'numeric' }) + ' · Bulle', 176, 71);
  const d = totalLignes(donne), r = totalLignes(recoit), v = verdictDe(d, r);
  const coul = v > 0 ? '#5cd69a' : v < 0 ? '#f27882' : '#f4b85e';
  const cote = async (l, x, titre, total) => {
    g.fillStyle = '#6e6e76'; g.font = police(13, 700); g.fillText(titre, x, 126);
    g.fillStyle = '#f0f0f3'; g.font = police(34); g.fillText(court(total), x, 166);
    const items = l.slice(0, 8);
    for (let i = 0; i < items.length; i++) {
      const x0 = x + (i % 4) * 92, y0 = 190 + Math.floor(i / 4) * 128;
      const im = await charger(assetDe(items[i].nom, items[i].variante));
      g.save(); rond(x0, y0, 80, 80, 14); g.clip(); if (im) g.drawImage(im, x0, y0, 80, 80); g.restore();
      if (items[i].quantite > 1) { g.fillStyle = '#4f96ff'; rond(x0 + 50, y0 + 4, 26, 18, 6); g.fill(); g.fillStyle = '#fff'; g.font = police(11); g.fillText('×' + items[i].quantite, x0 + 54, y0 + 17); }
      g.fillStyle = '#e5e5e5'; g.font = police(12, 650);
      const nom = items[i].nom.length > 11 ? items[i].nom.slice(0, 10) + '…' : items[i].nom;
      g.fillText(nom, x0, y0 + 100);
      g.fillStyle = '#a8a8a8'; g.font = police(12, 700); g.fillText(court(valeurDe(items[i].nom, items[i].variante) * items[i].quantite), x0, y0 + 116);
    }
    if (l.length > 8) { g.fillStyle = '#6e6e76'; g.font = police(13, 600); g.fillText('+ ' + (l.length - 8) + ' autre(s)', x, H - 50); }
  };
  await cote(donne, 56, 'JE DONNE', d);
  await cote(recoit, 580, 'JE REÇOIS', r);
  g.strokeStyle = '#2a2a30'; g.lineWidth = 1; g.beginPath(); g.moveTo(W / 2 + 25, 110); g.lineTo(W / 2 + 25, H - 50); g.stroke();
  // verdict
  g.fillStyle = coul; g.font = police(26); const ec = signe(r - d), tw = g.measureText(ec).width;
  g.fillText(ec, W - 56 - tw, 72);
  g.font = police(13, 700); const tv = texteV(v) + ' · ' + pct(d > 0 ? (r - d) / d * 100 : 100), tw2 = g.measureText(tv).width;
  g.globalAlpha = .16; rond(W - 56 - tw2 - 16 - tw - 14, 50, tw2 + 24, 28, 14); g.fill(); g.globalAlpha = 1;
  g.fillText(tv, W - 56 - tw - 14 - tw2 - 4, 69);
  const blob = await new Promise(res => cv.toBlob(res, 'image/png'));
  try {
    await navigator.clipboard.write([new ClipboardItem({ 'image/png': blob })]);
    toast('Image du trade copiée : colle-la sur Discord avec Ctrl+V', 'share');
  } catch (e) {
    const a = document.createElement('a'); a.href = URL.createObjectURL(blob); a.download = 'trade-bulle.png'; a.click();
    toast('Image du trade enregistrée', 'share');
  }
}

// ---------- Historique
function pageHisto(el) {
  el.innerHTML = `<div class="entete"><div><h1>Historique<i>.</i></h1><div class="sous">Tes trades enregistrés, avec la value au moment du trade</div></div>
    <div class="barre" style="margin:0"><button class="bouton" id="hcsv">${ic('download')}Exporter en CSV</button></div></div>
    <div class="stats"><div class="stat"><div class="l">Trades</div><div class="n" id="hn">0</div><div class="s">enregistrés</div></div>
    <div class="stat"><div class="l">Bilan cumulé</div><div class="n" id="hb">0</div><div class="s">value reçue − value donnée</div></div>
    <div class="stat"><div class="l">Trades gagnants</div><div class="n" id="hg">0</div><div class="s" id="hgl"></div></div></div>
    <div id="hl"></div>`;
  $('#hcsv').onclick = () => {
    const l = [['date', 'donne', 'recoit', 'value donnee', 'value recue', 'ecart']].concat(S.etat.historique.map(t => [t.date, res(t.donne), res(t.recoit), Math.round(t.total_donne), Math.round(t.total_recoit), Math.round(t.total_recoit - t.total_donne)]));
    const a = document.createElement('a');
    a.href = URL.createObjectURL(new Blob(['﻿' + l.map(r => r.map(x => '"' + String(x).replace(/"/g, '""') + '"').join(';')).join('\n')], { type: 'text/csv' }));
    a.download = 'historique-trades.csv'; a.click();
  };
  const res = l => l.map(x => (x.quantite > 1 ? x.quantite + '× ' : '') + (x.variante !== 'normal' ? NOMVAR[x.variante] + ' ' : '') + x.nom).join(', ') || 'rien';
  const mini = l => `<div class="mini">${l.slice(0, 5).map(x => img(assetDe(x.nom, x.variante))).join('')}</div>`;
  $('#hl').onclick = e => {
    const c = e.target.closest('.trade'); if (!c) return;
    const t = S.etat.historique[+c.dataset.i];
    if (e.target.closest('[data-p]')) { partagerTrade(t.donne, t.recoit, t.date); return; }
    if (e.target.closest('[data-x]')) {
      const i = +c.dataset.i, [ancien] = S.etat.historique.splice(i, 1); sauverHistorique();
      toast('Trade supprimé', 'trash', () => { S.etat.historique.splice(i, 0, ancien); sauverHistorique(); });
      return;
    }
    S.etat.calc = { donne: t.donne.map(x => ({ ...x })), recoit: t.recoit.map(x => ({ ...x })) };
    sauverCalc().then(() => { location.hash = 'calculateur'; });
  };
  const maj = () => {
    const h = S.etat.historique, seuil = S.etat.reglages.seuil_equitable;
    animer($('#hn'), h.length, x => Math.round(x));
    const gain = h.reduce((s, t) => s + t.total_recoit - t.total_donne, 0);
    const b = $('#hb'); animer(b, gain, signe); b.style.color = gain > 0 ? 'var(--green)' : gain < 0 ? 'var(--red)' : '';
    const g = h.filter(t => t.total_recoit > t.total_donne * (1 + seuil / 100)).length;
    animer($('#hg'), g, x => Math.round(x)); $('#hgl').textContent = h.length ? Math.round(100 * g / h.length) + ' % des trades' : '';
    $('#hl').innerHTML = h.length ? h.map((t, i) => {
      const ec = t.total_recoit - t.total_donne, v = verdictDe(t.total_donne, t.total_recoit);
      return `<div class="panneau trade" data-i="${i}" style="animation-delay:${i * 30}ms"><div class="barre-v" style="background:${coulV(v)}"></div>
        <div class="date"><b>${dateFr(t.date)}</b><span>${t.note === 'overlay' ? "depuis l'overlay" : 'calculateur'}</span></div>
        <div style="min-width:0"><div class="cotes">${mini(t.donne)}<span class="fleche">${ic('arrow')}</span>${mini(t.recoit)}</div>
        <div class="noms" title="${esc('Donné : ' + res(t.donne) + '\nReçu : ' + res(t.recoit))}">${esc(res(t.donne))} <span class="fleche">→</span> <b>${esc(res(t.recoit))}</b></div></div>
        <div class="tot" style="display:flex;align-items:center;gap:14px"><div><b style="color:${coulV(v)}">${signe(ec)}</b><span>${court(t.total_donne)} → ${court(t.total_recoit)}</span></div>
        <button class="bouton carre petit" data-p title="Partager en image">${ic('share')}</button><button class="bouton carre petit danger" data-x title="Supprimer">${ic('trash')}</button></div></div>`;
    }).join('') : `<div class="vide">Aucun trade enregistré.<br>Depuis l'overlay : bouton Enregistrer ou Ctrl+Maj+S. Depuis le calculateur : « Enregistrer ».</div>`;
  };
  maj();
  majPageCourante = maj;
}

// ---------- outils communs : favoris, courbe, compte
const cleFav = (nom, v) => nom + '|' + (v || 'normal');
const estFavori = (nom, v) => !!(S.etat && S.etat.favoris.includes(cleFav(nom, v)));
function basculerFavori(nom, v) {
  const k = cleFav(nom, v), l = S.etat.favoris, i = l.indexOf(k);
  if (i >= 0) l.splice(i, 1); else l.push(k);
  api('favoris', 'PUT', l).then(majPage);
  $$(`[data-fav="${CSS.escape(k)}"]`).forEach(b => b.classList.toggle('on', i < 0));
  toast(i >= 0 ? nom + ' retiré des favoris' : nom + ' ajouté aux favoris : tu seras prévenu si sa value change', 'star');
}
// étoile des cartes : interceptée avant le clic de la carte
document.addEventListener('click', e => {
  const b = e.target.closest('[data-fav]'); if (!b) return;
  e.stopPropagation(); e.preventDefault();
  const [nom, v] = b.dataset.fav.split('|'); basculerFavori(nom, v);
}, true);

// Courbe (SVG) : ligne + aire en aplat, sans dégradé
function courbe(points, couleur, hauteur) {
  if (!points || points.length < 2) return '<div class="vide" style="padding:30px 10px">Pas encore assez de points : la courbe se remplit à chaque mise à jour des values.</div>';
  const W = 600, H = hauteur || 150, P = 6;
  const xs = points.map(p => p.t), ys = points.map(p => p.v);
  const x0 = Math.min(...xs), x1 = Math.max(...xs), y0 = Math.min(...ys), y1 = Math.max(...ys);
  const X = t => P + (x1 > x0 ? (t - x0) / (x1 - x0) : 0.5) * (W - 2 * P);
  const Y = v => H - P - (y1 > y0 ? (v - y0) / (y1 - y0) : 0.5) * (H - 2 * P - 14);
  const d = points.map((p, i) => (i ? 'L' : 'M') + X(p.t).toFixed(1) + ' ' + Y(p.v).toFixed(1)).join(' ');
  const der = points[points.length - 1];
  return `<svg class="courbe" viewBox="0 0 ${W} ${H}" preserveAspectRatio="none">
    <path d="${d} L ${X(der.t).toFixed(1)} ${H} L ${X(points[0].t).toFixed(1)} ${H} Z" fill="${couleur}" fill-opacity=".1"/>
    <path d="${d}" fill="none" stroke="${couleur}" stroke-width="2.2" vector-effect="non-scaling-stroke" stroke-linejoin="round"/>
    <circle cx="${X(der.t).toFixed(1)}" cy="${Y(der.v).toFixed(1)}" r="4" fill="${couleur}"/></svg>`;
}
const pointsCompte = () => ((S.etat.compte && S.compteComplet && S.compteComplet.snapshots) || []).map(s => ({ t: +s.t, v: +s.v })).filter(p => p.v > 0).sort((a, b) => a.t - b.t);
const avatarHTML = (taille) => S.etat.compte && S.etat.compte.avatar_url
  ? `<img class="avatar" style="width:${taille}px;height:${taille}px" src="/avatar.png?v=${encodeURIComponent(S.etat.compte.maj || '')}" onerror="this.src='${esc(S.etat.compte.avatar_url)}'">`
  : `<img class="avatar logo-av" style="width:${taille}px;height:${taille}px" src="favicon.png">`;
// « Shiny Mythic King Doggy » → pet + variante du catalogue
function depuisLibelle(label, variante) {
  let nom = label || '';
  for (const k of ['Shiny Mythic ', 'Shiny ', 'Mythic ', 'XL ']) if (nom.startsWith(k)) nom = nom.slice(k.length);
  const v = (variante || 'normal').toLowerCase();
  const p = S.pets.find(x => x.n.toLowerCase() === nom.toLowerCase());
  return p ? { nom: p.n, var: p.v[v] ? v : 'normal' } : null;
}

// ---------- Accueil
function pageAccueil(el) {
  const c = S.etat.compte;
  el.innerHTML = `<div class="hero panneau">
      <div class="hero-g">${avatarHTML(64)}<div>
        <h1 style="font-size:34px">${c ? 'Salut, ' + esc(c.display_name || c.username) : 'Bienvenue sur Bulle'}<i>.</i></h1>
        <div class="sous">${c ? '@' + esc(c.username) + (c.rank ? ' · rang #' + c.rank + ' sur bgsi.io' : '') + (c.last_seen_at ? ' · vu en jeu ' + depuis(c.last_seen_at * 1000) : '')
          : 'Lie ton compte Roblox pour importer tes pets, suivre ta value et ton rang.'}</div></div></div>
      <div class="hero-d">${c ? '' : `<a class="bouton primaire" href="#parametres/compte">${ic('user')}Lier mon compte</a>`}
        <button class="bouton" id="aov"></button></div></div>
    <div class="stats" id="ast"></div>
    <div class="accueil">
      <div class="panneau large"><div class="tete-p"><h2>${ic('trend')}Ta value</h2><div class="segment" id="acsrc"></div></div><div id="acourbe"></div></div>
      <div class="panneau"><div class="tete-p"><h2>${ic('trend')}Marché · 7 jours</h2><a class="lien" href="#marche">Tout voir ${ic('arrow')}</a></div><div id="amarche"><div class="sous">Chargement…</div></div></div>
      <div class="panneau"><div class="tete-p"><h2>${ic('star')}Tes favoris</h2><a class="lien" href="#values">Ajouter ${ic('arrow')}</a></div><div id="afav"></div></div>
      <div class="panneau"><div class="tete-p"><h2>${ic('bell')}Changements récents</h2></div><div id="aalertes"></div></div>
      <div class="panneau"><div class="tete-p"><h2>${ic('clock')}Derniers trades</h2><a class="lien" href="#historique">Historique ${ic('arrow')}</a></div><div id="atrades"></div></div>
    </div>`;
  $('#aov').onclick = () => action('overlay');
  let source = c && c.sur_bgsi ? 'bgsi' : 'local';
  const ligne = (e, droite) => `<div class="mini-ligne" data-k="${esc(e.nom + '|' + e.var)}">${img(e.asset)}<div class="ml-t"><b>${esc(e.nom)}</b><span class="v-${base(e.var)}">${NOMVAR[e.var]}</span></div>${droite}</div>`;
  const maj = () => {
    const e = S.etat, ov = e.overlay;
    $('#aov').innerHTML = ov.visible ? ic('layers') + 'Overlay actif' : ic('layers') + "Lancer l'overlay";
    $('#aov').classList.toggle('actif', ov.visible);
    const inv = totalLignes(e.inventaire), cb = e.courbe.map(p => ({ t: +p.t, v: +p.v }));
    const semaine = cb.filter(p => p.t >= Date.now() / 1000 - 7 * 86400);
    const delta = semaine.length > 1 ? inv - semaine[0].v : 0;
    const bilan = e.historique.reduce((s, t) => s + t.total_recoit - t.total_donne, 0);
    $('#ast').innerHTML = `<div class="stat"><div class="l">Ton inventaire</div><div class="n">${court(inv)}</div><div class="s" style="color:${delta > 0 ? 'var(--green)' : delta < 0 ? 'var(--red)' : ''}">${delta ? signe(delta) + ' sur 7 jours' : e.inventaire.length + ' lignes'}</div></div>
      <div class="stat"><div class="l">${c && c.sur_bgsi ? 'Value sur bgsi.io' : 'Pets'}</div><div class="n">${c && c.sur_bgsi ? court(c.inventory_value) : e.inventaire.reduce((s, x) => s + x.quantite, 0)}</div><div class="s">${c && c.sur_bgsi ? (c.pet_quantity || 0).toLocaleString('fr-FR') + ' pets' : 'dans ton inventaire'}</div></div>
      <div class="stat"><div class="l">Bilan des trades</div><div class="n" style="color:${bilan > 0 ? 'var(--green)' : bilan < 0 ? 'var(--red)' : ''}">${signe(bilan)}</div><div class="s">${e.historique.length} trade(s)</div></div>
      <div class="stat"><div class="l">Favoris suivis</div><div class="n">${e.favoris.length}</div><div class="s">alertes si leur value bouge</div></div>`;
    const seg = $('#acsrc');
    const dispo = c && c.sur_bgsi;
    seg.innerHTML = dispo ? `<button data-s="bgsi" class="${source === 'bgsi' ? 'on' : ''}">bgsi.io</button><button data-s="local" class="${source === 'local' ? 'on' : ''}">Inventaire Bulle</button>` : '';
    seg.onclick = ev => { const b = ev.target.closest('button'); if (b) { source = b.dataset.s; maj(); } };
    const pts = source === 'bgsi' ? pointsCompte() : cb;
    $('#acourbe').innerHTML = courbe(pts, source === 'bgsi' ? '#ff5fa2' : '#4f96ff') +
      (pts.length > 1 ? `<div class="courbe-l"><span>${new Date(pts[0].t * 1000).toLocaleDateString('fr-FR')}</span><span>${court(Math.min(...pts.map(p => p.v)))} → ${court(Math.max(...pts.map(p => p.v)))}</span><span>${new Date(pts[pts.length - 1].t * 1000).toLocaleDateString('fr-FR')}</span></div>` : '');
    const fav = e.favoris.map(k => { const [n, v] = k.split('|'); return trouver(n, v); }).filter(Boolean);
    $('#afav').innerHTML = fav.length ? fav.slice(0, 6).map(x => ligne(x, `<div class="ml-d"><b>${court(x.val)}</b>${demHTML(x.dem)}</div>`)).join('')
      : '<div class="sous">Clique sur l\'étoile d\'un pet pour le suivre : Bulle te prévient quand sa value change.</div>';
    $('#aalertes').innerHTML = e.alertes.length ? e.alertes.slice(0, 6).map(a => {
      const x = trouver(a.nom, a.variante) || { nom: a.nom, var: a.variante, asset: assetDe(a.nom, a.variante) };
      return ligne(x, `<div class="ml-d"><b style="color:${a.pct > 0 ? 'var(--green)' : 'var(--red)'}">${pct(a.pct)}</b><span>${court(a.avant)} → ${court(a.apres)}</span></div>`);
    }).join('') : '<div class="sous">Rien pour l\'instant. Les variations de tes pets et favoris apparaîtront ici après chaque mise à jour des values.</div>';
    $('#atrades').innerHTML = e.historique.length ? e.historique.slice(0, 4).map(t => {
      const ec = t.total_recoit - t.total_donne, v = verdictDe(t.total_donne, t.total_recoit);
      return `<div class="mini-ligne"><div class="ml-t"><b>${dateFr(t.date)}</b><span>${t.donne.length} → ${t.recoit.length} pet(s)</span></div><div class="ml-d"><b style="color:${coulV(v)}">${signe(ec)}</b><span>${texteV(v)}</span></div></div>`;
    }).join('') : '<div class="sous">Aucun trade enregistré.</div>';
    $$('.mini-ligne[data-k]', el).forEach(m => m.onclick = () => { const [n, v] = m.dataset.k.split('|'); fiche(n, v); });
  };
  Promise.all([api('marche?periode=7d&sens=rise'), api('marche?periode=7d&sens=drop')]).then(([h, b]) => {
    const it = (x, haut) => { const p = depuisLibelle(x.label, x.variante); const e = p && trouver(p.nom, p.var);
      return `<div class="mini-ligne" ${e ? `data-k="${esc(e.nom + '|' + e.var)}"` : ''}><img src="${x.asset ? icone(x.asset) : PH}" onerror="ph(this)"><div class="ml-t"><b>${esc(x.label)}</b><span>${esc(x.old)} → ${esc(x.new)}</span></div><div class="ml-d"><b style="color:${haut ? 'var(--green)' : 'var(--red)'}">${haut ? '▲' : '▼'} ${fr(Math.min(Math.abs(x.pct), 9999), 0)} %</b></div></div>`; };
    const el2 = $('#amarche'); if (!el2) return;
    el2.innerHTML = h.slice(0, 3).map(x => it(x, true)).join('') + b.slice(0, 3).map(x => it(x, false)).join('');
    $$('#amarche .mini-ligne[data-k]').forEach(m => m.onclick = () => { const [n, v] = m.dataset.k.split('|'); fiche(n, v); });
  }).catch(() => { const el2 = $('#amarche'); if (el2) el2.innerHTML = '<div class="sous">bgsi.io injoignable pour le moment.</div>'; });
  if (c && c.sur_bgsi && !S.compteComplet) api('compte').then(x => { S.compteComplet = x; maj(); });
  maj();
  majPageCourante = maj;
}

// ---------- Marché
function pageMarche(el) {
  let periode = S.periodeMarche || '7d';
  el.innerHTML = `<div class="entete"><div><h1>Marché<i>.</i></h1><div class="sous">Les dernières hausses et baisses de values publiées par bgsi.io</div></div>
    <div class="segment" id="mper"><button data-p="24h">24 h</button><button data-p="7d">7 jours</button><button data-p="30d">30 jours</button></div></div>
    <div class="offres"><div class="panneau"><div class="tete-p"><h2 style="color:var(--green)">${ic('up')}En hausse</h2></div><div id="mh"></div></div>
    <div class="panneau"><div class="tete-p"><h2 style="color:var(--red)">${ic('down')}En baisse</h2></div><div id="mb"></div></div></div>`;
  const ligne = (x, haut) => {
    const p = depuisLibelle(x.label, x.variante), e = p && trouver(p.nom, p.var);
    return `<div class="ligne-marche" ${e ? `data-k="${esc(e.nom + '|' + e.var)}"` : ''}>
      <img src="${x.asset ? icone(x.asset) : PH}" onerror="ph(this)">
      <div class="lm-t"><b>${esc(x.label)}</b><span>${esc(x.old)} → <b>${esc(x.new)}</b> · ${x.quand ? depuis(x.quand * 1000) : ''}</span></div>
      <div class="lm-v"><span class="votes">${ic('up')}${x.up || 0} ${ic('down')}${x.down || 0}</span>${e ? demHTML(e.dem) : ''}</div>
      <b class="lm-p" style="color:${haut ? 'var(--green)' : 'var(--red)'}">${haut ? '+' : '−'}${fr(Math.min(Math.abs(x.pct), 99999), x.pct > 100 ? 0 : 1)} %</b>
      ${e ? `<button class="fav ${estFavori(e.nom, e.var) ? 'on' : ''}" data-fav="${esc(cleFav(e.nom, e.var))}" title="Suivre">${ic('star')}</button>` : '<span></span>'}</div>`;
  };
  const charger = () => {
    S.periodeMarche = periode;
    $$('#mper button').forEach(b => b.classList.toggle('on', b.dataset.p === periode));
    $('#mh').innerHTML = $('#mb').innerHTML = '<div class="sous">Chargement…</div>';
    for (const [id, sens] of [['#mh', 'rise'], ['#mb', 'drop']])
      api('marche?periode=' + periode + '&sens=' + sens).then(l => {
        const z = $(id); if (!z) return;
        z.innerHTML = l.length ? l.map(x => ligne(x, sens === 'rise')).join('') : '<div class="sous">Aucun changement sur cette période.</div>';
      }).catch(() => { const z = $(id); if (z) z.innerHTML = '<div class="sous">bgsi.io injoignable pour le moment.</div>'; });
  };
  el.onclick = e => { const m = e.target.closest('.ligne-marche[data-k]'); if (m) { const [n, v] = m.dataset.k.split('|'); fiche(n, v); } };
  $('#mper').onclick = e => { const b = e.target.closest('button'); if (b) { periode = b.dataset.p; charger(); } };
  charger();
}

// ---------- Overlay (aperçu en direct)
function bandeauHTML(t) {
  if (!t || !t.reconnu || !t.donne.concat(t.recoit).some(c => !c.vide)) {
    const e = S.etat, ov = e && e.overlay;
    const msg = !ov ? '' : !e.detection.pret ? 'Préparation de la détection…' : !ov.calibre ? 'Calibre les zones · Ctrl+Maj+K' : ov.pause ? 'En pause' : t && !t.reconnu ? 'Écran de trade non détecté' : "En attente d'un trade";
    return `<div class="bandeau"><div class="attente"><span class="point" style="${msg.startsWith('En attente') ? '' : 'background:var(--amber);animation:none'}"></span>${msg}</div></div>`;
  }
  const b = t.bilan, col = coulV(b.verdict);
  const pile = l => l.filter(c => !c.vide).slice(0, 5).map((c, i) => `<img src="${icone(c.asset) || PH}" onerror="ph(this)" style="animation-delay:${i * 50}ms">`).join('');
  const tot = b.donne + b.recoit, r = tot > 0 ? b.recoit / tot : .5;
  return `<div class="bandeau trade"><div class="contenu">
    <div class="g"><div class="pile">${pile(t.donne)}</div><div><div class="l">TU DONNES</div><div class="n">${court(b.donne)}</div></div></div>
    <div class="c"><div class="n" style="color:${col}">${signe(b.ecart)}</div><span class="puce" style="background:color-mix(in srgb, ${col} 16%, transparent);color:${col}">${texteV(b.verdict)} · ${pct(b.pct)}</span></div>
    <div class="d"><div style="text-align:right"><div class="l">TU REÇOIS</div><div class="n">${court(b.recoit)}</div></div><div class="pile">${pile(t.recoit)}</div></div></div>
    <div class="jauge"><i style="left:${Math.min(50, r * 100)}%;width:${Math.abs(r * 100 - 50)}%;background:${col}"></i></div></div>`;
}

function pageOverlay(el) {
  el.innerHTML = `<div class="entete"><div><h1>Overlay<i>.</i></h1><div class="sous">Le bandeau en haut de l'écran calcule le trade en temps réel, directement depuis le jeu</div></div>
    <div class="barre" style="margin:0"><button class="bouton" id="opause"></button><button class="bouton" id="ocal">${ic('target')}Calibrer</button><button class="bouton primaire" id="oov"></button></div></div>
    <div class="apercu-bandeau" id="oap"></div>
    <div class="reglages">
      <div class="panneau"><h2>${ic('layers')}Trade en direct</h2><div id="olive"></div></div>
      <div class="panneau"><h2>${ic('shield')}Pendant tes trades</h2>
        <div class="ligne-r"><div><div class="t">Anti-arnaque</div><div class="s">Si l'autre joueur retire ou remplace un pet au dernier moment, le bandeau passe à l'orange avec un son d'alerte.</div></div><span class="etat-ok">${ic('check')}</span></div>
        <div class="ligne-r"><div><div class="t">Zones de trade</div><div class="s" id="ozones"></div></div><button class="bouton petit" id="ocal2">${ic('target')}Recalibrer</button></div>
        <div class="ligne-r"><div><div class="t">Position du bandeau</div><div class="s">Glisse-le à la souris ; tu peux le remettre en haut au centre.</div></div><button class="bouton petit" id="orecal">${ic('refresh')}Recentrer</button></div>
        <div class="ligne-r"><div><div class="t">Raccourcis en jeu</div><div class="s"><kbd>Ctrl</kbd> <kbd>Maj</kbd> <kbd>B</kbd> afficher · <kbd>K</kbd> calibrer · <kbd>P</kbd> pause · <kbd>S</kbd> enregistrer</div></div></div>
        <div class="actions-r"><a class="bouton" href="#parametres/overlay">${ic('sliders')}Tous les réglages de l'overlay</a></div></div>
    </div>`;
  $('#opause').onclick = () => action('pause');
  $('#ocal').onclick = $('#ocal2').onclick = () => action('calibrer');
  $('#oov').onclick = () => action('overlay');
  $('#orecal').onclick = () => { action('recalerBandeau'); toast('Bandeau remis en haut au centre', 'check'); };
  $('#olive').onclick = e => { const c = e.target.closest('[data-id]'); if (c) corriger(c.dataset.id); };
  const maj = () => {
    const ov = S.etat.overlay, r = S.etat.reglages;
    $('#oov').innerHTML = ov.visible ? ic('x') + "Fermer l'overlay" : ic('layers') + "Lancer l'overlay";
    $('#opause').innerHTML = ov.pause ? ic('play') + 'Reprendre' : ic('pause') + 'Pause';
    const z = x => x ? `${x.colonnes}×${x.lignes}` : 'non calibrée';
    $('#ozones').innerHTML = r.zone_donne ? `Je donne ${z(r.zone_donne)} · je reçois ${z(r.zone_recoit)}` : '<span class="etat-att">Pas encore calibrées : ouvre un trade dans Roblox puis Ctrl+Maj+K</span>';
    live();
  };
  const live = () => {
    $('#oap').innerHTML = bandeauHTML(S.trade);
    const t = S.trade;
    const ligne = c => `<div class="ligne-r" data-id="${c.id}" style="cursor:pointer"><div style="display:flex;align-items:center;gap:10px;min-width:0">${img(c.asset)}<div style="min-width:0"><div class="t" style="${c.nom ? '' : 'color:var(--amber)'}">${c.q > 1 ? c.q + '× ' : ''}${esc(c.nom || 'Inconnu')}</div>
      <div class="s ${c.douteux ? 'etat-att' : 'v-' + base(c.variante)}">${c.nom ? NOMVAR[c.variante] : ''}${c.douteux ? ' · à vérifier' : ''} · confiance ${Math.round(c.conf * 100)} %</div></div></div>
      <div style="display:flex;align-items:center;gap:14px">${c.nom ? (d => `<div class="dem-cellule">${jaugeDem(d)}<span style="color:${coulDem(d)}">${d > 0 ? fr(d, 1) : '–'}</span></div>`)((trouver(c.nom, c.variante) || {}).dem || 0) : ''}<b>${c.valeur ? court(c.valeur * c.q) : '?'}</b></div></div>`;
    const pleines = t ? t.donne.concat(t.recoit).filter(c => !c.vide) : [];
    $('#olive').innerHTML = pleines.length
      ? `<div class="sous" style="margin:0 0 6px">Tu donnes</div>${t.donne.filter(c => !c.vide).map(ligne).join('') || '<div class="s">rien</div>'}<div class="sous" style="margin:14px 0 6px">Tu reçois</div>${t.recoit.filter(c => !c.vide).map(ligne).join('') || '<div class="s">rien</div>'}`
      : `<div class="sous" style="margin:0">Aucun pet détecté pour l'instant. Ouvre un trade dans Roblox avec l'overlay lancé.</div>`;
    $$('#olive img').forEach(i => { i.style.cssText = 'width:34px;height:34px;border-radius:8px;flex:none'; });
  };
  maj();
  majPageCourante = maj;
  S.surTrade = live;
}

// ---------- Paramètres
const ACCENTS = { bleu: ['#4f96ff', '#6aa7ff'], rose: ['#ff5fa2', '#ff8cc0'], vert: ['#3fc98a', '#62d9a2'], violet: ['#9b7bff', '#b39cff'], orange: ['#ff9a3d', '#ffb26b'] };
function appliquerAccent(nom) {
  const a = ACCENTS[nom] || ACCENTS.bleu, r = document.documentElement.style;
  r.setProperty('--accent', a[0]); r.setProperty('--accent-2', a[1]);
  r.setProperty('--accent-tint', a[0] + '24');
}
appliquerAccent(localStorage.getItem('accent') || 'bleu');

const SECTIONS = [['compte', 'user', 'Compte'], ['general', 'sliders', 'Général'], ['overlay', 'layers', 'Overlay'], ['detection', 'cpu', 'Détection'],
  ['donnees', 'db', 'Données'], ['raccourcis', 'key', 'Raccourcis'], ['apropos', 'info', 'À propos']];

function pageParametres(el, section) {
  section = SECTIONS.some(s => s[0] === section) ? section : 'compte';
  el.innerHTML = `<div class="entete"><div><h1>Paramètres<i>.</i></h1><div class="sous">Compte, overlay, détection, données et apparence</div></div></div>
    <div class="parametres"><nav class="sous-nav">${SECTIONS.map(s => `<a href="#parametres/${s[0]}" class="${s[0] === section ? 'on' : ''}">${ic(s[1])}${s[2]}</a>`).join('')}</nav>
    <div class="sec" id="psec"></div></div>`;
  const z = $('#psec');
  const bascule = (cle, titre, sous) => `<div class="ligne-r"><div class="bascule" data-b="${cle}"><i></i><div><div class="t">${titre}</div><div class="s">${sous}</div></div></div></div>`;
  const segment = (cle, titre, sous, opts) => `<div class="ligne-r"><div><div class="t">${titre}</div><div class="s">${sous}</div></div><div class="segment" data-r="${cle}">${opts.map(o => `<button data-v="${o[0]}">${o[1]}</button>`).join('')}</div></div>`;
  const brancher = () => {
    $$('.segment[data-r]', z).forEach(s => s.onclick = e => {
      const b = e.target.closest('button'); if (!b) return;
      api('reglages', 'PATCH', { [s.dataset.r]: parseFloat(b.dataset.v) }).then(r => { S.etat.reglages = r; maj(); });
    });
    $$('.bascule[data-b]', z).forEach(s => s.onclick = () => {
      api('reglages', 'PATCH', { [s.dataset.b]: !S.etat.reglages[s.dataset.b] }).then(r => { S.etat.reglages = r; maj(); });
    });
  };
  const rendus = {
    compte: () => {
      const c = S.etat.compte;
      if (!c) return `<div class="panneau"><h2>${ic('user')}Lier ton compte Roblox</h2>
        <div class="sous" style="margin:0 0 14px">Entre ton pseudo Roblox : Bulle récupère tes données <b>publiques</b> sur bgsi.io (avatar, rang, value, pets, historique). Aucun mot de passe n'est demandé.</div>
        <div class="barre"><label class="champ">${ic('user')}<input id="cpseudo" placeholder="Ton pseudo Roblox (ex. Builderman)" autocomplete="off"></label><button class="bouton primaire" id="clier">${ic('check')}Lier</button></div>
        <div id="cerreur" class="sous" style="color:var(--red)"></div></div>` + connexionBgsi();
      return `<div class="panneau compte"><div class="compte-tete">${avatarHTML(72)}<div><h2 style="margin:0">${esc(c.display_name || c.username)}</h2>
          <div class="sous" style="margin-top:4px">@${esc(c.username)} · ID Roblox ${esc(c.user_id)}${c.sur_bgsi ? '' : ' · <span class="etat-att">pas encore sur bgsi.io</span>'}</div></div>
          <div class="actions-r" style="margin:0 0 0 auto"><button class="bouton" id="cact">${ic('refresh')}Actualiser</button><button class="bouton danger" id="cdel">${ic('x')}Délier</button></div></div>
        ${c.sur_bgsi ? `<div class="stats" style="margin:18px 0 0"><div class="stat"><div class="l">Rang bgsi.io</div><div class="n">#${c.rank || '—'}</div></div>
          <div class="stat"><div class="l">Value</div><div class="n">${court(c.inventory_value)}</div></div>
          <div class="stat"><div class="l">Pets</div><div class="n">${(c.pet_quantity || 0).toLocaleString('fr-FR')}</div></div>
          <div class="stat"><div class="l">Œufs ouverts</div><div class="n">${court(c.hatches || 0)}</div></div></div>`
          : `<div class="info" style="margin:16px 0 0">${ic('info')}bgsi.io n'a pas encore de données de jeu pour ce compte (elles apparaissent quand le joueur est suivi par le site).</div>`}
        <div class="ligne-r" style="margin-top:12px"><div><div class="t">Importer mes pets</div><div class="s">${c.nb_pets_bgsi} type(s) de pets publics sur bgsi.io → inventaire de Bulle</div></div>
          <div class="actions-r" style="margin:0"><button class="bouton" data-imp="fusionner" ${c.nb_pets_bgsi ? '' : 'disabled'}>Fusionner</button><button class="bouton primaire" data-imp="remplacer" ${c.nb_pets_bgsi ? '' : 'disabled'}>Remplacer</button></div></div>
        <div class="ligne-r"><div><div class="t">Mis à jour</div><div class="s">${c.maj ? depuis(c.maj) : '—'} · automatiquement avec les values (au plus toutes les 6 h)</div></div>
          <button class="bouton petit" id="cprofil">${ic('ext')}Mon profil sur bgsi.io</button></div></div>` + connexionBgsi();
    },
    general: () => `<div class="panneau"><h2>${ic('sliders')}Général</h2>
        ${bascule('demarrage', 'Lancer avec Windows', 'Démarre discrètement dans la zone de notification, raccourcis prêts')}
        <div class="ligne-r"><div><div class="t">Couleur d'accent</div><div class="s">Boutons, liens et sélection</div></div><div class="couleurs">${Object.keys(ACCENTS).map(k => `<button data-acc="${k}" style="background:${ACCENTS[k][0]}" class="${(localStorage.getItem('accent') || 'bleu') === k ? 'on' : ''}" title="${k}"></button>`).join('')}</div></div>
        <div class="ligne-r"><div><div class="t">Guide de démarrage</div><div class="s">Les étapes pour bien commencer</div></div><button class="bouton petit" id="pguide">${ic('info')}Revoir le guide</button></div>
        <div class="ligne-r"><div><div class="t">Mini-menu</div><div class="s">Clique sur l'icône Bulle près de l'horloge pour ouvrir le menu rapide</div></div></div></div>`,
    overlay: () => `<div class="panneau"><h2>${ic('layers')}Overlay</h2>
        ${segment('intervalle_scan', 'Fréquence du scan', 'Plus rapide = plus réactif', [[250, '250 ms'], [500, '500 ms'], [1000, '1 s']])}
        ${segment('seuil_equitable', 'Trade équitable à', 'Écart en dessous duquel le trade est « équitable »', [[2, '±2 %'], [5, '±5 %'], [10, '±10 %']])}
        ${segment('seuil_confiance', 'Signaler si confiance <', 'En dessous, la case passe en orange', [[0.5, '50 %'], [0.6, '60 %'], [0.7, '70 %']])}
        ${bascule('marqueurs', 'Value sur chaque case en jeu', 'Petites étiquettes posées sur les pets')}
        ${bascule('ponderation_demande', 'Pondérer par la demande', 'Ajuste les totaux de ±20 % max selon la demande')}
        <div class="actions-r"><button class="bouton" id="pcal">${ic('target')}Calibrer les zones</button><button class="bouton" id="precal">${ic('refresh')}Recentrer le bandeau</button></div></div>`,
    detection: () => { const d = S.etat.detection; return `<div class="panneau"><h2>${ic('cpu')}Détection d'images</h2>
        <div class="ligne-r"><div><div class="t">État</div><div class="s">${d.pret ? `<span class="etat-ok">Prête</span> · ${d.nombre.toLocaleString('fr-FR')} icônes reconnaissables` : '<span class="etat-att">' + (d.preparation ? 'Préparation…' : 'Inactive') + '</span>'}</div></div></div>
        <div class="ligne-r"><div><div class="t">Corrections apprises</div><div class="s">${d.appris} modèle(s) ajouté(s) par tes corrections</div></div></div>
        <div class="actions-r"><button class="bouton" id="pauto">${ic('play')}Lancer l'autotest</button><button class="bouton danger" id="poubli">${ic('trash')}Oublier les corrections</button></div><div id="ojour"></div></div>`; },
    donnees: () => { const e = S.etat; return `<div class="panneau"><h2>${ic('db')}Données</h2>
        <div class="ligne-r"><div><div class="t">Value list</div><div class="s">${S.maj ? 'Mise à jour ' + depuis(S.maj) + ' · ' + S.pets.length.toLocaleString('fr-FR') + ' pets' : 'Absente'} · rafraîchie toutes les 12 h</div></div><button class="bouton petit primaire" id="psync">${ic('refresh')}Mettre à jour</button></div>
        <div class="ligne-r"><div><div class="t">Icônes</div><div class="s">${e.iconesManquantes ? e.iconesManquantes + ' manquantes pour la détection' : 'Toutes présentes'}</div></div><button class="bouton petit" id="pico">${ic('download')}Télécharger</button></div>
        <div class="progres"><i id="oprog"></i></div><div class="sous" id="oprogt"></div>
        <div class="ligne-r" style="margin-top:8px"><div><div class="t">Sauvegarde</div><div class="s">Inventaire, historique, favoris et calculateur dans un fichier</div></div>
          <div class="actions-r" style="margin:0"><button class="bouton petit" id="pexp">${ic('download')}Exporter</button><label class="bouton petit">${ic('up')}Importer<input type="file" id="pimp" accept=".json" hidden></label></div></div></div>`; },
    raccourcis: () => `<div class="panneau"><h2>${ic('key')}Raccourcis</h2><div class="raccourcis">
        <kbd>Ctrl + Maj + B</kbd><span>Afficher / masquer l'overlay (partout, même en jeu)</span><kbd>Ctrl + Maj + K</kbd><span>Calibrer les zones de trade</span>
        <kbd>Ctrl + Maj + P</kbd><span>Mettre le scan en pause</span><kbd>Ctrl + Maj + S</kbd><span>Enregistrer le trade affiché</span>
        <kbd>1 … 7</kbd><span>Changer de page dans l'app</span><kbd>/</kbd><span>Chercher dans la page</span><kbd>Ctrl + K</kbd><span>Trouver n'importe quel pet</span></div></div>`,
    apropos: () => `<div class="panneau apropos"><img src="favicon.png"><div><h2 style="margin:0">Bulle <span class="sous">${esc(S.etat.reglages.version || '')}</span></h2>
        <div class="sous" style="margin-top:6px;line-height:1.6">Values, inventaire, calculateur et overlay de trade pour Bubble Gum Simulator Infinity.<br>
        Values et données publiques des joueurs : <span class="lien" id="pbgsi">bgsi.io</span> (Bulle n'est pas affilié à bgsi.io ni à Roblox).<br>
        Icônes des pets : CDN Roblox. Icônes de l'interface : Phosphor Icons (licence MIT, © Phosphor Icons). Tout tourne sur ton PC ; seules les requêtes vers bgsi.io et Roblox sortent.</div></div></div>`
  };
  function connexionBgsi() {
    return `<div class="panneau" style="margin-top:14px"><h2>${ic('ext')}Se connecter sur bgsi.io</h2>
      <div class="sous" style="margin:0 0 14px;line-height:1.6">Pour utiliser les fonctions du site qui demandent une connexion (chat, offres, profil), connecte-toi sur bgsi.io avec Roblox.
      La page de connexion officielle s'ouvre dans une fenêtre dédiée qui garde ta session. Bulle n'a jamais accès à cette session ni à ton mot de passe.</div>
      <button class="bouton" id="cbgsi"><svg class="logo-roblox" viewBox="0 0 24 24"><rect x="4" y="4" width="16" height="16" rx="2" transform="rotate(12 12 12)"/><rect x="10" y="10" width="4" height="4" transform="rotate(12 12 12)"/></svg>Se connecter avec Roblox sur bgsi.io</button></div>`;
  }
  const maj = () => {
    z.innerHTML = rendus[section]();
    const r = S.etat.reglages;
    $$('.segment[data-r]', z).forEach(s => $$('button', s).forEach(b => b.classList.toggle('on', Math.abs(parseFloat(b.dataset.v) - r[s.dataset.r]) < 1e-6)));
    $$('.bascule[data-b]', z).forEach(s => s.classList.toggle('on', !!r[s.dataset.b]));
    brancher();
    const on = (id, f) => { const b = $('#' + id); if (b) b.onclick = f; };
    on('clier', () => {
      const p = $('#cpseudo').value.trim(); if (!p) return;
      $('#clier').disabled = true; $('#cerreur').textContent = '';
      api('compte/lier', 'POST', { pseudo: p }).then(c => { S.compteComplet = null; toast('Compte lié : ' + (c.display_name || c.username), 'user'); return rechargerEtat(); })
        .catch(err => { const z2 = $('#cerreur'); if (z2) z2.textContent = err.message; })
        .finally(() => { const b = $('#clier'); if (b) b.disabled = false; });
    });
    const pseudo = $('#cpseudo'); if (pseudo) pseudo.onkeydown = e => { if (e.key === 'Enter') $('#clier').click(); };
    on('cact', () => { toast('Actualisation du compte…', 'refresh'); api('compte/actualiser', 'POST', {}).then(() => { S.compteComplet = null; rechargerEtat(); }); });
    on('cdel', () => { const avant = S.etat.compte; api('compte/delier', 'POST', {}).then(() => { S.compteComplet = null; toast('Compte délié', 'x'); rechargerEtat(); }); });
    on('cprofil', () => action('bgsi', { chemin: 'players?search=' + encodeURIComponent(S.etat.compte.username) }));
    on('cbgsi', () => action('bgsiConnexion'));
    on('pbgsi', () => action('bgsi', { chemin: '' }));
    $$('[data-imp]', z).forEach(b => b.onclick = () => {
      const avant = S.etat.inventaire.slice();
      api('compte/importer', 'POST', { mode: b.dataset.imp }).then(r => { toast(r.nombre + ' type(s) de pets importés', 'box', () => { S.etat.inventaire = avant; sauverInventaire(); }); rechargerEtat(); });
    });
    $$('[data-acc]', z).forEach(b => b.onclick = () => { localStorage.setItem('accent', b.dataset.acc); appliquerAccent(b.dataset.acc); maj(); });
    on('pguide', () => { localStorage.removeItem('bienvenue'); bienvenue(); });
    on('pcal', () => action('calibrer'));
    on('precal', () => { action('recalerBandeau'); toast('Bandeau remis en haut au centre', 'check'); });
    on('pauto', () => { action('autotest'); $('#ojour').innerHTML = '<div class="journal">Autotest en cours sur 40 écrans de trade synthétiques…</div>'; });
    on('poubli', () => { if (confirm('Oublier toutes les corrections apprises ?')) action('oublier'); });
    on('psync', () => action('sync'));
    on('pico', () => action('icones'));
    on('pexp', () => {
      const e = S.etat, d = { app: 'Bulle', version: e.reglages.version, date: new Date().toISOString(), inventaire: e.inventaire, historique: e.historique, favoris: e.favoris, calc: e.calc };
      const a = document.createElement('a');
      a.href = URL.createObjectURL(new Blob([JSON.stringify(d, null, 2)], { type: 'application/json' }));
      a.download = 'bulle-sauvegarde-' + new Date().toISOString().slice(0, 10) + '.json'; a.click();
    });
    const imp = $('#pimp');
    if (imp) imp.onchange = async () => {
      try {
        const d = JSON.parse(await imp.files[0].text());
        if (!Array.isArray(d.inventaire)) throw new Error('fichier non reconnu');
        await api('inventaire', 'PUT', d.inventaire); await api('historique', 'PUT', d.historique || []);
        await api('favoris', 'PUT', d.favoris || []); if (d.calc) await api('calc', 'PUT', d.calc);
        toast('Sauvegarde restaurée', 'check'); rechargerEtat();
      } catch (err) { toast('Import impossible : ' + err.message, 'alert'); }
    };
  };
  maj();
  majPageCourante = () => { if (!z.contains(document.activeElement) || document.activeElement.tagName !== 'INPUT') maj(); };
}

// ---------------------------------------------------------------- correction d'une case & revue d'un scan
function corriger(id, ensuite) {
  const c = (S.trade ? S.trade.donne.concat(S.trade.recoit) : []).concat(S.scan || []).find(x => x.id === id);
  const entete = `<div class="capture"><img src="/api/case/${id}.png?jeton=${JETON}" onerror="this.style.visibility='hidden'">
    <div><div class="t" style="font-weight:700">Ce que la détection a vu</div><div class="sous" style="margin-top:4px">${c && c.nom ? 'Lu : ' + esc((c.variante !== 'normal' ? NOMVAR[c.variante] + ' ' : '') + c.nom) + ' · confiance ' + Math.round(c.conf * 100) + ' %' : 'Non reconnu'}<br>Choisis le bon pet : la correction sera apprise. Pour un XL, active « XL » puis choisis.</div></div></div>`;
  choisir('Corriger la détection', (e, q) => {
    const corps = e ? { id, nom: e.nom, variante: e.var, q } : { id, vide: true };
    api('corriger', 'POST', corps).then(() => { toast('Correction enregistrée et apprise'); if (ensuite) ensuite(e, q); });
  }, { unique: true, vide: true, entete, suggestions: c ? c.top : [] });
}

function revueScan(cases) {
  S.scan = cases;
  const m = modale('Résultat du scan', '<div class="info">' + ic('info') + 'Clique sur une case pour la corriger. Les cases orange sont à vérifier.</div><div class="grille" id="rg"></div>',
    `<button class="bouton" data-a="annuler">Annuler</button><button class="bouton primaire" data-a="ok"></button>`, true);
  const rendre = () => {
    $('#rg', m).innerHTML = cases.map((c, i) => `<div class="carte" data-id="${c.id}" style="animation-delay:${i * 20}ms;${c.douteux ? 'border-color:rgba(244,184,94,.5)' : ''}"><div class="img"><img src="/api/case/${c.id}.png?jeton=${JETON}" style="object-fit:contain">
      <span class="badge" style="padding:2px">${img(c.asset).replace('<img', '<img style="width:30px;height:30px;border-radius:5px"')}</span></div>
      <div class="nom" style="${c.nom ? '' : 'color:var(--amber)'}">${esc(c.vide ? 'Ignorée' : c.nom || 'Inconnu')}</div>
      <div class="bas"><span class="var v-${base(c.variante)}">${c.nom ? NOMVAR[c.variante] : ''}</span><span class="dem" style="color:${c.douteux ? 'var(--amber)' : 'var(--muted)'}">${Math.round(c.conf * 100)} %</span></div></div>`).join('');
    const n = cases.filter(c => !c.vide && c.nom).length;
    m.querySelector('[data-a="ok"]').innerHTML = ic('plus') + 'Ajouter ' + n + ' pet' + (n > 1 ? 's' : '') + " à l'inventaire";
  };
  $('#rg', m).onclick = e => {
    const el = e.target.closest('[data-id]'); if (!el) return;
    const c = cases.find(x => x.id === el.dataset.id);
    corriger(c.id, (en) => { if (en) { c.nom = en.nom; c.variante = en.var; c.asset = en.asset; c.vide = false; c.douteux = false; c.conf = 1; } else c.vide = true; rendre(); });
  };
  m.querySelector('.pied').onclick = e => {
    const b = e.target.closest('[data-a]'); if (!b) return;
    if (b.dataset.a === 'ok') {
      cases.filter(c => !c.vide && c.nom).forEach(c => ajouterLigne(S.etat.inventaire, c.nom, c.variante, 1));
      sauverInventaire(); toast('Pets ajoutés à l\'inventaire');
    }
    m.fermer();
  };
  rendre();
}

// ---------------------------------------------------------------- en-tête : overlay + recherche
$('#btnOverlay').onclick = () => action('overlay');
function majNav() {
  const ov = S.etat && S.etat.overlay, b = $('#btnOverlay');
  b.classList.toggle('on', !!(ov && ov.visible));
  b.querySelector('.t').textContent = ov && ov.visible ? (ov.pause ? 'Overlay en pause' : 'Overlay actif') : "Lancer l'overlay";
  const c = S.etat && S.etat.compte;
  $('#btnCompte').innerHTML = c ? avatarHTML(34) : `<span class="sans-compte">${ic('user')}</span>`;
  $('#btnCompte').title = c ? (c.display_name || c.username) + ' · compte' : 'Lier mon compte Roblox';
}
const rechercheGlobale = () => choisir('Rechercher un pet', e => fiche(e.nom, e.var), { unique: true });
$('#btnRecherche').onclick = rechercheGlobale;
// Clavier : Ctrl+K recherche, 1 à 5 change de page, « / » va au champ de recherche de la page
document.addEventListener('keydown', e => {
  if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === 'k') { e.preventDefault(); rechercheGlobale(); return; }
  const saisie = /INPUT|TEXTAREA/.test(document.activeElement.tagName);
  if (saisie || e.ctrlKey || e.altKey || e.metaKey || $('.voile')) return;
  const pages = Object.keys(PAGES);
  if (e.key >= '1' && e.key <= String(pages.length)) { location.hash = pages[+e.key - 1]; e.preventDefault(); }
  if (e.key === '/') { const c = $('#page .champ input'); if (c) { e.preventDefault(); c.focus(); c.select(); } }
});
$$('#liens a').forEach((a, i) => a.title = PAGES[a.dataset.r].titre + ' (touche ' + (i + 1) + ')');

// Filtres et vue mémorisés d'un lancement à l'autre
try { Object.assign(S.f, JSON.parse(localStorage.getItem('filtres') || '{}'), { q: '' }); } catch (e) { }
const memoriserFiltres = () => { try { localStorage.setItem('filtres', JSON.stringify(S.f)); } catch (e) { } };

// Guide du premier lancement
function bienvenue() {
  if (localStorage.getItem('bienvenue')) return;
  const m = modale('Bienvenue dans Bulle', `<div class="guide">
    <div class="etape"><i>1</i><div><b>Les values se mettent à jour toutes seules</b><span>La value list de bgsi.io et les icônes des pets sont téléchargées au premier lancement (une barre bleue montre l'avancement en haut), puis rafraîchies toutes les 12 h.</span></div></div>
    <div class="etape"><i>2</i><div><b>Calibre la fenêtre de trade une fois</b><span>Ouvre un trade dans Roblox puis appuie sur <kbd>Ctrl</kbd> <kbd>Maj</kbd> <kbd>K</kbd> : trace un rectangle autour de tes cases, puis de celles de l'autre joueur.</span></div></div>
    <div class="etape"><i>3</i><div><b>Lance l'overlay pendant tes trades</b><span><kbd>Ctrl</kbd> <kbd>Maj</kbd> <kbd>B</kbd> affiche le bandeau en haut de l'écran : value donnée, value reçue, écart, verdict et demande, en temps réel. Survole-le pour le détail ; clique sur un pet pour corriger la détection.</span></div></div>
    <div class="etape"><i>4</i><div><b>Lie ton compte Roblox</b><span>Dans Paramètres → Compte : ton pseudo suffit (aucun mot de passe). Bulle importe tes pets depuis bgsi.io et trace l'évolution de ta value.</span></div></div>
    <div class="etape"><i>5</i><div><b>Le mini-menu et les raccourcis</b><span>Clique sur l'icône Bulle près de l'horloge pour le menu rapide. Dans l'app : <kbd>1</kbd> à <kbd>8</kbd> pour changer de page, <kbd>/</kbd> pour chercher, <kbd>Ctrl</kbd> <kbd>K</kbd> pour trouver un pet.</span></div></div></div>`,
    `<button class="bouton" data-a="non">Plus tard</button><button class="bouton primaire" data-a="ok">${ic('layers')}Voir l'overlay</button>`);
  localStorage.setItem('bienvenue', '1');
  m.querySelector('.pied').onclick = e => { const b = e.target.closest('[data-a]'); if (!b) return; m.fermer(); if (b.dataset.a === 'ok') location.hash = 'overlay'; };
}

// ---------------------------------------------------------------- temps réel
function progression(p) {
  const n = $('#navProg');
  n.classList.toggle('on', !p.fini);
  n.firstChild.style.width = Math.round(p.valeur * 100) + '%';
  if ($('#oprog')) { $('#oprog').style.width = Math.round(p.valeur * 100) + '%'; $('#oprogt').textContent = p.texte; }
  if (p.fini) toast(p.texte, 'refresh');
}

async function rechargerEtat() { S.etat = await api('etat'); if (S.etat.trade) S.trade = S.etat.trade; majNav(); majPage(); }

function flux() {
  const es = new EventSource('/api/flux?jeton=' + JETON);
  es.addEventListener('trade', e => { S.trade = JSON.parse(e.data); if (S.route === 'overlay' && S.surTrade) S.surTrade(); });
  es.addEventListener('donnees', () => rechargerEtat());
  es.addEventListener('catalogue', async () => { chargerCatalogue(await api('catalogue')); if (S.route === 'values') afficher(); });
  es.addEventListener('progression', e => progression(JSON.parse(e.data)));
  es.addEventListener('statut', e => toast(JSON.parse(e.data).texte, 'info'));
  es.addEventListener('scan', e => revueScan(JSON.parse(e.data).cases));
  es.addEventListener('corriger', e => corriger(JSON.parse(e.data).id));
  es.addEventListener('aller', e => { const a = JSON.parse(e.data); if (a.startsWith('corriger=')) corriger(a.slice(9)); else location.hash = a; });
  es.addEventListener('alertes', e => {
    const l = JSON.parse(e.data).liste;
    const a = l[0];
    toast(l.length + ' value(s) de tes pets ont changé · ' + (a.variante !== 'normal' ? NOMVAR[a.variante] + ' ' : '') + a.nom + ' ' + pct(a.pct), 'bell');
    rechargerEtat();
  });
  es.addEventListener('arnaque', e => {
    const a = JSON.parse(e.data);
    toast('Attention : l\'autre joueur a retiré ' + (a.variante !== 'normal' ? NOMVAR[a.variante] + ' ' : '') + a.nom + ' du trade', 'alert');
  });
  es.addEventListener('autotest', e => { const j = $('#ojour'); if (j) j.innerHTML = '<div class="journal">' + JSON.parse(e.data).lignes.map(esc).join('\n') + '</div>'; });
  es.onopen = () => { if (S.etat) rechargerEtat(); };
}

// ---------------------------------------------------------------- démarrage
(async () => {
  try {
    const [c, e] = await Promise.all([api('catalogue'), api('etat')]);
    chargerCatalogue(c);
    S.etat = e; S.trade = e.trade;
    majNav();
    afficher();
    if (!params.has('apercu')) flux(); // le flux temps réel garde une connexion ouverte : inutile pour une capture
    setTimeout(bienvenue, 600);
  } catch (err) {
    $('#page').innerHTML = `<div class="vide">Impossible de joindre Bulle.<br>Relance l'application (Bulle.exe).<br><span style="color:var(--faint)">${esc(err.message)}</span></div>`;
  }
})();
