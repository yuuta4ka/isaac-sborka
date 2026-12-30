// Скрипт окна. Страницу показывает движок Internet Explorer 11, поэтому здесь старый JavaScript: var и function.
//   Кнопка -> go('команда', 'что') -> window.external.Do -> MainWindow.Do (C#)
//   C# -> state(данные), thumbs(картинки списка), log, progress, busy, page, ask, toast, clearLog
// Страница ничего не помнит сама: всё, что она показывает, приходит в state (собирает PageState.cs).
var W = 820, H = 790;          // размер сцены, под который свёрстаны темы
var zoom = 1;
var S = null;                  // последнее состояние
var working = false;
var current = -1;              // открытый мод в каталоге
var CALM = 'pokoj';

window.onerror = function (message, url, line) { try { window.external.ScriptError(message + ' (' + String(url).replace(/^.*\//, '') + ':' + line + ')'); } catch (e) { } return true; };

function $(id) { return document.getElementById(id); }
function go(command, argument) { window.external.Do(command, argument || ''); return false; }
function t(key) { return SLOVA[S ? S.lang : 'ru'][key]; }
function fill(key) { var s = t(key); for (var i = 1; i < arguments.length; i++) s = s.replace('{' + (i - 1) + '}', arguments[i]); return s; }
function text(id, value) { $(id).innerText = value; }
function show(id, yes) { $(id).style.display = yes ? '' : 'none'; }
function make(tag, className, value) { var e = document.createElement(tag); if (className) e.className = className; if (value != null) e.innerText = value; return e; }
function button(value, onclick) { var b = make('input', 'knopa2'); b.type = 'button'; b.value = value; b.onclick = onclick; return b; }
function setClass(name, yes) { var c = (' ' + document.body.className + ' ').replace(' ' + name + ' ', ' '); document.body.className = (c + (yes ? name : '')).replace(/^\s+|\s+$/g, ''); }
function hasClass(name) { return (' ' + document.body.className + ' ').indexOf(' ' + name + ' ') >= 0; }

// --- Размер: сцена всегда закрывает всё окно, лишнее место забирают растяжимые блоки ---
function resize() {
  var w = document.documentElement.clientWidth, h = document.documentElement.clientHeight;
  if (!w || !h) return;
  zoom = Math.min(w / W, h / H);
  var s = $('scena').style;
  s.width = (w / zoom) + 'px'; s.height = (h / zoom) + 'px';
  s.msTransform = s.transform = 'scale(' + zoom + ')';
}
window.onresize = resize;

// --- Темы и страницы ---
var THEMES = ['pokoj', 'kolhoz', 'win95', 'kosmos'];
function applyTheme(name) {
  if (!$('m-' + name)) name = CALM;
  for (var i = 0; i < THEMES.length; i++) { setClass(THEMES[i], THEMES[i] == name); pick($('tm-' + THEMES[i]), THEMES[i] == name); }
  // Блоки одни на все темы, у каждой темы свои места для них: <div data-b="имя">
  var places = $('m-' + name).getElementsByTagName('div');
  for (i = 0; i < places.length; i++) { var b = places[i].getAttribute('data-b'); if (b && $('b-' + b).parentNode != places[i]) places[i].appendChild($('b-' + b)); }
  playCaption(); winterLook(); resize();
}
function pick(radio, yes) { radio.checked = yes; radio.parentNode.className = yes ? 'vybr' : ''; }
function settings() { setClass('nastr', !hasClass('nastr')); return false; }   // вид и язык в спокойной теме
document.onclick = function (e) { e = e || window.event; for (var x = e.target; x; x = x.parentNode) if (x.id == 'pk-shest' || x.id == 'pk-nastr') return; setClass('nastr', false); };
function chooseTheme(name) { S.theme = name; applyTheme(name); go('theme', name); }
var PAGES = ['home', 'mods', 'friends', 'manual', 'repair', 'admin', 'setup'];
function page(id) {
  if (id == 'settings') { page('home'); return settings(); }   // так снимает testy/snimok.ps1
  for (var i = 0; i < PAGES.length; i++) { setClass('s-' + PAGES[i], PAGES[i] == id); if ($('a-' + PAGES[i])) $('a-' + PAGES[i]).className = PAGES[i] == id ? 'tut' : ''; }
  if (id == 'mods' && S && S.mods.length) openMod(current < 0 ? 0 : current);
  return false;
}
function playCaption() { if (!working) $('igrat').value = t(S && S.theme != CALM ? 'playLoud' : 'play'); }

// --- Ход работы ---
var LOGS = ['log', 'log2', 'log3'];
function log(kind, value) {
  setClass('est-hod', true);
  for (var i = 0; i < LOGS.length; i++) { var l = $(LOGS[i]); l.appendChild(make('div', kind, value)); l.scrollTop = l.scrollHeight; }
}
function clearLog() { for (var i = 0; i < LOGS.length; i++) $(LOGS[i]).innerHTML = ''; }
function progress(percent, value) { $('pol').style.width = percent + '%'; text('polt', value); setClass('est-hod', true); }
function busy(yes, caption) {
  working = yes;
  setClass('rabota', yes);
  var all = document.getElementsByTagName('input');
  for (var i = 0; i < all.length; i++) if (all[i].type == 'button' && !all[i].getAttribute('data-free')) all[i].disabled = yes;
  if (yes) $('igrat').value = caption; else playCaption();
}

// --- Всё, что пришло из программы ---
function state(json) {
  var old = S; S = JSON.parse(json);
  if (!old || old.lang != S.lang) translate();
  if (!old || old.theme != S.theme) applyTheme(S.theme);
  if (!old || old.winter != S.winter) winterLook();
  playCaption();
  show('a-admin', S.owner);
  text('stat', S.status);
  text('v-build', S.build || t('none')); text('v-published', S.published || '?'); text('v-launcher', S.launcher); text('v-launcher2', S.launcher); text('v-build2', S.build); text('v-last', S.published || t('notYet'));
  text('v-number', S.number || t('noNumberShort')); text('nomer', S.number); show('nomer', !!S.number);
  sortFriends(); var friend = S.friendsOn && S.friends[0];
  text('nomer-t', S.expected && S.expected != S.number ? fill('numberExpected', S.expected) : !S.number ? t('noNumber') : S.expected ? t('numberSame') : friend ? '' : t('numberHint'));
  text('v-friend', friend ? friend.nick + ': ' + t(!friend.number ? 'noBuild' : friend.same ? 'same' : 'differs') + (friend.online ? ', ' + t('online') : '') : '');
  $('v-friend').className = !friend || !friend.number ? '' : friend.same ? 'sovpalo' : 'raznye';
  counter(S.counter);
  show('b-vnimanie', S.tips.length > 0); setClass('est-sovet', S.tips.length > 0); text('sovety', S.tips.join('\n'));
  if (!old || old.news != S.news || old.lang != S.lang) news(S.news);
  if (!old || old.manual != S.manual) manual(S.manual);
  catalog(); friends();
}
function translate() {
  document.title = 'Isaac Launcher';
  var all = document.getElementsByTagName('*'), i, k;
  for (i = 0; i < all.length; i++) {
    if (k = all[i].getAttribute('data-t')) { if (all[i].tagName == 'INPUT') all[i].value = t(k); else all[i].innerText = t(k); }
    if (all[i].getAttribute('data-en') != null) all[i].src = all[i].src.replace(/(-en)?\.(png|gif)$/, (S.lang == 'en' ? '-en.' : '.') + '$2');   // картинки с надписями
    if (k = all[i].getAttribute('data-p')) all[i].setAttribute('placeholder', t(k));
  }
  pick($('ya-ru'), S.lang == 'ru'); pick($('ya-en'), S.lang == 'en');
  setClass('en', S.lang == 'en');
}
// Друзья по порядку: сначала те, кто в сети, среди них с такими же модами. Первого показываем и на главной.
function sortFriends() {
  function rank(f) { return (f.online ? 4 : 0) + (f.same ? 2 : 0) + (f.number ? 1 : 0); }
  S.friends.sort(function (a, b) { return rank(b) - rank(a) || (a.nick < b.nick ? -1 : 1); });
}
function counter(n) {
  n = ('000000' + n).slice(-6); var h = $('cifry'); if (h.title == n) return; h.title = n; h.innerHTML = '';
  for (var i = 0; i < n.length; i++) { var m = make('img'); m.src = 'd' + n.charAt(i) + '.png'; m.width = 17; m.height = 26; h.appendChild(m); }
}

// Новости: строки "дата|текст"
function news(value) {
  var lines = value.split('\n'), h = $('news'), n = 0; h.innerHTML = '';
  for (var i = 0; i < lines.length; i++) {
    var k = lines[i].indexOf('|'); if (k < 0) continue;
    var d = make('div', 'nn'); d.appendChild(make('b', '', lines[i].substr(0, k)));
    if (n++ < 2) { var im = make('img', 'new'); im.src = 'new.gif'; d.appendChild(im); }
    d.appendChild(make('span', '', lines[i].substr(k + 1).replace('\r', ''))); h.appendChild(d);
  }
  if (!n) h.innerText = t('noNews');
}

// Инструкция: строки файла собираются в абзацы. ЗАГОЛОВОК заглавными, "- " пункт, остальное текст.
function manual(value) {
  var lines = value.replace(/\r/g, '').split('\n'), h = $('t-instr'), p = null; h.innerHTML = '';
  if (!value) { h.innerText = t('noBuildYet'); return; }
  for (var i = 0; i < lines.length; i++) {
    var l = lines[i].replace(/\s+$/, ''), c = l.replace(/^\s+/, '');
    if (!c) { p = null; continue; }
    if (l.charAt(0) != ' ') { h.appendChild(make(i == 0 || /^[^a-zа-яё]*$/.test(l.replace(/\(.*\)/g, '').replace(/v[\d.]+/, '')) ? 'h3' : 'p', '', l)); p = null; }
    else if (/^(-|\d+\.) /.test(c)) { p = make('div', 'pt', c.replace(/^- /, '\u2022 ')); h.appendChild(p); }
    else if (!p || /^[A-ZА-ЯЁ][a-zа-яё]+: +/.test(c)) { p = make('p', '', c.replace(/ {2,}/g, ' ')); h.appendChild(p); }
    else p.innerText = p.innerText + ' ' + c;
  }
}

// --- Каталог модов ---
var rows = [], drawnCatalog = '';
function catalog() {
  var on = 0, i, key = S.lang; for (i = 0; i < S.mods.length; i++) { if (S.mods[i].on) on++; key += S.mods[i].id + S.mods[i].title; }
  text('m-skolko', S.mods.length ? fill('modsOn', on, S.mods.length) : '');
  if (key != drawnCatalog) drawCatalog(key);
  for (i = 0; i < rows.length; i++) { var m = S.mods[rows[i].index]; rows[i].tick.className = 'galka' + (m.on ? ' da' : '') + (m.locked ? ' vsegda' : ''); rows[i].tick.innerText = m.on ? '\u2714' : ''; rows[i].name.className = m.skipped ? 'propusk' : m.on ? '' : 'net'; }
  if (current >= rows.length) current = rows.length - 1;
  if (hasClass('s-mods') && rows.length) openMod(Math.max(0, current));
}
function drawCatalog(key) {
  drawnCatalog = key; rows = [];
  var h = $('m-spisok'), groups = [], byName = {}, i, j; h.innerHTML = '';
  if (!S.mods.length) { h.innerText = t('noBuildYet'); return; }
  for (i = 0; i < S.mods.length; i++) { var s = S.mods[i].section; if (!byName[s]) { byName[s] = []; groups.push(s); } byName[s].push(i); }
  var order = groups.slice();
  // Добавленные пользователем и свои моды сборки наверху
  groups.sort(function (a, b) { return rank(a) - rank(b); });
  function rank(name) { var m = S.mods[byName[name][0]]; return m.added ? 0 : /^sborka/.test(m.id) ? 1 : 2 + order.indexOf(name); }
  for (i = 0; i < groups.length; i++) {
    h.appendChild(make('b', '', groups[i]));
    for (j = 0; j < byName[groups[i]].length; j++) h.appendChild(modRow(byName[groups[i]][j]));
  }
}
function modRow(index) {
  var n = rows.length, a = make('a'), tick = make('i'), mini = make('u', 'mini'), name = make('span', '', S.mods[index].title);
  tick.onclick = function (e) { (e || window.event).cancelBubble = true; openMod(n); if (!working) go('mod', S.mods[index].id); return false; };
  a.onclick = function () { return openMod(n); };
  a.onmouseover = function () { preload(n); };   // пока мышка едет к моду, его картинка уже грузится
  a.appendChild(tick); a.appendChild(mini); a.appendChild(name);
  rows.push({ index: index, a: a, tick: tick, mini: mini, name: name });
  small(rows[n]);
  return a;
}
// Маленькие картинки списка приходят вместе со сборкой (KARTINKI.txt, строки "номер|data:...|адрес"), поэтому видны сразу.
// Для модов, которые добавил игрок, уменьшенную картинку отдаёт сам Steam.
var minis = {};
function thumbs(value) {
  var lines = value.replace(/\r/g, '').split('\n'), i, k; minis = {};
  for (i = 0; i < lines.length; i++) { k = lines[i].indexOf('|'); if (k > 0 && lines[i].substr(k + 1, 11) == 'data:image/') minis[lines[i].substr(0, k)] = lines[i].split('|')[1]; }
  for (i = 0; i < rows.length; i++) small(rows[i]);
}
function miniUrl(m) {
  var u = pictureUrl(m.picture);
  return minis[m.id] || (u.indexOf('https:') ? u : u && u.split('?')[0] + '?imw=80&imh=80&ima=fit&impolicy=Letterbox&letterbox=false');
}
function small(row) { var u = miniUrl(S.mods[row.index]); row.mini.style.backgroundImage = u ? 'url("' + u + '")' : ''; }
function openMod(n) {
  if (!rows.length) return false;
  n = (n + rows.length) % rows.length;
  if (rows[current]) rows[current].a.className = '';
  var changed = shown != S.mods[rows[n].index].id; current = n;
  var r = rows[n], m = S.mods[r.index], list = $('m-spisok'); r.a.className = 'vyb';
  if (r.a.offsetTop < list.scrollTop || r.a.offsetTop > list.scrollTop + list.clientHeight - 24) list.scrollTop = r.a.offsetTop - 60;
  text('m-imya', m.title); text('m-razdel', S.theme == CALM ? m.section : m.section + ', ' + fill('modOf', n + 1, rows.length));
  text('m-opis', m.about);
  $('m-ocenka').className = m.added || m.skipped ? 'risk-' + (m.skipped ? 'red' : m.risk) : '';
  text('m-ocenka', m.skipped ? t('modSkipped') : !m.added ? (m.locked ? t('modLocked') : '') : !m.risk ? t('riskUnknown') : t(m.risk == 'red' ? 'riskRed' : m.risk == 'yellow' ? 'riskYellow' : 'riskGreen') + ': ' + m.why + '.');
  show('m-steam', /^\d+$/.test(m.id)); show('m-ubrat', m.added);
  if (changed) { shown = m.id; $('m-kart').scrollTop = 0; picture(m.picture, m.title, minis[m.id]); preload(n + 1); preload(n - 1); }
  return false;
}
var shown = '';
function removeMod() { if (!working) go('mod', S.mods[rows[current].index].id); return false; }
function addMod() { var f = $('m-ssylka'); if (f.value.replace(/\s/g, '')) { go('mod-add', f.value); f.value = ''; } return false; }

// --- Картинка мода. В старых темах едет сверху вниз, как на модеме, только быстро. В спокойной появляется сразу ---
var photo = null, photoTimer = null, cache = {};
function pictureUrl(url) { return url.indexOf('ui:') == 0 ? url.substr(3).replace('mod-predmet.', S.lang == 'en' ? 'mod-predmet-en.' : 'mod-predmet.') : url.indexOf('https://images.steamusercontent.com/') == 0 ? url : ''; }
function preload(n) { var u = pictureUrl(S.mods[rows[(n + rows.length) % rows.length].index].picture); if (u && !cache[u]) { cache[u] = new Image(); cache[u].src = u; } }
function picture(url, name, mini) {
  clearInterval(photoTimer);
  var box = $('shtora'), im = photo = new Image(); box.innerHTML = ''; box.style.height = '0';
  url = pictureUrl(url); text('foto-a', name); text('foto-s', url ? t('picWait') : t('picNone'));
  $('foto').style.backgroundImage = S.theme == CALM && mini ? 'url("' + mini + '")' : '';   // до большой картинки видна маленькая
  if (!url) return;
  im.onerror = function () { if (photo == im) text('foto-s', t('picFail')); };
  im.onload = function () {
    if (photo != im) return;
    var w = im.naturalWidth || im.width, h = im.naturalHeight || im.height, f = $('foto'), k = Math.min(f.clientWidth / w, f.clientHeight / h);
    if (k > 1) k = Math.min(k, Math.max(1, Math.floor(k)));   // мелкие картинки увеличиваем в целое число раз, точки остаются ровными
    w = Math.round(w * k); h = Math.round(h * k); im.width = w; im.height = h; if (k >= 1) im.className = 'pix';
    box.style.left = Math.round((f.clientWidth - w) / 2) + 'px'; box.style.top = Math.round((f.clientHeight - h) / 2) + 'px'; box.style.width = w + 'px'; box.appendChild(im);
    if (S.theme == CALM) { box.style.height = h + 'px'; $('foto').style.backgroundImage = ''; text('foto-s', ''); return; }
    var y = 0;
    photoTimer = setInterval(function () {
      y = Math.min(h, y + h / 14 * (0.5 + Math.random())); box.style.height = Math.round(y) + 'px';
      if (y >= h) { clearInterval(photoTimer); text('foto-s', t('picDone')); } else text('foto-s', fill('picPart', Math.floor(y * 100 / h), (42 + Math.random() * 14).toFixed(1)));
    }, 40);
  };
  im.src = url;
}

// --- Друзья ---
function friends() {
  // «Поделиться» и «Взять у друга» в спокойной теме есть на главной
  show('d-vse', S.friendsAvailable); show('d-delis', !S.friendsAvailable || S.theme != CALM); show('d-vkl', !S.friendsOn); show('d-est', S.friendsOn); show('d-net', S.friendsOn && !S.friends.length); show('d-beda', !!S.friendsProblem);
  text('d-beda', S.friendsProblem); text('d-kod', S.myCode ? S.myCode.replace(/(.{4})(?=.)/g, '$1-') : '...');
  if (document.activeElement != $('d-imya2')) $('d-imya2').value = S.nick;
  var h = $('d-spisok'); h.innerHTML = '';
  for (var i = 0; i < S.friends.length; i++) h.appendChild(friendRow(S.friends[i]));
}
function friendRow(f) {
  var d = make('div', 'drug'), who = make('div', 'kto'), what = make('div', 'chto');
  who.appendChild(make('i', f.online ? 'ogonek da' : 'ogonek')); who.appendChild(make('b', '', f.nick)); who.appendChild(make('span', '', t(f.online ? 'online' : 'offline')));
  what.innerText = f.number ? f.version + ', ' + f.number + ': ' + t(f.same ? 'same' : 'differs') : t('noBuild'); if (f.number) what.className += f.same ? ' sovpalo' : ' raznye';
  var left = make('div', 'levo'); left.appendChild(who); left.appendChild(what); d.appendChild(left);
  if (f.number && !f.same) d.appendChild(button(t('take'), function () { go('friend-take', f.code); }));
  d.appendChild(button(t('removeFriend'), function () { go('friend-remove', f.code); }));
  return d;
}
function friendsOn() { go('friends-on', $('d-imya').value); }
function addFriend() { var f = $('d-drug'); if (f.value.replace(/\s/g, '')) { go('friend-add', f.value); f.value = ''; } }

// --- Окошко внутри лаунчера. command - что сделать, если ответили «Да»; без него одна кнопка OK ---
var answer = null;
function ask(question, command, argument) {
  text('ok-z', t(command ? 'question' : 'message')); text('ok-t', question); answer = command ? [command, argument] : null;
  var k = $('ok-k'); k.innerHTML = '';
  if (command) { var yes = button(t('yes'), agree); yes.setAttribute('data-free', '1'); k.appendChild(yes); }
  var no = button(t(command ? 'no' : 'ok'), closeAsk); no.setAttribute('data-free', '1'); k.appendChild(no);
  $('ten').style.display = 'flex'; no.focus();
}
function closeAsk() { $('ten').style.display = 'none'; answer = null; return false; }
function agree() { var a = answer; closeAsk(); if (a) go(a[0], a[1]); return false; }

var toastTimer = null;
function toast(value) { text('tost', value); $('tost').style.display = 'block'; clearTimeout(toastTimer); toastTimer = setTimeout(function () { $('tost').style.display = 'none'; }, 3500); }

// Клавиши браузера (обновить, печать, поиск) лаунчеру не нужны, а копировать и вставлять в поля можно.
document.onkeydown = function (e) {
  e = e || window.event; var k = e.keyCode, field = e.target && e.target.tagName == 'INPUT' && e.target.type == 'text';
  if (k == 27 && $('ten').style.display == 'flex') closeAsk();
  if (k == 13 && field) { var f = e.target.getAttribute('data-enter'); if (f) window[f](); return false; }
  if ((e.ctrlKey && !(field && /[ACVXZ]/.test(String.fromCharCode(k)))) || (k >= 112 && k <= 123) || (k == 8 && !field)) return false;
};
document.onmousewheel = function (e) { e = e || window.event; if (e.ctrlKey) return false; };

// --- Новый год: сам приходит 15 декабря и уходит после 14 января (решает MainWindow.IsWinter) ---
var flakes = [], drawnSeason = null;
function winterLook() {
  if (!S) return;
  var calm = S.theme == CALM, i; setClass('zima', S.winter);
  show('ng', S.winter); show('elka', S.winter); show('pk-ng', S.winter);
  if (calm && drawnSeason !== S.winter) { drawnSeason = S.winter; $('pk-risunok').innerHTML = landscape(S.winter); }
  for (i = 0; i < flakes.length; i++) flakes[i].e.parentNode.removeChild(flakes[i].e);
  flakes = [];
  if (!S.winter || S.theme == 'win95') return;
  var home = calm ? $('pk-sneg') : document.body;   // в спокойной теме снег идёт только над пейзажем
  for (i = 0; i < (calm ? 34 : 18); i++) {
    var e = make('div', 'snezhok', calm ? '' : '*'); home.appendChild(e);
    flakes.push({ e: e, x: Math.random(), y: Math.random(), v: calm ? 0.7 + Math.random() * 0.9 : 0.6 + Math.random() * 1.4, f: Math.random() * 6 });
    if (calm) { e.style.width = e.style.height = (2 + Math.random() * 3).toFixed(1) + 'px'; e.style.opacity = (0.3 + Math.random() * 0.5).toFixed(2); }
  }
}
setInterval(function () {
  if (!flakes.length || (S.theme == CALM && !hasClass('s-home') && !hasClass('s-setup'))) return;
  var calm = S.theme == CALM, z = calm ? 1 : zoom, w = (calm ? $('pk-sneg').clientWidth : document.documentElement.clientWidth) - 16 * z, h = (calm ? $('pk-sneg').clientHeight : document.documentElement.clientHeight) - 20 * z;
  for (var i = 0; i < flakes.length; i++) {
    var s = flakes[i]; s.y += s.v / 600; s.f += calm ? 0.02 : 0.05;
    if (s.y > 1) { s.y = 0; s.x = Math.random(); }
    if (!calm) s.e.style.fontSize = Math.round(16 * z) + 'px';
    s.e.style.top = Math.round(s.y * h) + 'px'; s.e.style.left = Math.round(Math.min(w, Math.max(0, s.x * w + Math.sin(s.f) * 12 * z))) + 'px';
  }
}, 50);

// --- Мелочи старых тем: звёздочки за мышкой, мигалка, часы ---
var stars = [], mouseX = 0, mouseY = 0, starIndex = 0;
function oldThings() {
  var colors = ['#FFFF00', '#FF80FF', '#80FFFF', '#80FF80', '#FFFFFF', '#FFA040'], i;
  for (i = 0; i < 6; i++) { var e = make('div', 'sled', '\u2605'); e.style.color = colors[i]; e.style.display = 'none'; document.body.appendChild(e); stars.push(e); }
  document.onmousemove = function (v) {
    v = v || window.event; var x = v.clientX, y = v.clientY;
    if (!S || S.theme == CALM || Math.abs(x - mouseX) + Math.abs(y - mouseY) < 18) return;
    mouseX = x; mouseY = y; var q = stars[starIndex++ % 6];
    if (x > document.documentElement.clientWidth - 40 || y > document.documentElement.clientHeight - 40) { q.style.display = 'none'; return; }
    q.innerText = S.theme == 'win95' ? '\u25E4' : '\u2605'; q.style.fontSize = Math.round(14 * zoom) + 'px'; q.style.left = (x + 12) + 'px'; q.style.top = (y + 12) + 'px'; q.style.display = 'block';
    clearTimeout(q.timer); q.timer = setTimeout(function () { q.style.display = 'none'; }, 500);
  };
  setInterval(function () { var b = $('migalka'); b.style.visibility = S && S.theme != CALM && b.style.visibility != 'hidden' ? 'hidden' : 'visible'; }, 500);
  function clock() { var d = new Date(); text('chasy', d.getHours() + ':' + ('0' + d.getMinutes()).slice(-2)); }
  clock(); setInterval(clock, 5000);
}
window.onload = function () { resize(); oldThings(); window.external.Ready(); };
function saveNick() { go('nick', $('d-imya2').value); $('d-imya2').blur(); }
