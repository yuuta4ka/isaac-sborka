// Листы спокойной темы: где какой лежит, какого размера, бумага под ними и полоса прокрутки.
// Листы занимают всё окно: растёт окно, растут и они. Узкое и высокое окно (класс uzko) раскладывается по-своему: меню сверху, остальное под ним.
var CALM = 'pokoj';
var HOME = ['b-igrat', 'b-celi', 'b-vnimanie', 'b-nomer', 'b-news', 'b-hod', 'pk-menu', 'pk-polka', 'pk-glav'];

function put(id, left, top, width, height) { var s = $(id).style; s.left = left + 'px'; s.top = top + 'px'; s.width = width + 'px'; s.height = height ? height + 'px' : ''; }
function placeSheets() {
  sideColumns();
  for (var i = 0; i < HOME.length; i++) { var s = $(HOME[i]).style; s.left = s.top = s.width = s.height = s.padding = s.fontSize = ''; }
  $('foto').style.height = $('foto').style.width = ''; menuLines(0);
  if (S.theme != CALM || hasClass('s-setup')) return;
  if (hasClass('s-home')) placeHome();
  else if (hasClass('uzko')) $('pk-glav').style.top = $('pk-menu').offsetTop + $('pk-menu').offsetHeight + 'px';
  else menuLines(Math.floor(Math.min(50, ($('m-pokoj').clientHeight - 330) / (S.owner ? 8 : 7))));
  if (!hasClass('s-mods')) return;
  var c = $('m-kart'), f = $('foto').style; f.width = Math.round(c.clientWidth * (hasClass('uzko') ? 0.45 : 1)) + 'px';
  f.height = Math.round(Math.max(120, hasClass('uzko') ? c.clientHeight - 80 : Math.min(c.clientWidth * 0.72, c.clientHeight * 0.52))) + 'px'; placePhoto();
}
// Боковые столбцы старых тем: если блоки не влезли по высоте, столбец сжимается (класс tesno)
function sideColumns() {
  for (var all = document.querySelectorAll('.bok'), i = 0; i < all.length; i++) {
    var b = all[i]; b.className = b.className.replace(' tesno', '');
    if (b.offsetHeight && b.scrollHeight > b.clientHeight + 1) b.className += ' tesno';
  }
}
function placeHome() {
  var w = $('m-pokoj').clientWidth, h = $('m-pokoj').clientHeight, side = 14, gap = 8, top = 104, bottom = h - (!S.goals.gifts ? 16 : S.goals.gifts > GIFTS.length ? 134 : 116);
  var menu, left, right, y, x;   // ширина листов; верх и левый край правого столбца
  if (hasClass('uzko')) {
    var tall = Math.round(Math.min(430, Math.max(290, h * 0.33)));
    placeMenu(side + 6, top, w - 2 * side - 12, tall, true);
    left = right = Math.floor((w - 2 * side - gap) / 2); y = top + tall + 6; x = side + left + gap;
  } else {
    menu = Math.round(Math.min(470, Math.max(300, w * 0.345))); left = right = Math.floor((w - menu) / 2) - side - gap;
    placeMenu(side + left + gap, top, menu, bottom - top, false);
    y = top + 10; bottom -= 6; x = side + left + menu + 2 * gap;
  }
  // Слева цели, под ними совет. Справа номер, под ним новости или ход работы
  put('b-vnimanie', side, y, left); var tip = $('b-vnimanie').offsetHeight; $('b-vnimanie').style.top = bottom - tip + 'px';
  setClass('bez-celej', !S.goals.ok); put('b-celi', side, y, left, S.goals.ok ? bottom - y - (tip ? tip + 2 : 0) : 0); fitGoals();
  put('b-nomer', x, y, right); y += $('b-nomer').offsetHeight + 2;
  put('b-news', x, y, right, bottom - y); put('b-hod', x, y, right, bottom - y);
}
// Лист меню: буквы и промежутки растут вместе с ним. two - пункты в два столбца
function placeMenu(x, y, w, h, two) {
  var n = S.owner ? 7 : 6, lines = two ? Math.ceil(n / 2) : n, play = Math.round(Math.min(66, Math.max(46, w * 0.15))), playLine = Math.round(play * 1.35);
  var line = (h - 74 - playLine) / lines, font = Math.floor(Math.min(line * 0.62, two ? 30 : w / 11.5, 36)); line = Math.floor(Math.min(line, font * 2.2));
  var edge = two ? 74 : Math.max(62, Math.round((w - font * 5.6) / 2) + 6), first = Math.max(34, Math.round((h - playLine - lines * line) / 2));
  put('pk-menu', x, y, w, h); $('pk-menu').style.fontSize = font + 'px'; $('pk-menu').style.padding = first + playLine + 'px 20px 0 ' + edge + 'px';
  menuLines(line);
  put('b-igrat', x, y + first, w); $('b-igrat').style.fontSize = play + 'px'; $('b-igrat').style.padding = '0 0 0 ' + edge + 'px';
}
function menuLines(line) {
  for (var all = $('b-menu').getElementsByTagName('a'), i = 0; i < all.length; i++) all[i].style.lineHeight = line ? line + 'px' : '';
  $('pk-shest').style.lineHeight = line ? line + 'px' : '';
}
// Сколько рассказать про цель, зависит от места: «что делать» целиком, в три строки или совсем без него.
// Если и так не влезло, строки сжимаются (класс tesno), потом пропадают нижние. Оставшееся место расходится между целями.
function fitGoals() {
  var g = $('g-celi'), all = g.children, rows = g.querySelectorAll('.g-cel'), i;
  function over() { return g.scrollHeight - g.clientHeight > 1; }
  function each(f) { for (i = 0; i < rows.length; i++) f(rows[i], rows[i].querySelector('.g-h')); }
  g.className = 'telo';
  for (i = 0; i < all.length; i++) all[i].style.display = '';
  each(function (r, h) { r.style.marginBottom = ''; h.innerText = r.title; h.style.display = ''; });
  if (over()) each(function (r, h) { shorten(h, r.title, 3); });
  if (over()) each(function (r, h) { h.style.display = 'none'; });
  if (over()) g.className = 'telo tesno';
  for (i = all.length - 1; i > 0 && over(); i--) all[i].style.display = 'none';
  if (!rows.length || over()) return;
  var last = null; for (i = 0; i < all.length; i++) if (all[i].offsetHeight) last = all[i];
  if (last.className == 'g-seg') { last.style.display = 'none'; last = last.previousSibling; }   // под словами «На сегодня» ничего не осталось
  var free = g.clientHeight - (last.offsetTop - g.offsetTop) - last.offsetHeight, add = Math.floor(Math.min(30, free / rows.length));
  if (add > 0) each(function (r) { r.style.marginBottom = (g.className == 'telo' ? 14 : 7) + add + 'px'; });   // 14 и 7 - отступы строк из tema-pokoj.css
}
function shorten(e, full, lines) {
  var words = full.split(' '); e.innerText = '\u00A0'; var limit = e.offsetHeight * lines + 2; e.innerText = full;
  while (e.offsetHeight > limit && words.length > 1) { words.pop(); e.innerText = words.join(' ').replace(/[.,:;]+$/, '') + '...'; }
}

