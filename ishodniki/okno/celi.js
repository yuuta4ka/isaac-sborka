// Страница «Цели», цели на главной и праздник, когда цель выполнена.
// Всё готовое приходит в S.goals (собирает PageState.cs по сохранению игры), страница только рисует. Подарки: podarki.js.
var goalsTabName = 'moi', drawnGoals = '', drawnGroup = '';

function goalsTab(name) {
  goalsTabName = name;
  show('c-moi', name == 'moi'); show('c-vse', name == 'vse'); if (S) bars();
  $('c-k-moi').className = 'knopa2' + (name == 'moi' ? ' nazhata' : ''); $('c-k-vse').className = 'knopa2' + (name == 'vse' ? ' nazhata' : '');
  return false;
}
function goals() {
  var g = S.goals, key = S.lang + JSON.stringify(g), i;
  if (key == drawnGoals) return;
  drawnGoals = key;
  text('c-beda', g.problem); show('c-beda', !g.ok); show('c-verh', g.ok); show('c-telo', g.ok);
  homeGoals(g); giftShelf($('g-ryad'), g.gifts, false, 34); show('b-podarki', g.gifts > 0); giftRow(g.gifts);
  // Три ячейки сохранения, как в игре. Видны и тогда, когда выбранная не читается: можно взять другую
  show('c-yachejki', g.slot > 0); var h = $('c-yachejki'); h.innerHTML = '';
  h.appendChild(make('span', 'podpis', t('goalsSlot'))); for (i = 0; i < g.slots.length; i++) h.appendChild(slotButton(g.slots[i], g.slot));
  if (!g.ok) return;
  text('c-skolko', fill('goalsOpen', g.got, g.total));

  goalRows($('c-vzyato'), g.taken); show('c-podskazka', !g.taken.length);
  show('c-segodnya-z', !g.full); show('c-segodnya', !g.full); goalRows($('c-segodnya'), g.offers);
  text('c-podarki-z', t('gifts') + ': ' + fill('outOf', Math.min(g.gifts, GIFTS.length), GIFTS.length)); giftShelf($('c-podarki'), g.gifts, true, 64);
  show('c-gotovo-z', g.done.length > 0); h = $('c-gotovo'); h.innerHTML = '';
  for (i = 0; i < g.done.length && i < 10; i++) h.appendChild(doneRow(g.done[i]));

  // Все цели: слева разделы, справа открытый раздел
  h = $('c-razdely'); var top = h.scrollTop; h.innerHTML = '';
  for (i = 0; i < g.groups.length; i++) h.appendChild(groupRow(g.groups[i], g.group));
  h.scrollTop = top;
  h = $('c-spisok'); top = drawnGroup == g.group ? h.scrollTop : 0; drawnGroup = g.group;
  goalRows(h, g.list); h.scrollTop = top;
}
function slotButton(s, chosen) {
  var b = freeButton(s.n + ': ' + (!s.exists ? t('slotEmpty') : s.ok ? fill('outOf', s.got, s.total) : t('slotBroken')), function () { go('save-slot', s.n); }, s.n == chosen);
  b.disabled = !s.exists; return b;
}
function freeButton(value, onclick, pressed) { var b = button(value, onclick, true); if (pressed) b.className += ' nazhata'; return b; }
function groupRow(r, chosen) {
  var a = make('a', r.id == chosen ? 'vyb' : ''); a.appendChild(make('span', '', r.name));
  a.appendChild(make('i', '', r.id == 'near' ? r.total : r.done == r.total ? '\u2714' : r.done + '/' + r.total));
  a.onclick = function () { return go('goals-group', r.id); };
  return a;
}
function goalRows(h, list) { h.innerHTML = ''; for (var i = 0; i < list.length; i++) h.appendChild(goalRow(list[i])); }

// Значок из самой игры: вещь, которую откроет цель. Пока его нет (или игра не найдена), на бумажке стоит знак вопроса.
function goalPicture(id) {
  var p = make('div', 'cel-k', S.goals.pictures ? '' : '?');
  if (S.goals.pictures) p.style.backgroundImage = 'url("cel-' + id + '.png")';
  return p;
}
function goalBar(r) {
  var d = make('div', 'cel-p'), line = make('div', 'cel-l'), fillLine = make('div', '');
  fillLine.style.width = Math.round(r.now * 100 / r.target) + '%'; line.appendChild(fillLine); d.appendChild(line); d.appendChild(make('span', '', fill('outOf', r.now, r.target)));
  return d;
}
function note(word, value) { var d = make('div', 'cel-n'); d.appendChild(make('span', '', t(word))); d.appendChild(document.createTextNode(value)); return d; }
function goalRow(r) {
  var d = make('div', 'cel' + (r.done ? ' gotova' : r.first ? ' zakryta' : '')), body = make('div', 'cel-t'), head = make('div', 'cel-z');
  head.appendChild(make('b', '', r.title));
  if (!r.done && !r.taken && r.target == 1) head.appendChild(document.createTextNode(' ')), head.appendChild(make('span', '', t(['level1', 'level2', 'level3', 'level4'][r.level - 1])));
  body.appendChild(head);
  if (!r.done) body.appendChild(make('div', 'cel-h', r.how));
  if (!r.done && r.target > 1) body.appendChild(goalBar(r));
  if (r.left) body.appendChild(note('goalLeft', r.left));
  body.appendChild(note('goalOpens', r.reward));
  if (r.first) body.appendChild(note('goalFirst', r.first));
  d.appendChild(goalPicture(r.id)); d.appendChild(body);
  if (r.done) d.appendChild(make('i', 'cel-g', '\u2714'));
  else if (r.taken) d.appendChild(freeButton(t('goalDrop'), function () { go('goal-drop', r.id); }));
  else if (!r.first) d.appendChild(freeButton(t('goalTake'), function () { go('goal-take', r.id); }));
  return d;
}
function doneRow(r) {
  var d = make('div', 'cel-d'); d.appendChild(make('i', 'cel-g', '\u2714'));
  d.appendChild(make('span', '', r.title + ': ' + r.reward)); d.appendChild(make('font', '', r.day.split('-').reverse().slice(0, 2).join('.')));
  return d;
}

