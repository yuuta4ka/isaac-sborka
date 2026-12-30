// Проверка страницы без запуска окна: node okno-slova.js
// Все слова есть на двух языках, все data-t и t('...') есть в словаре, все id из скрипта есть в разметке, картинки на месте.
'use strict';
const fs = require('fs'), path = require('path'), vm = require('vm');
const dir = path.join(__dirname, '..', 'src', 'okno'), read = f => fs.readFileSync(path.join(dir, f), 'utf8');
const box = {}; vm.runInNewContext(read('slova.js') + ';this.SLOVA = SLOVA', box);
const html = read('index.html'), js = ['okno.js', 'listy.js', 'celi.js', 'podarki.js'].map(read).join('\n'), css = fs.readdirSync(dir).filter(f => /\.css$/.test(f)).map(read).join('\n'), bad = [];
const ru = Object.keys(box.SLOVA.ru), en = Object.keys(box.SLOVA.en);
ru.filter(k => !en.includes(k)).forEach(k => bad.push('нет по-английски: ' + k)); en.filter(k => !ru.includes(k)).forEach(k => bad.push('нет по-русски: ' + k));
const used = new Set(); for (const m of html.matchAll(/data-[tp]="(\w+)"/g)) used.add(m[1]);
for (const m of (js + html).matchAll(/\b(?:t|fill)\(([^)]*)\)/g)) for (const k of m[1].matchAll(/'(\w+)'/g)) if (!['pokoj'].includes(k[1])) used.add(k[1]);
for (const k of used) if (!ru.includes(k) && /[a-z][A-Z0-9]|^[a-z]{3,}$/.test(k) && !['red', 'yellow', 'green'].includes(k)) bad.push('нет слова: ' + k);
ru.filter(k => !used.has(k) && !js.includes("'" + k + "'")).forEach(k => bad.push('лишнее слово: ' + k));
for (const m of js.matchAll(/(?:\$|show|text)\('([\w-]+)'/g)) if (!html.includes('id="' + m[1] + '"') && !m[1].endsWith('-')) bad.push('нет в разметке id: ' + m[1]);
const ids = [...html.matchAll(/ id="([\w-]+)"/g)].map(m => m[1]); ids.filter((x, i) => ids.indexOf(x) !== i).forEach(x => bad.push('id дважды: ' + x));
// Бумагу и стену спокойной темы кладёт CalmPictures.cs, остальные картинки лежат в src/ui
const look = fs.readFileSync(path.join(dir, '..', 'kod', 'CalmPictures.cs'), 'utf8'), ui = fs.readdirSync(path.join(dir, '..', 'ui')).concat([...look.matchAll(/"([\w-]+\.png)"/g)].map(m => m[1])); for (const m of (html + css + js).replace(/'\.(png|gif)'|mod-predmet\.'|(?:cel|podarok)-' \+ [\w.]+ \+ '(?:-ten)?\.png/g, '').matchAll(/([\w-]+\.(?:gif|png))\b/g)) if (!ui.includes(m[1])) bad.push('нет картинки: ' + m[1]);
const lines = f => fs.readFileSync(path.join(dir, '..', 'dannye', f), 'utf8').split('\n').map(s => s.trim().split('|')), icons = lines('risunki.txt').map(p => p[0]);
lines('celi.txt').filter(p => ['kill', 'test', 'goal'].includes(p[0]) && !icons.includes(p[1])).forEach(p => bad.push('нет значка у цели ' + p[1]));
const gifts = lines('podarki.txt').filter(p => p.length > 1 && !p[0].startsWith('#')), files = [...js.matchAll(/\{ file: '(\w+)'/g)].map(m => m[1]);
if (gifts.map(p => p[0]).join() !== files.join()) bad.push('подарки в podarki.txt и podarki.js разные: ' + files);
gifts.filter(p => p[3].split(',').some(n => +n >= p.length - 5)).forEach(p => bad.push('у подарка нет такого кадра: ' + p[0]));
if (/[А-Яа-яЁё]/.test(JSON.stringify(box.SLOVA.en))) bad.push('русские буквы в английском словаре');
if (/=>|`|\blet\b|\bconst\b|\?\.|\.includes\(|\.closest\(/.test(js.replace(/\/\/.*$/gm, ''))) bad.push('в скриптах окна новый JavaScript, движок Internet Explorer его не поймёт');
// Правила спокойной темы не должны задевать другие темы: шрифт и бумага только у неё
for (const m of read('tema-pokoj.css').replace(/\/\*[^]*?\*\//g, '').matchAll(/([^{}]+)\{[^}]*\}/g)) for (const s of m[1].split(',')) if (!/pokoj|#pk-|@font-face/.test(s)) bad.push('правило спокойной темы заденет другие: ' + s.trim());
bad.forEach(b => console.log('NET ' + b)); console.log(bad.length ? 'ПЛОХО: ' + bad.length : 'ВСЁ ХОРОШО'); process.exit(bad.length ? 1 : 0);
