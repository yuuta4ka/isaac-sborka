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
    $r = Invoke-Launcher $a 'play'; Assert ($r.Rc -eq 0 -and $r.Text -match 'Скачана версия 9\.0\.0' -and (Did $a) -match 'install') "первый запуск: скачал, поставил $(if ($r.Rc) { $r.Text })"
    $r = Invoke-Launcher $a 'play'; Assert ($r.Rc -eq 0 -and $r.Text -match 'самая свежая' -and (Did $a) -eq 'check') 'второй запуск: только проверка, ничего не ставит'
    $r = Invoke-Launcher $a 'play' 'net-takogo'; Assert ($r.Rc -eq 0 -and $r.Text -match 'не отвечает') 'GitHub не отвечает: играем с тем, что есть'
    $r = Invoke-Launcher $a 'play' 'poddelka'; Assert ($r.Text -match 'Подпись' -and $r.Text -notmatch 'Скачана') 'подделанное описание не принято'
    $r = Invoke-Launcher $a 'play' 'bitye'; Assert ($r.Text -match 'не скачалась целиком' -and $r.Rc -eq 0) 'испорченный архив не принят, старая сборка работает'
    $r = Invoke-Launcher $a 'play' 'bitye novyj'; Assert ($r.Text -match 'Скачана версия 9\.1\.0') 'с первого адреса испорченный архив, взял со второго'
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