// Главная: взятые цели
function homeGoals(g) {
  var h = $('g-celi'), i; h.innerHTML = '';
  if (!g.ok || !g.taken.length) {
    h.appendChild(make('div', 'g-pusto', g.ok ? t('goalsPickText') : g.problem));
    if (!g.ok) return;   // сохранения нет: списков целей программа не присылает
    h.appendChild(freeButton(t('goalsPick'), function () { page('goals'); }));
  }
  for (i = 0; i < g.taken.length; i++) h.appendChild(homeGoal(g.taken[i], ''));
  // В спокойной теме лист высокий: свободное место до трёх строк занимают предложения на сегодня
  if (g.taken.length > 2 || !g.offers.length) return;
  h.appendChild(make('div', 'g-seg', t('goalsToday')));
  for (i = 0; i < 3 - g.taken.length && i < g.offers.length; i++) h.appendChild(homeGoal(g.offers[i], ' g-pred'));
}
function homeGoal(r, kind) {
  var d = make('a', 'g-cel' + kind), line; d.title = r.how; d.onclick = function () { return page('goals'); };
  if (S.goals.pictures) { line = make('div', 'g-k'); line.style.backgroundImage = 'url("cel-' + r.id + '.png")'; d.appendChild(line); }
  line = make('div', 'g-z'); line.appendChild(make('span', '', r.title)); if (r.target > 1) { line.appendChild(document.createTextNode(' ')); line.appendChild(make('i', '', r.now + '/' + r.target)); } d.appendChild(line);
  d.appendChild(make('div', 'g-h', r.how));
  if (kind && r.target < 2) return d;
  line = make('div', 'cel-l'); line.appendChild(make('div', '')); line.firstChild.style.width = Math.round(r.now * 100 / r.target) + '%'; d.appendChild(line);
  return d;
}

// Полка с подарками. all - показать и те, что ещё не получены, box - какой величины подарок
function giftShelf(h, count, all, box) {
  h.innerHTML = '';
  for (var i = 0; i < GIFTS.length; i++) {
    if (i >= count && !all) break;
    var d = make('div', i < count ? 'podarok' : 'podarok net'); d.appendChild(giftPicture(i, box, i >= count));
    if (i < count) d.title = t(GIFTS[i].name);
    h.appendChild(d);
  }
  if (count > GIFTS.length) h.appendChild(make('div', 'podarok zv', '\u2605 ' + (count - GIFTS.length)));
}

// --- Праздник. Если выполнено сразу несколько целей, окошки идут по очереди ---
function goalDone(id, title, reward, gift) { inTurn(function () { showParty({ id: id, title: title, reward: reward, gift: gift }); }); }
function showParty(p) {
  showAsk('', '', ''); $('ok-o').className = 'okno prazdnik'; text('ok-z', t('congratulations'));
  var h = $('ok-t'), k = $('ok-k').firstChild, d; h.innerHTML = '';
  h.appendChild(make('h2', '', t('goalDoneTitle')));
  if (S.goals.pictures) { d = make('div', 'pr-list'); d.style.backgroundImage = 'url("cel-' + p.id + '.png")'; h.appendChild(d); }
  h.appendChild(make('b', '', p.title)); h.appendChild(note('goalUnlocked', p.reward));
  d = make('div', 'pr-podarok'); if (p.gift < GIFTS.length) { var g = make('div', 'podarok'); g.appendChild(giftPicture(p.gift, 64)); d.appendChild(g); }
  d.appendChild(note('goalGift', t(p.gift < GIFTS.length ? GIFTS[p.gift].name : 'giftStar'))); h.appendChild(d);
  k.value = t('hooray'); sheets(); k.focus();
  confetti();
}
var confettiTimer = null;
function confetti() {
  var h = $('konfetti'), colors = ['#F0B429', '#F07A6A', '#57B58A', '#7FB8F0', '#C79BF0', '#FFFFFF'], i; h.innerHTML = '';
  for (i = 0; i < 70; i++) {
    var e = make('i', 'kf' + i % 3); e.style.left = (Math.random() * 100).toFixed(1) + '%'; e.style.background = colors[i % colors.length];
    e.style.animationDuration = (2.2 + Math.random() * 2).toFixed(2) + 's'; e.style.animationDelay = (Math.random() * 0.9).toFixed(2) + 's'; h.appendChild(e);
  }
  clearTimeout(confettiTimer); confettiTimer = setTimeout(function () { h.innerHTML = ''; }, 5500);
}
