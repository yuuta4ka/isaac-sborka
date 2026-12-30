// Сервер друзей для лаунчера Isaac. Один файл, без зависимостей, хватает самого дешёвого тарифа.
//
// Что хранит о человеке: код друга, имя, строку сборки (ISAAC-1.2.0-561EF4A7...), список друзей и день последнего входа.
// Файлы модов через сервер не идут: их каждый качает из Steam сам. Адреса (IP) не сохраняются.
//
// Вход один: POST /v1/sync
//   запрос: { secret, nick, build, add?, remove? }
//   ответ:  { code, friends: [{ code, nick, build, online }], error? }     error: not-found, self, too-many
// Код друга получается из секрета (sha256), поэтому назваться чужим кодом нельзя. Кто знает код, тот может подружиться.
'use strict';
const http = require('http');
const fs = require('fs');
const path = require('path');
const crypto = require('crypto');

const PORT = Number(process.env.PORT) || 80;
const DATA = path.join(process.env.DATA_DIR || '/data', 'druzya.json');
const ONLINE_MS = 150 * 1000;            // лаунчер отзывается раз в минуту
const FORGET_MS = 180 * 24 * 3600 * 1000; // полгода не заходил: забываем
const SAVE_MS = Number(process.env.SAVE_MS) || 30 * 1000;
const MAX_BODY = 4096, MAX_FRIENDS = 50, MAX_PEOPLE = 50000, MAX_PER_MINUTE = 60;

const ALPHABET = 'ABCDEFGHJKLMNPQRSTUVWXYZ23456789';   // без похожих знаков: I и 1, O и 0
const BUILD = /^ISAAC-\d{1,4}\.\d{1,4}\.\d{1,4}-[0-9A-F]{8}(?:[+-][a-z0-9]{1,12}){0,300}$/;

/** @type {Map<string, {nick: string, build: string, seen: number, friends: string[]}>} */
let people = new Map();
let dirty = false;

// --- Хранение: память плюс один файл ---
function load() {
  try { people = new Map(Object.entries(JSON.parse(fs.readFileSync(DATA, 'utf8')))); }
  catch (e) {
    if (e.code === 'ENOENT') return;
    // Испорченный файл не выбрасываем, а откладываем: сервер должен подняться в любом случае.
    console.error('не прочитал данные:', e.message);
    try { fs.renameSync(DATA, DATA + '.isporchen'); } catch (_) { }
  }
}

function save() {
  if (!dirty) return;
  try {
    fs.mkdirSync(path.dirname(DATA), { recursive: true });
    fs.writeFileSync(DATA + '.tmp', JSON.stringify(Object.fromEntries(people)));
    fs.renameSync(DATA + '.tmp', DATA);
    dirty = false;
  } catch (e) { console.error('не сохранил данные:', e.message); }
}

function forgetOld() {
  const border = Date.now() - FORGET_MS;
  for (const [code, p] of people) if (p.seen < border) { for (const f of p.friends) unlink(f, code); people.delete(code); dirty = true; }
}

// --- Друзья ---
function codeOf(secret) {
  const hash = crypto.createHash('sha256').update('isaac-launcher:' + secret).digest();
  let code = '';
  for (let i = 0; i < 12; i++) code += ALPHABET[hash[i] % 32];
  return code;
}

function unlink(code, other) {
  const p = people.get(code);
  if (p) p.friends = p.friends.filter(x => x !== other);
}

function addFriend(code, other) {
  if (other === code) return 'self';
  const me = people.get(code), friend = people.get(other);
  if (!friend) return 'not-found';
  if (me.friends.includes(other)) return '';
  if (me.friends.length >= MAX_FRIENDS || friend.friends.length >= MAX_FRIENDS) return 'too-many';
  me.friends.push(other);       // дружба сразу взаимная: код и есть приглашение
  friend.friends.push(code);
  return '';
}

function sync(q) {
  if (typeof q.secret !== 'string' || !/^[0-9a-f]{48}$/.test(q.secret)) return null;
  const code = codeOf(q.secret), now = Date.now();
  let me = people.get(code);
  if (!me) {
    if (people.size >= MAX_PEOPLE) return null;
    people.set(code, me = { nick: '', build: '', seen: now, friends: [] });
  }
  me.seen = now;
  me.nick = String(q.nick || '').replace(/[\p{C}<>|]/gu, '').slice(0, 20);
  me.build = typeof q.build === 'string' && BUILD.test(q.build) ? q.build : '';
  let error = '';
  if (typeof q.add === 'string') error = addFriend(code, q.add);
  if (typeof q.remove === 'string') { unlink(code, q.remove); unlink(q.remove, code); }
  dirty = true;
  const friends = me.friends.map(f => {
    const p = people.get(f);
    return { code: f, nick: p.nick, build: p.build, online: now - p.seen < ONLINE_MS };
  });
  return error ? { code, friends, error } : { code, friends };
}

// --- Защита от потока запросов: не больше MAX_PER_MINUTE в минуту с одного адреса. Живёт только в памяти ---
let hits = new Map();
const INNER = /^(?:::ffff:)?(?:10\.|127\.|192\.168\.|172\.(?:1[6-9]|2\d|3[01])\.|100\.(?:6[4-9]|[7-9]\d|1[01]\d|12[0-7])\.)|^(?:::1$|f[cd])/i;
function tooOften(req) {
  // Последний внешний адрес: внутренние добавляет сам хостинг, а всё, что левее, мог приписать кто угодно.
  // Нет ни одного внешнего - не ограничиваем, иначе лимит стал бы общим на всех.
  const ip = String(req.headers['x-forwarded-for'] || req.socket.remoteAddress).split(',').map(x => x.trim()).filter(x => !INNER.test(x)).pop();
  if (!ip) return false;
  const n = (hits.get(ip) || 0) + 1;
  hits.set(ip, n);
  return n > MAX_PER_MINUTE;
}

// --- HTTP ---
function answer(res, status, data) {
  const body = JSON.stringify(data);
  res.writeHead(status, { 'Content-Type': 'application/json; charset=utf-8', 'Content-Length': Buffer.byteLength(body), 'Cache-Control': 'no-store' });
  res.end(body);
}

const server = http.createServer((req, res) => {
  if (req.method === 'GET' && req.url === '/') return answer(res, 200, { ok: true, people: people.size });
  if (req.method !== 'POST' || req.url !== '/v1/sync') return answer(res, 404, { error: 'no such page' });
  if (tooOften(req)) return answer(res, 429, { error: 'too often' });
  const parts = [];
  let size = 0;
  req.on('data', part => {
    size += part.length;
    if (size > MAX_BODY) { answer(res, 413, { error: 'too big' }); req.destroy(); return; }
    parts.push(part);
  });
  req.on('end', () => {
    if (size > MAX_BODY) return;
    let result = null;
    try { const q = JSON.parse(Buffer.concat(parts).toString('utf8')); if (q && typeof q === 'object') result = sync(q); } catch (_) { }
    answer(res, result ? 200 : 400, result || { error: 'bad request' });
  });
  req.on('error', () => { });
});
server.requestTimeout = 10000;
server.headersTimeout = 10000;

load();
forgetOld();
setInterval(save, SAVE_MS).unref();
setInterval(() => { hits = new Map(); }, 60 * 1000).unref();
setInterval(forgetOld, 6 * 3600 * 1000).unref();
for (const s of ['SIGTERM', 'SIGINT']) process.on(s, () => { save(); process.exit(0); });
server.listen(PORT, () => console.log('сервер друзей слушает порт ' + PORT + ', людей: ' + people.size));