// Бумага: под каждый видимый лист программа рисует картинку точно его размера (CalmPictures.MakeSheet)
var NO_SHEET = { 'b-menu': 1, 'b-tema': 1, 'b-igrat': 1 };
function sheets() {
  if (!S) return;
  placeSheets(); bars();
  if (S.theme != CALM || !S.look) return;
  for (var all = document.querySelectorAll('#scena .okno, #scena .list'), i = 0; i < all.length; i++) {
    var e = all[i], w = Math.ceil(e.offsetWidth / 2), h = Math.ceil(e.offsetHeight / 2), size = w + 'x' + h, b = e.firstChild;
    if (!w || NO_SHEET[e.id] || e.getAttribute('data-list') == size) continue;
    if (b.className != 'bumaga') b = e.insertBefore(make('i', 'bumaga'), b);
    e.setAttribute('data-list', size); b.style.backgroundImage = 'url("' + window.external.Sheet(w, h) + '")';
  }
}

// --- Полоса прокрутки: тонкая, на полях листа. Родную движок рисует поверх строк и кнопок, поэтому она спрятана (tema-pokoj.css) ---
var SCROLLS = ['news', 'c-moi', 'c-razdely', 'c-spisok', 'm-spisok', 'm-kart', 'd-telo', 't-instr', 'log', 'log2', 'log3'];
function bars() { for (var i = 0; i < SCROLLS.length; i++) bar($(SCROLLS[i])); }
function bar(e) {
  var b = e.bar, seen = e.clientHeight, yes = S.theme == CALM && seen > 0 && e.scrollHeight > seen + 2;
  if (!b) { if (!yes) return; b = e.bar = makeBar(e); }
  b.style.display = yes ? 'block' : 'none'; if (!yes) return;
  if (b.parentNode != e.offsetParent) e.offsetParent.appendChild(b);
  b.style.left = e.offsetLeft + e.offsetWidth - 1 + 'px'; b.style.top = e.offsetTop + 'px'; b.style.height = seen + 'px';
  b.firstChild.style.height = Math.round(Math.max(40, seen * seen / e.scrollHeight)) + 'px'; moveBar(e);
}
function moveBar(e) { var t = e.bar.firstChild; t.style.top = Math.round(e.scrollTop / Math.max(1, e.scrollHeight - e.clientHeight) * (e.clientHeight - t.offsetHeight)) + 'px'; }
function makeBar(e) {
  var b = make('div', 'begunok'), t = b.appendChild(make('i'));
  function perDot() { return (e.scrollHeight - e.clientHeight) / Math.max(1, e.clientHeight - t.offsetHeight); }   // сколько строк листа на одну точку полосы
  e.onscroll = function () { moveBar(e); };
  b.onmousewheel = function (v) { e.scrollTop -= (v || window.event).wheelDelta / 2; return false; };
  b.onmousedown = function (v) {
    var at = (v.clientY - b.getBoundingClientRect().top) / zoom;
    if (at < t.offsetTop || at > t.offsetTop + t.offsetHeight) e.scrollTop = (at - t.offsetHeight / 2) * perDot();   // нажали мимо бегунка: он прыгает под мышку
    var from = e.scrollTop, y = v.clientY; b.className = 'begunok tyanut';
    function drag(m) { if (!m.buttons) return drop(); e.scrollTop = from + (m.clientY - y) / zoom * perDot(); }
    function drop() { b.className = 'begunok'; document.removeEventListener('mousemove', drag); document.removeEventListener('mouseup', drop); }
    document.addEventListener('mousemove', drag); document.addEventListener('mouseup', drop);
    return false;
  };
  return b;
}
