// Проверка страницы без запуска окна: node okno-slova.js
// Все слова есть на двух языках, все data-t и t('...') есть в словаре, все id из скрипта есть в разметке, картинки на месте.
'use strict';
const fs = require('fs'), path = require('path'), vm = require('vm');
const dir = path.join(__dirname, '..', 'src', 'okno'), read = f => fs.readFileSync(path.join(dir, f), 'utf8');
const box = {}; vm.runInNewContext(read('slova.js') + ';this.SLOVA = SLOVA', box);
const html = read('index.html'), js = read('okno.js'), css = fs.readdirSync(dir).filter(f => /\.css$/.test(f)).map(read).join('\n'), bad = [];
const ru = Object.keys(box.SLOVA.ru), en = Object.keys(box.SLOVA.en);
ru.filter(k => !en.includes(k)).forEach(k => bad.push('нет по-английски: ' + k)); en.filter(k => !ru.includes(k)).forEach(k => bad.push('нет по-русски: ' + k));
const used = new Set(); for (const m of html.matchAll(/data-[tp]="(\w+)"/g)) used.add(m[1]);
for (const m of (js + html).matchAll(/\b(?:t|fill)\(([^)]*)\)/g)) for (const k of m[1].matchAll(/'(\w+)'/g)) if (!['pokoj'].includes(k[1])) used.add(k[1]);
for (const k of used) if (!ru.includes(k) && /[a-z][A-Z0-9]|^[a-z]{3,}$/.test(k) && !['red', 'yellow', 'green'].includes(k)) bad.push('нет слова: ' + k);
ru.filter(k => !used.has(k) && !js.includes("'" + k + "'")).forEach(k => bad.push('лишнее слово: ' + k));
for (const m of js.matchAll(/(?:\$|show|text)\('([\w-]+)'/g)) if (!html.includes('id="' + m[1] + '"') && !m[1].endsWith('-')) bad.push('нет в разметке id: ' + m[1]);
const ids = [...html.matchAll(/ id="([\w-]+)"/g)].map(m => m[1]); ids.filter((x, i) => ids.indexOf(x) !== i).forEach(x => bad.push('id дважды: ' + x));
const ui = fs.readdirSync(path.join(dir, '..', 'ui')); for (const m of (html + css + js).replace(/'\.(png|gif)'|mod-predmet\.'/g, '').matchAll(/([\w-]+\.(?:gif|png))/g)) if (!ui.includes(m[1])) bad.push('нет картинки: ' + m[1]);
if (/[А-Яа-яЁё]/.test(JSON.stringify(box.SLOVA.en))) bad.push('русские буквы в английском словаре');
if (/=>|`|\blet\b|\bconst\b|\?\.|\.includes\(|\.closest\(/.test(js.replace(/\/\/.*$/gm, ''))) bad.push('в okno.js новый JavaScript, движок Internet Explorer его не поймёт');
bad.forEach(b => console.log('NET ' + b)); console.log(bad.length ? 'ПЛОХО: ' + bad.length : 'ВСЁ ХОРОШО'); process.exit(bad.length ? 1 : 0);
