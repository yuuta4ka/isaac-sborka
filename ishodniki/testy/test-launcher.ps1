param([switch]$Ostavit)
# Проверка лаунчера целиком. Собирает пробный выпуск с пробным ключом в отдельной папке, раздаёт его на 127.0.0.1
# и гоняет настоящий exe без окна (ключ /tiho, команды в Program.cs). Игру, Steam и GitHub не трогает: вместо sborka.ps1 здесь заглушка,
# сам установщик проверяет test-sborka.ps1. Около минуты. -Ostavit не удаляет папку после проверки.
$ErrorActionPreference = 'Stop'; [Console]::OutputEncoding = New-Object Text.UTF8Encoding $false; $utf8 = New-Object Text.UTF8Encoding $false
$real = Split-Path $PSScriptRoot; $w = Join-Path $env:TEMP "isaac-launcher-test-$PID"; $l = "$w\hozyain\launcher"; $d = "$w\hozyain\Isaac-online-sborka"; $script:bad = 0
function Assert($ok, $what) { if ($ok) { "da  $what" } else { "NET $what"; $script:bad++ } }
Add-Type -TypeDefinition @'
using System; using System.IO; using System.Net; using System.Text; using System.Threading; using System.Collections.Concurrent; using System.Text.RegularExpressions;
public class Razdacha {   // раздаёт папку и притворяется каталогом Steam
    public string Root; public int Port; public ConcurrentQueue<string> Seen = new ConcurrentQueue<string>(); HttpListener h = new HttpListener();
    public Razdacha(string root, int port) { Root = root; Port = port; h.Prefixes.Add("http://127.0.0.1:" + port + "/"); h.Start(); Thread t = new Thread(Go); t.IsBackground = true; t.Start(); }
    void Go() { while (true) { HttpListenerContext c; try { c = h.GetContext(); } catch { return; } ThreadPool.QueueUserWorkItem(delegate { try { One(c); } catch { } }); } }
    void One(HttpListenerContext c) {
        string p = c.Request.Url.AbsolutePath.Trim('/'); Seen.Enqueue(p); byte[] b;
        string q = new StreamReader(c.Request.InputStream).ReadToEnd();
        if (p.Contains("GetCollectionDetails")) b = Encoding.UTF8.GetBytes(q.Contains("=777000111") ? "{\"response\":{\"collectiondetails\":[{\"publishedfileid\":\"777000111\",\"result\":1,\"children\":[{\"publishedfileid\":\"1000001\",\"filetype\":0},{\"publishedfileid\":\"1000002\",\"filetype\":0},{\"publishedfileid\":\"1000009\",\"filetype\":0}]}]}}" : "{\"response\":{\"collectiondetails\":[{\"publishedfileid\":\"1\",\"result\":9}]}}");
        else if (p.Contains("GetPublishedFileDetails")) {
            StringBuilder s = new StringBuilder("{\"response\":{\"publishedfiledetails\":[");
            foreach (Match m in Regex.Matches(Uri.UnescapeDataString(q), @"publishedfileids\[\d+\]=(\d+)")) { string id = m.Groups[1].Value; if (s[s.Length - 1] == '}') s.Append(','); s.Append(id == "1000009" ? "{\"publishedfileid\":\"" + id + "\",\"result\":9}" : "{\"publishedfileid\":\"" + id + "\",\"result\":1,\"consumer_app_id\":250900,\"title\":\"Mod " + id + "\",\"preview_url\":\"https://images.steamusercontent.com/ugc/1/A/\"}"); }
            b = Encoding.UTF8.GetBytes(s + "]}}");
        }
        else { string f = Path.Combine(Root, p.Replace('/', '\\')); if (!File.Exists(f)) { c.Response.StatusCode = 404; c.Response.Close(); return; } b = File.ReadAllBytes(f); }
        c.Response.OutputStream.Write(b, 0, b.Length); c.Response.Close();
    }
    public void Stop() { h.Close(); }
}
'@
# Поддельное сохранение игры: разделы как у настоящего, всё по нулям, кроме заданного. Сумма считается отдельно от лаунчера.
Add-Type -TypeDefinition @'
using System; using System.IO; using System.Text;
public static class Sohranenie {
    public static void Pisat(string file, int[] otkryto, int[] schetchiki, int[] bossy) {   // schetchiki: номер, значение, номер, значение...
        MemoryStream m = new MemoryStream(); BinaryWriter w = new BinaryWriter(m); w.Write(Encoding.ASCII.GetBytes("ISAACNGSAVE10R  ")); w.Write(1u);
        byte[] a = new byte[642]; foreach (int i in otkryto) a[i] = 1; uint[] c = new uint[523]; for (int i = 0; i + 1 < schetchiki.Length; i += 2) c[schetchiki[i]] = (uint)schetchiki[i + 1]; byte[] b = new byte[104]; foreach (int i in bossy) b[i] = 1;
        w.Write(1u); w.Write(642u); w.Write(642u); w.Write(a); w.Write(2u); w.Write(2092u); w.Write(523u); foreach (uint x in c) w.Write(x); w.Write(3u); w.Write(56u); w.Write(14u); w.Write(new byte[56]);
        w.Write(4u); w.Write(733u); w.Write(733u); w.Write(new byte[733]); w.Write(5u); w.Write(7u); w.Write(7u); w.Write(new byte[7]); w.Write(6u); w.Write(104u); w.Write(104u); w.Write(b); w.Write(7u); w.Write(46u); w.Write(46u); w.Write(new byte[46]);
        w.Write(11u); w.Write(0u); w.Write(0u); byte[] d = m.ToArray(); uint s = 0x01234589; for (int i = 16; i < d.Length; i++) { int x = (int)((s ^ d[i]) & 255); for (int k = 0; k < 8; k++) x = (x & 1) != 0 ? (x >> 1) ^ unchecked((int)0xEDB88320) : x >> 1; s = unchecked((uint)x) ^ (s >> 8); }
        w.Write(~s); File.WriteAllBytes(file, m.ToArray());
    }
}
'@
# Заглушка установщика: номер зависит от версии и выбора, команду запуска пишет в chto-delal.txt. Файл lomat.txt рядом заставляет её падать.
$stub = @'
param([switch]$CheckOnly, [switch]$NoUpdate, [switch]$Restore, [switch]$NumberOnly, [string]$Choice, [string]$GameDir, [string]$WorkshopDir)
[Console]::OutputEncoding = New-Object Text.UTF8Encoding $false
$Versiya = 'VERSIYA'
$Mods = @(
    @{ Id='836319872'; Name='A' }
    @{ Id='sborka1'; Name='B'; Locked=$true }
)
$c = if ($Choice) { @([IO.File]::ReadAllLines($Choice)) -match '^[+-]' -replace ' .*' } else { @() }
$sha = [Security.Cryptography.SHA256]::Create(); $n = ([BitConverter]::ToString($sha.ComputeHash([Text.Encoding]::UTF8.GetBytes($Versiya + ($c -join ''))))).Replace('-', '').Substring(0, 8)
Add-Content (Join-Path (Split-Path $PSScriptRoot) 'chto-delal.txt') "$(if ($CheckOnly) { 'check' } elseif ($Restore) { 'restore' } else { 'install' })"
if (Test-Path (Join-Path (Split-Path $PSScriptRoot) 'lomat.txt')) { Write-Host '  [!!] нарочно сломано'; exit 1 }
$stands = Join-Path (Split-Path $PSScriptRoot) 'stoit.txt'
if ($CheckOnly -and (-not (Test-Path $stands) -or [IO.File]::ReadAllText($stands) -ne $n)) { Write-Host '  [!!] не стоит'; exit 1 }
if (-not $CheckOnly) { [IO.File]::WriteAllText($stands, $n) }
Write-Host "#mod|836319872|ok|green|"; Write-Host "#number|$n"; exit 0
'@
function New-Release([string]$out, [string]$build, [string]$launcher) {   # полный путь хозяина: собрать exe, подписать, разложить
    [IO.File]::WriteAllText("$d\sborka.ps1", $stub.Replace('VERSIYA', $build), (New-Object Text.UTF8Encoding $true))
    if ($launcher) { & "$l\sobrat.ps1" -Versiya $launcher *> "$w\sobrat.txt" }
    & powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$l\vylozhit.ps1" -Kuda $out -BezProverki *> "$w\vylozhit.txt"; if ($LASTEXITCODE) { throw "vylozhit.ps1: $([IO.File]::ReadAllText("$w\vylozhit.txt"))" }
}
function New-Player([string]$name, [string]$exe) { $f = "$w\$name"; New-Item -ItemType Directory -Force $f | Out-Null; Copy-Item $exe "$f\Isaac-launcher.exe"; $f }
function Invoke-Launcher([string]$folder, [string]$commands, [string]$from = 'vypusk', [string]$more = '') {
    $log = "$folder\tiho.txt"; $a = ($from.Split(' ') | ForEach-Object { "http://127.0.0.1:$port/$_/" }) -join ' '
    $p = Start-Process "$folder\Isaac-launcher.exe" -PassThru -ArgumentList "/tiho `"$log`" /papka `"$folder`" /bez-igry /yazyk ru /adres `"$a`" /steam http://127.0.0.1:$port /delo `"$commands`" $more"
    [void]$p.Handle; if (-not $p.WaitForExit(40000)) { $p.Kill(); return @{ Rc = 99; Text = 'завис' } }
    @{ Rc = $p.ExitCode; Text = [IO.File]::ReadAllText($log, $utf8) }
}
function Field($r, [string]$name) { [regex]::Match($r.Text, "(?m)^$name\|(.*?)\r?$").Groups[1].Value }
function Did([string]$folder) { $f = "$folder\chto-delal.txt"; if (Test-Path $f) { (@(Get-Content $f) -join ' '); Remove-Item $f } else { '' } }
$srv = $null; $node = $null
try {
    New-Item -ItemType Directory -Force $l, $d, "$w\web" | Out-Null
    foreach ($n in 'src', 'server', 'testy', 'kartinki', 'sobrat.ps1', 'vylozhit.ps1', 'kartinki.ps1', 'README.md', 'KAK-USTROENO.md') { Copy-Item -LiteralPath "$real\$n" -Destination $l -Recurse }
    Get-ChildItem (Join-Path (Split-Path $real) 'Isaac-online-sborka') -File | Where-Object { $_.Name -ne 'sborka.ps1' } | Copy-Item -Destination $d
    $rsa = New-Object Security.Cryptography.RSACryptoServiceProvider 3072; $rsa.PersistKeyInCsp = $false
    [IO.File]::WriteAllText("$l\zakrytyj-klyuch.xml", $rsa.ToXmlString($true), $utf8)
    [IO.File]::WriteAllText("$l\nastrojki.json", (@{ akkaunt = 'proba'; repo = 'proba'; klyuch = $rsa.ToXmlString($false); launcher = '5.0.0'; server = 'https://127.0.0.1:1' } | ConvertTo-Json -Compress), $utf8)
    New-Release "$w\web\vypusk" '9.0.0' '5.0.0'; Copy-Item "$l\Isaac-launcher.exe" "$w\staryj.exe"
    New-Release "$w\web\novyj" '9.1.0' '5.0.1'
    Copy-Item "$w\web\novyj" "$w\web\bitye" -Recurse; foreach ($f in 'sborka-9.1.0.zip', 'Isaac-launcher.exe') { $b = [IO.File]::ReadAllBytes("$w\web\bitye\$f"); $b[$b.Length - 100] = $b[$b.Length - 100] -bxor 1; [IO.File]::WriteAllBytes("$w\web\bitye\$f", $b) }
    Copy-Item "$w\web\novyj" "$w\web\poddelka" -Recurse; $t = [IO.File]::ReadAllText("$w\web\poddelka\versiya.txt"); [IO.File]::WriteAllText("$w\web\poddelka\versiya.txt", $t.Replace('versiya=9.1.0', 'versiya=9.9.0'), $utf8)
    $port = Get-Random -Minimum 20000 -Maximum 50000; $srv = New-Object Razdacha "$w\web", $port

    '--- первый запуск и обновления'
    $a = New-Player 'igrok-a' "$w\staryj.exe"
    $r = Invoke-Launcher $a 'play'; Assert ($r.Rc -eq 0 -and $r.Text -match 'Скачана сборка 9\.0\.0' -and (Did $a) -match 'install') "первый запуск: скачал, поставил $(if ($r.Rc) { $r.Text })"
    $r = Invoke-Launcher $a 'play'; Assert ($r.Rc -eq 0 -and $r.Text -match 'самая свежая' -and (Did $a) -eq 'check') 'второй запуск: только проверка, ничего не ставит'
    $r = Invoke-Launcher $a 'play' 'net-takogo'; Assert ($r.Rc -eq 0 -and $r.Text -match 'не отвечает') 'GitHub не отвечает: играем с тем, что есть'
    $r = Invoke-Launcher $a 'play' 'poddelka'; Assert ($r.Text -match 'Подпись' -and $r.Text -notmatch 'Скачана') 'подделанное описание не принято'
    $r = Invoke-Launcher $a 'play' 'bitye'; Assert ($r.Text -match 'не скачалась целиком' -and $r.Rc -eq 0) 'испорченный архив не принят, старая сборка работает'
    $r = Invoke-Launcher $a 'play' 'bitye novyj'; Assert ($r.Text -match 'Скачана сборка 9\.1\.0') 'с первого адреса испорченный архив, взял со второго'
    $r = Invoke-Launcher $a 'play' 'vypusk'; Assert ($r.Text -match 'старше вашей' -and $r.Rc -eq 0) 'на старую версию не откатывается'
    [IO.File]::WriteAllText("$a\lomat.txt", ''); $r = Invoke-Launcher $a 'play' 'novyj'; Assert ($r.Rc -eq 1 -and $r.Text -notmatch 'запускается') 'сборка не встала: игру не запускает'; Remove-Item "$a\lomat.txt"; [void](Did $a)

    '--- лаунчер обновляет сам себя'
    $b = New-Player 'igrok-b' "$w\staryj.exe"; $was = (Get-FileHash "$b\Isaac-launcher.exe").Hash
    $r = Invoke-Launcher $b 'release,update-self' 'bitye'; Assert ((Get-FileHash "$b\Isaac-launcher.exe").Hash -eq $was) 'испорченный exe не взял'
    $r = Invoke-Launcher $b 'release,update-self' 'novyj'; Assert ($r.Text -match 'restart' -and (Get-FileHash "$b\Isaac-launcher.exe").Hash -eq (Get-FileHash "$w\web\novyj\Isaac-launcher.exe").Hash) 'новый exe на месте'
    $r = Invoke-Launcher $b 'release,update-self' 'novyj'; Assert ($r.Rc -eq 0 -and $r.Text -notmatch 'restart') 'новый exe работает и второй раз не обновляется'

    '--- выбор модов и обмен сборкой'
    [void](Invoke-Launcher $b 'play' 'novyj'); [void](Invoke-Launcher $a 'play' 'novyj')
    $ra = Invoke-Launcher $a 'code'; $rb = Invoke-Launcher $b 'code'; Assert ((Field $ra 'code') -match '^ISAAC-9\.1\.0-[0-9A-F]{8}$' -and (Field $ra 'code') -eq (Field $rb 'code')) "у двоих один код: $(Field $ra 'code')"
    $r = Invoke-Launcher $a 'toggle=836319872,toggle=sborka1,add=https://steamcommunity.com/sharedfiles/filedetails/?id=777000111,play,code' 'novyj'; $code = Field $r 'code'
    Assert ($code -match '^ISAAC-9\.1\.0-[0-9A-F]{8}\+1000001\+1000002-836319872$' -and $code -notmatch '-00000000') "выключил мод, добавил коллекцию: $code"
    $v = [IO.File]::ReadAllText("$a\vybor.txt", $utf8); Assert ($v -match '\+1000001 Mod 1000001' -and $v -notmatch '1000009' -and $v -notmatch 'sborka1') 'скрытый мод пропущен, обязательный не выключился'
    $r = Invoke-Launcher $b "take=смотри $code вот,play,code" 'novyj'; Assert ((Field $r 'code') -eq $code -and $r.Text -match 'такой же, как у друга') 'друг взял сборку: номер тот же'
    $r = Invoke-Launcher $b 'add=https://example.com/'; Assert ($r.Rc -eq 1 -and $r.Text -match 'Нужна ссылка') 'чужая ссылка отклонена'
    $r = Invoke-Launcher $b 'take=ISAAC-чепуха'; Assert ($r.Rc -eq 1) 'неверная строка отклонена'
    $r = Invoke-Launcher $b 'toggle=1000001,code'; Assert ((Field $r 'code') -match '-00000000\+1000002') 'после смены модов номер неизвестен, пока не нажать «Играть»'
    [void](Invoke-Launcher $b 'undo'); Assert ((Did $b) -match 'restore$') 'вернуть игру как была: вызван установщик'

    '--- цели'
    Assert (Test-Path "$w\web\vypusk\ishodniki\dannye\celi.txt") 'каталог целей попал в исходники на GitHub'
    $g = New-Player 'igrok-g' "$w\staryj.exe"; $sv = "$g\sohraneniya"; New-Item -ItemType Directory -Force $sv | Out-Null
    function Goals([string]$commands, [string]$day = '2026-07-01') { Invoke-Launcher $g $commands 'novyj' "/sohranenie `"$sv`" /data $day" }
    function Goal($r, [int]$id) { [regex]::Match($r.Text, "(?m)^goal\|$id\|(.*?)\r?$").Groups[1].Value }
    $r = Goals 'goals'; Assert ($r.Rc -eq 0 -and (Field $r 'save') -eq 'none') 'сохранения нет: лаунчер работает'
    [Sohranenie]::Pisat("$sv\rep+persistentgamedata1.dat", @(), @(), @()); $hash = (Get-FileHash "$sv\rep+persistentgamedata1.dat").Hash
    $r = Goals 'goals'; $all = [regex]::Matches($r.Text, '(?m)^goal\|(\d+)\|(\d+)\|(\d+)\|(\w+)\|(\d+)\|'); $offer = (Field $r 'offers').Split(',')
    Assert ($r.Rc -eq 0 -and (Field $r 'save') -eq '1|0|641' -and $all.Count -gt 500) "пустое сохранение прочитано, целей: $($all.Count)"
    Assert (@($all | Where-Object { [int]$_.Groups[2].Value -gt 0 -or [int]$_.Groups[3].Value -lt 1 -or ($_.Groups[4].Value -eq 'locked') -ne ($_.Groups[5].Value -ne '0') }).Count -eq 0) 'прогресс нулевой, у каждой закрытой цели сказано, с чего начать'
    Assert ($offer.Count -eq 3 -and @($offer | Select-Object -Unique).Count -eq 3 -and @($offer | Where-Object { (Goal $r $_) -notmatch '\|open\|' }).Count -eq 0) "три разные цели на день, все можно начать: $offer"
    $r2 = Goals 'goals'; $r3 = Goals 'goals,goals-more,goals'; $m = @([regex]::Matches($r3.Text, '(?m)^offers\|(.*?)\r?$') | ForEach-Object { $_.Groups[1].Value })
    Assert ((Field $r2 'offers') -eq ($offer -join ',') -and @($m[1].Split(',') | Where-Object { $_ -in $offer }).Count -eq 0) 'в тот же день цели те же, «Другие» дают новые'
    $r4 = Goals 'goals' '2026-07-02'; Assert ([IO.File]::ReadAllText("$g\moi-nastrojki.txt") -match 'goals-offer-1=2026-07-02:' -and (Field $r4 'offers').Split(',').Count -eq 3) 'на следующий день новые цели'
    # 1: Сердце Мамы. Отметки за Исаака: 41 у первого героя, 204 у Забытого, 233 у Вифании
    [Sohranenie]::Pisat("$sv\rep+persistentgamedata1.dat", @(4, 34, 390, 404), @(1, 7, 41, 1, 204, 4, 233, 0), @(75, 77))
    $r = Goals 'goals,goal-take=32,goal-take=1,goal-take=2,goal-take=42'; Assert ($r.Rc -eq 1 -and $r.Text -match 'Уже взято 3 цели') 'больше трёх целей не взять'
    $r = Goals 'goals'; Assert ((Goal $r 32) -match '^7\|10\|open' -and (Field $r 'taken') -eq '32,1,2') "прогресс из счётчика: $(Goal $r 32)"
    Assert ((Goal $r 106) -match '^1\|1\|' -and (Goal $r 393) -match '^1\|1\|' -and (Goal $r 417) -match '^0\|1\|') 'отметки героев лежат на своих местах: Исаак, Забытый, Вифания'
    $left = Goal $r 412; Assert ($left -match '^2\|4\|locked\|\d+\|\S+.*, ') "часть боссов побеждена, названы оставшиеся: $left"
    [Sohranenie]::Pisat("$sv\rep+persistentgamedata1.dat", @(4, 34, 390, 404, 32, 1), @(1, 10), @())
    $r = Goals 'goals'; Assert ($r.Text -match 'goal-done\|32' -and $r.Text -match 'goal-done\|1\r?\n' -and (Field $r 'gifts') -eq '2' -and (Field $r 'taken') -eq '2') 'две цели выполнены, два подарка, третья осталась'
    $r = Goals 'goals'; Assert ($r.Text -notmatch 'goal-done' -and (Field $r 'gifts') -eq '2') 'второй раз за то же подарка нет'
    $bytes = [IO.File]::ReadAllBytes("$sv\rep+persistentgamedata1.dat"); $bytes[40] = 1 - $bytes[40]; [IO.File]::WriteAllBytes("$sv\rep+persistentgamedata1.dat", $bytes)
    $r = Goals 'goals'; Assert ($r.Rc -eq 0 -and (Field $r 'save') -eq 'broken' -and [IO.File]::ReadAllText("$g\moi-nastrojki.txt") -match '(?m)^goals-1=2\r?$') 'испорченное сохранение: взятые цели целы'
    [Sohranenie]::Pisat("$sv\rep+persistentgamedata1.dat", @(), @(), @()); [Sohranenie]::Pisat("$sv\rep+persistentgamedata2.dat", @(4), @(), @()); (Get-Item "$sv\rep+persistentgamedata2.dat").LastWriteTime = (Get-Date).AddMinutes(1)
    $r = Goals 'goals'; $r2 = Goals 'goals,save-slot=1,goals'; Assert ((Field $r 'save') -eq '2|1|641' -and (Field $r 'taken') -eq '' -and $r2.Text -match 'save\|1\|0\|641' -and $r2.Text -match '(?m)^taken\|2\r?$') 'две ячейки: сама берёт свежую, у каждой свои цели'; Assert ($r.Text -match '(?m)^slot\|1\|0\r?$' -and $r.Text -match '(?m)^slot\|2\|1\r?$' -and $r.Text -match '(?m)^slot\|3\|empty\r?$') 'видны все три ячейки: сколько открыто и какая пустая'
    Assert ((Get-FileHash "$sv\rep+persistentgamedata1.dat").Hash -eq $hash) 'сохранение лаунчер не меняет'

    '--- друзья'
    $exeNode = @((Get-Command node -ErrorAction SilentlyContinue).Source) + @(Get-ChildItem 'C:\Program Files\Unity\Hub\Editor\*\Editor\Data\PlaybackEngines\WebGLSupport\BuildTools\Emscripten\node\node.exe' -ErrorAction SilentlyContinue | ForEach-Object { $_.FullName }) | Where-Object { $_ } | Select-Object -First 1
    if ($exeNode) {
        $env:PORT = $port + 1; $env:DATA_DIR = "$w\druzya"; $node = Start-Process $exeNode -PassThru -WindowStyle Hidden -ArgumentList "`"$l\server\server.js`""; Start-Sleep -Milliseconds 700; $s = "/server http://127.0.0.1:$($port + 1)"
        $ka = Field (Invoke-Launcher $a 'friends-on=Аня' 'novyj' $s) 'mycode'; $kb = Field (Invoke-Launcher $b 'friends-on=Боря' 'novyj' $s) 'mycode'
        Assert ($ka.Length -eq 12 -and $kb.Length -eq 12 -and $ka -ne $kb) "коды друзей: $ka, $kb"
        $pretty = $kb.Substring(0, 4) + '-' + $kb.Substring(4, 4).ToLower() + ' ' + $kb.Substring(8)
        $r = Invoke-Launcher $a "friend-add=$pretty,friends" 'novyj' $s; Assert ((Field $r 'friend') -match "^$kb\|Боря\|True\|ISAAC-9\.1\.0") 'друг добавлен, его сборка видна'
        $r = Invoke-Launcher $b 'friends' 'novyj' $s; Assert ((Field $r 'friend') -match "^$ka\|Аня\|True\|" -and (Field $r 'friend').EndsWith($code)) 'у друга я тоже появился, со своей сборкой'
        $r = Invoke-Launcher $a 'friend-add=AAAABBBBCCCC' 'novyj' $s; Assert ($r.Rc -eq 1 -and $r.Text -match 'Такого кода нет') 'неизвестный код: понятный отказ'
        $r = Invoke-Launcher $a "friend-add=$ka" 'novyj' $s; Assert ($r.Rc -eq 1 -and $r.Text -match 'собственный') 'свой код: понятный отказ'
        $node.Kill(); $r = Invoke-Launcher $a 'friends,play' 'novyj' $s; Assert ($r.Rc -eq 0) 'сервер друзей лежит: играть можно'
    } else { 'пропущено: нет node, сервер друзей не проверен' }
    if ($script:bad) { "ПЛОХО: $script:bad"; exit 1 }; 'ВСЁ ХОРОШО'
} finally {
    if ($srv) { $srv.Stop() }; if ($node -and -not $node.HasExited) { $node.Kill() }
    if (-not $Ostavit) { Start-Sleep -Milliseconds 300; Remove-Item -LiteralPath $w -Recurse -Force -ErrorAction SilentlyContinue }
}
