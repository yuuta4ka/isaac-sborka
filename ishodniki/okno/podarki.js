// Подарки за выполненные цели, по порядку. Это спрайты самой игры: лаунчер достаёт их из папки игры и складывает кадры в ряд (podarok-<file>.png).
// Размеры и порядок кадров приходят в S.goals.giftPictures из src/dannye/podarki.txt, там же те же имена в том же порядке.
// fly - на сколько точек над полкой он висит, small - большой босс, на полке уменьшен.
// Когда подарки кончились, каждая следующая цель зажигает звезду.
var GIFTS = [
  { file: 'koster', name: 'giftFire' },
  { file: 'kot', name: 'giftCat' },
  { file: 'sunduk', name: 'giftChest' },
  { file: 'prizrak', name: 'giftGhost', fly: 26 },
  { file: 'muha', name: 'giftFly', fly: 40 },
  { file: 'poproshajka', name: 'giftBeggar' },
  { file: 'kubik', name: 'giftDie' },
  { file: 'kakashka', name: 'giftPoop' },
  { file: 'angel', name: 'giftAngel', fly: 34 },
  { file: 'myaso', name: 'giftMeat' },
  { file: 'monstro', name: 'giftMonstro', small: true },
  { file: 'kubok', name: 'giftTrophy' }
];

// Подарок для полки: box - сторона квадрата, в который он должен влезть, shade - ещё не получен: видна только его тень
function giftPicture(n, box, shade) {
  if (!S.goals.pictures) return make('b', '', '?');
  var p = S.goals.giftPictures[n], k = Math.min(2, box / Math.max(p.w, p.h)), w = Math.round(p.w * k), h = Math.round(p.h * k), e = make('i', shade ? 'ten-p' : 'kadry');
  if (shade) { e.style.width = w + 'px'; e.style.height = h + 'px'; e.style.backgroundImage = 'url("podarok-' + p.name + '-ten.png")'; return e; }
  e.setAttribute('data-n', n); e.setAttribute('data-w', w);
  e.style.width = w + 'px'; e.style.height = h + 'px'; e.style.backgroundSize = w * p.frames + 'px ' + h + 'px'; e.style.backgroundImage = 'url("podarok-' + p.name + '.png")';
  return e;
}

// Полка внизу главной в спокойной теме: точки спрайта вдвое крупнее, кто летает, тот висит выше. Лишние цели - звёздочки под полкой.
function giftRow(count) {
  var h = $('pk-polka'), n = Math.min(count, GIFTS.length), stars = ''; h.innerHTML = '';
  for (var i = 0; S.goals.pictures && i < n; i++) {
    var p = S.goals.giftPictures[i], e = giftPicture(i, Math.max(p.w, p.h) * (GIFTS[i].small ? 0.8 : 2));
    var d = make('div', ''); d.title = t(GIFTS[i].name); d.style.width = parseInt(e.style.width, 10) + 36 + 'px'; d.style.marginBottom = (GIFTS[i].fly || 0) + 'px'; d.appendChild(e); h.appendChild(d);
  }
  for (i = GIFTS.length; i < count && i < 60; i++) stars += '\u2605 ';
  text('pk-zvezdy', stars);
}

// Подарки двигаются, как в игре: 15 кадров в секунду. Пока окно лаунчера не активно, замирают
var giftTime = 0;
function moveGifts() {
  if (!S || !S.goals.pictures || !S.goals.gifts || hasClass('spit')) return;
  giftTime++;
  for (var all = document.querySelectorAll('.kadry'), i = 0; i < all.length; i++) {
    var e = all[i], p = S.goals.giftPictures[e.getAttribute('data-n')], f = p.play[giftTime % p.play.length];
    if (e.getAttribute('data-f') == f) continue;
    e.setAttribute('data-f', f);
    e.style.backgroundPosition = -f * e.getAttribute('data-w') + 'px 0';
  }
}
setInterval(moveGifts, 66);
