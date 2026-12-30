// Ночной пейзаж спокойной темы: домик Айзека на холме. Рисуется кодом, поэтому не весит ничего и тянется без потери качества.
// Зимой снег, огоньки, ёлка и снеговик, в остальное время тот же холм в траве.
function landscape(winter) {
  var c = winter
    ? { sky: ['#0B1124', '#1C2A52', '#53639A'], far: '#2C3C6E', forest: '#18244A', hill: ['#C9D6EC', '#7F92BD', '#2A3760'], fir: '#20385A', firDark: '#182B49' }
    : { sky: ['#0B1020', '#1B2347', '#4E4674'], far: '#262F5A', forest: '#141D3C', hill: ['#335A5C', '#203E47', '#13202E'], fir: '#1C3A42', firDark: '#142B34' };
  var seed = 7; function rnd() { seed = (seed * 16807) % 2147483647; return seed / 2147483647; }   // всегда одна и та же картинка
  var s = [], i, x;
  function add(t) { s.push(t); }
  function gradient(id, stops, extra) { var g = '<linearGradient id="' + id + '" x1="0" y1="0" x2="0" y2="1"' + (extra || '') + '>'; for (var k = 0; k < stops.length; k++) g += '<stop offset="' + stops[k][0] + '" stop-color="' + stops[k][1] + '" stop-opacity="' + stops[k][2] + '"/>'; return g + '</linearGradient>'; }
  function glow(id, color, power) { return '<radialGradient id="' + id + '"><stop offset="0" stop-color="' + color + '" stop-opacity="' + power + '"/><stop offset="1" stop-color="' + color + '" stop-opacity="0"/></radialGradient>'; }
  function circle(cx, cy, r, fill, extra) { add('<circle cx="' + cx + '" cy="' + cy + '" r="' + r + '" fill="' + fill + '"' + (extra || '') + '/>'); }
  function path(d, fill, extra) { add('<path d="' + d + '" fill="' + fill + '"' + (extra || '') + '/>'); }
  // Ель: x и y - низ ствола, h - высота
  function fir(x, y, h, color, snow) {
    var w = h * 0.27, k, top, bottom, half;
    path('M' + (x - h * 0.025) + ' ' + y + 'h' + h * 0.05 + 'v' + (-h * 0.16) + 'h' + (-h * 0.05) + 'z', '#1B1A2A');
    for (k = 3; k >= 0; k--) {
      top = y - h + k * h * 0.19; bottom = top + h * 0.33; half = w * (0.42 + k * 0.2);
      path('M' + x + ' ' + top + ' L' + (x + half) + ' ' + bottom + ' Q' + x + ' ' + (bottom + h * 0.05) + ' ' + (x - half) + ' ' + bottom + 'Z', color);
      if (snow) path('M' + x + ' ' + top + ' L' + (x + half * 0.62) + ' ' + (top + h * 0.205) + ' Q' + (x + half * 0.3) + ' ' + (top + h * 0.17) + ' ' + (x + half * 0.12) + ' ' + (top + h * 0.215) + ' Q' + (x - half * 0.2) + ' ' + (top + h * 0.16) + ' ' + (x - half * 0.6) + ' ' + (top + h * 0.2) + 'Z', '#DCE7F6', ' opacity="0.85"');
    }
  }
  add('<svg width="100%" height="100%" viewBox="0 0 820 560" preserveAspectRatio="xMaxYMax slice"><defs>');
  add(gradient('g-nebo', [[0, c.sky[0], 1], [0.55, c.sky[1], 1], [1, c.sky[2], 1]]) + gradient('g-holm', [[0, c.hill[0], 1], [0.45, c.hill[1], 1], [1, c.hill[2], 1]]) + gradient('g-stena', [[0, '#6E4C3C', 1], [1, '#4C3430', 1]]));
  add(glow('g-luna', '#CFDCFF', 0.45) + glow('g-okno', '#FFC45A', 0.75) + '</defs>');
  add('<rect width="820" height="560" fill="url(#g-nebo)"/>');
  for (i = 0; i < 95; i++) circle((rnd() * 820).toFixed(1), (rnd() * 330).toFixed(1), (0.5 + rnd() * 1.1).toFixed(2), '#FFFFFF', ' opacity="' + (0.25 + rnd() * 0.65).toFixed(2) + '"');
  circle(520, 150, 120, 'url(#g-luna)'); circle(520, 150, 34, '#F4EFDD'); circle(509, 141, 6, '#E3DCC4'); circle(531, 159, 9, '#E3DCC4'); circle(526, 134, 4, '#E3DCC4');
  add('<g transform="translate(0,130)">');   // всё, что стоит на земле
  path('M0 262 L60 222 L112 246 L196 190 L262 238 L330 208 L420 254 L520 198 L600 244 L690 202 L760 236 L820 214 V430 H0Z', c.far);
  for (x = -8; x < 830; x += 11 + rnd() * 9) fir(x, 296 + Math.sin(x / 90) * 8, 34 + rnd() * 30, c.forest, false);
  path('M0 290 Q210 276 420 294 T820 286 V430 H0Z', c.forest);
  path('M0 344 C110 318 230 322 350 334 C470 346 540 284 660 284 C740 284 790 300 820 308 V430 H0Z', 'url(#g-holm)');

  // Домик: свет из окон ложится на холм
  circle(664, 262, 120, 'url(#g-okno)', ' opacity="0.55"');
  add('<ellipse cx="664" cy="298" rx="120" ry="16" fill="url(#g-okno)" opacity="0.8"/>');
  circle(700, 176, 9, '#C9D3EA', ' opacity="0.28"'); circle(711, 156, 12, '#C9D3EA', ' opacity="0.2"'); circle(727, 134, 15, '#C9D3EA', ' opacity="0.13"');
  path('M688 190h15v30h-15z', '#4A3440'); path('M620 238h88v52h-88z', 'url(#g-stena)');
  path('M620 251h88M620 264h88M620 277h88', 'none', ' stroke="#3E2A2A" stroke-width="1" opacity="0.7"');
  path('M606 242 L664 190 L722 242 L712 248 L664 206 L616 248Z', '#33253A'); path('M664 200 L704 238 H624Z', '#5B3F38');
  path('M656 258h18v32h-18z', '#2B1D25'); circle(670, 275, 1.4, '#FFC45A');
  function windowAt(wx, wy, w, h) { path('M' + wx + ' ' + wy + 'h' + w + 'v' + h + 'h-' + w + 'z', '#FFD27A'); path('M' + (wx + w / 2) + ' ' + wy + 'v' + h + 'M' + wx + ' ' + (wy + h / 2) + 'h' + w, 'none', ' stroke="#6B4630" stroke-width="1.6"'); }
  windowAt(630, 252, 17, 17); windowAt(683, 252, 17, 17); circle(664, 224, 6.5, '#FFD27A');
  if (winter) {
    path('M600 242 Q602 235 609 233 L659 187 Q664 183 669 187 L719 233 Q726 235 728 242 Q722 248 716 243 Q710 238 704 240 L664 203 L624 240 Q618 238 612 244 Q605 248 600 242Z', '#EDF3FB'); path('M685 188h21v5q-5 4-10 1t-11 1z', '#EDF3FB');
    var lamps = ['#FF8A73', '#FFD66B', '#8FD3FF', '#A6E39A'];
    for (i = 0; i < 9; i++) { x = 618 + i * 11.5; circle(x, (246 + Math.abs(i - 4) * -4.2 + 14 + Math.sin(i * 1.7) * 1.5 - (4 - Math.abs(i - 4)) * 4.2).toFixed(1), 2.3, lamps[i % 4], ' class="o' + (i % 2 + 1) + '"'); }
  }
  fir(764, 306, 104, c.fir, winter); fir(800, 318, 138, c.firDark, winter);
  fir(560, 318, 100, c.fir, winter);
  if (winter) {
    var l = [[560, 240, 0], [552, 258, 1], [569, 262, 2], [545, 276, 3], [562, 280, 0], [577, 282, 1], [539, 294, 2], [554, 299, 3], [570, 300, 0], [583, 300, 1]], colors = ['#FFD66B', '#FF8A73', '#8FD3FF', '#A6E39A'];
    circle(560, 218, 26, 'url(#g-okno)'); path('M560 209l2.600 6 6.400 .5-5 4.200 1.600 6.300-5.600-3.400-5.600 3.400 1.600-6.300-5-4.200 6.400-.5z', '#FFD66B');
    for (i = 0; i < l.length; i++) circle(l[i][0], l[i][1], 2.6, colors[l[i][2]], ' class="o' + (i % 2 + 1) + '"');
    // Снеговик плачет, как и положено в этой игре
    add('<ellipse cx="487" cy="343" rx="22" ry="4" fill="#4B5F90" opacity="0.5"/>');
    circle(487, 328, 16, '#F1F6FD'); circle(487, 303, 12, '#F1F6FD'); path('M476 311 q11 6 22 0 l1 5 q-12 6-24 0z', '#C9504A'); path('M494 314 l6 13-6 2-4-14z', '#B24540');
    circle(483, 301, 2.6, '#1C2238'); circle(492, 301, 2.6, '#1C2238'); path('M481.500 304h3v9q-1.500 2.500-3 0zM490.500 304h3v7q-1.500 2.500-3 0z', '#7FB8F0'); path('M487.500 304.500l9 1.500-9 1.800z', '#F0913A');
    path('M472 322l-13-8M502 322l12-10', 'none', ' stroke="#3A2D33" stroke-width="2"');
  }
  add('</g></svg>');
  return s.join('');
}
