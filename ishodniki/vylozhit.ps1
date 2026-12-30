param([string]$Kuda, [switch]$BezProverki)
# Выкладывает сборку на GitHub: проверяет её на этом компьютере, подписывает и отправляет. Работает только у хозяина ключа.
# Запускается кнопкой «Выложить сборку» в лаунчере.
#   -Kuda <папка>, -BezProverki   для проверок: сложить файлы в папку и никуда не отправлять.
# Что получается: versiya.txt (подписанное описание), sborka-X.zip, Isaac-launcher.exe, README.md с картинками и ishodniki - исходники.
# Имена строк в versiya.txt читает и старый лаунчер 1.0.1: переименовывать их нельзя, добавлять новые можно.
$ErrorActionPreference = 'Stop'
$here = $PSScriptRoot; $dir = Join-Path (Split-Path $here) 'Isaac-online-sborka'; $utf8 = New-Object Text.UTF8Encoding $false
$goodName = '^[A-Za-z0-9-]{1,60}\.(ps1|cmd|lua|txt|xml)$'
Add-Type -AssemblyName System.IO.Compression
function Write-Ok($t) { Write-Host "[OK] $t" }
function Stop-Vse($t) { Write-Host "[!!] $t"; exit 1 }
function Get-Sha([byte[]]$b) { $s = [Security.Cryptography.SHA256]::Create(); try { [BitConverter]::ToString($s.ComputeHash($b)).Replace('-', '') } finally { $s.Dispose() } }

$cfg = [IO.File]::ReadAllText((Join-Path $here 'nastrojki.json'), $utf8) | ConvertFrom-Json
if (-not $Kuda -and -not $cfg.akkaunt) { Stop-Vse 'Аккаунт GitHub ещё не задан: sobrat.ps1 -Akkaunt <имя>.' }
$exe = Join-Path $here 'Isaac-launcher.exe'

# 1. Сборка должна стоять и работать у самого хозяина
$kod = '00000000'
if (-not $BezProverki) {
    Write-Host 'Проверяю сборку на этом компьютере...'
    $sborka = Join-Path $dir 'sborka.ps1'; $vybor = Join-Path $here 'vybor.txt'
    $keys = @('-CheckOnly'); if (Test-Path -LiteralPath $vybor) { $keys += '-Choice', $vybor }   # хозяин мог выключить часть модов у себя
    $out = & powershell.exe -NoProfile -ExecutionPolicy Bypass -File $sborka @keys
    if ($LASTEXITCODE) { $out | Select-Object -Last 12 | ForEach-Object { Write-Host "  $_" }; Stop-Vse 'Сборка на этом компьютере не в порядке. Сначала «Играть» или «Поставить заново».' }
    $out = & powershell.exe -NoProfile -ExecutionPolicy Bypass -File $sborka -NumberOnly   # номер полной сборки, без личного выбора
    $kod = [regex]::Match($out -join "`n", 'Отпечаток модов: ([0-9A-F]{8})').Groups[1].Value
    if (-not $kod) { Stop-Vse 'Не нашёл отпечаток модов.' }
    # KODY-MODOV.txt: по нему видно, какой именно мод отличается, если номера у двоих разные
    $list = @($out | ForEach-Object { if ("$_" -match '^\s*\[OK\] (\[[0-9A-F]{8}\] .+?)\s*$') { $Matches[1] } })
    $v0 = [regex]::Match([IO.File]::ReadAllText($sborka), "(?m)^\`$Versiya = '(\d+\.\d+\.\d+)'").Groups[1].Value
    [IO.File]::WriteAllText((Join-Path $dir 'KODY-MODOV.txt'), ((@("ВЕРСИЯ СБОРКИ: $v0", "Отпечаток модов: $kod", 'Если версии одинаковые, а отпечатки нет, сравните строки: отличается тот мод, у которого другой отпечаток.', '') + $list) -join "`r`n") + "`r`n", (New-Object Text.UTF8Encoding $true))
}
$ver = [regex]::Match([IO.File]::ReadAllText((Join-Path $dir 'sborka.ps1')), "(?m)^\`$Versiya = '(\d+\.\d+\.\d+)'").Groups[1].Value
if (-not $ver) { Stop-Vse 'В sborka.ps1 нет номера версии.' }

& (Join-Path $here 'kartinki.ps1') -Sborka $dir

# 2. Архив. Время файлов закреплено, поэтому одинаковая сборка даёт одинаковый архив.
$all = @(Get-ChildItem -LiteralPath $dir -Force | Sort-Object Name)
$odd = @($all | Where-Object { $_.PSIsContainer -or $_.Name -notmatch $goodName }); if ($odd.Count) { Stop-Vse "В папке сборки лишнее: $($odd.Name -join ', ')" }
$ms = New-Object IO.MemoryStream; $za = New-Object IO.Compression.ZipArchive($ms, [IO.Compression.ZipArchiveMode]::Create, $true)
foreach ($f in $all) { $e = $za.CreateEntry($f.Name); $e.LastWriteTime = [DateTimeOffset]'2026-01-01T00:00:00+00:00'; $b = [IO.File]::ReadAllBytes($f.FullName); $s = $e.Open(); $s.Write($b, 0, $b.Length); $s.Dispose() }
$za.Dispose(); $zip = $ms.ToArray(); $sha = Get-Sha $zip

# 3. Папка, которую увидят все
$git = 'C:\Program Files\Git\cmd\git.exe'; if (-not (Test-Path $git)) { $git = (Get-Command git -ErrorAction SilentlyContinue).Source }
$repo = if ($Kuda) { $Kuda } else { Join-Path $here 'github' }
$env:GIT_TERMINAL_PROMPT = '0'
function Invoke-Git([string[]]$a) { $ErrorActionPreference = 'Continue'; $o = & $git -C $repo @a 2>&1 | ForEach-Object { "$_" }; if ($LASTEXITCODE) { $o | Select-Object -Last 6 | ForEach-Object { Write-Host "  $_" }; Stop-Vse "git $($a[0]) не сработал." }; $o }
if (-not $Kuda) {
    if (-not $git) { Stop-Vse 'Нет программы Git.' }
    $url = "https://github.com/$($cfg.akkaunt)/$($cfg.repo).git"
    if (-not (Test-Path -LiteralPath "$repo\.git")) { New-Item -ItemType Directory -Force $repo | Out-Null; [void](Invoke-Git @('init', '-b', 'main')); [void](Invoke-Git @('remote', 'add', 'origin', $url)) }
    [void](Invoke-Git @('remote', 'set-url', 'origin', $url))
} else { New-Item -ItemType Directory -Force $repo | Out-Null }

$mf = Join-Path $repo 'versiya.txt'
if (Test-Path -LiteralPath $mf) {
    $was = [IO.File]::ReadAllText($mf); $wv = [regex]::Match($was, '(?m)^versiya=(\S+)').Groups[1].Value; $ws = [regex]::Match($was, '(?m)^sha256=(\S+)').Groups[1].Value
    if ([version]$ver -lt [version]$wv) { Stop-Vse "Уже выложена версия $wv, а здесь $ver." }
    if ($ver -eq $wv -and $sha -ne $ws) { Stop-Vse "Файлы сборки изменились, а номер прежний ($ver). Поднимите `$Versiya в sborka.ps1." }
}
Get-ChildItem -LiteralPath $repo -Filter 'sborka-*.zip' | Remove-Item
[IO.File]::WriteAllBytes((Join-Path $repo "sborka-$ver.zip"), $zip)
$xb = [IO.File]::ReadAllBytes($exe); [IO.File]::WriteAllBytes((Join-Path $repo 'Isaac-launcher.exe'), $xb); $xv = [Diagnostics.FileVersionInfo]::GetVersionInfo($exe).FileVersion -replace '\.0$', ''
if ($xv -ne $cfg.launcher) { Stop-Vse "Лаунчер собран как $xv, а в nastrojki.json $($cfg.launcher). Запустите sobrat.ps1." }
$server = if ($cfg.server) { "server=$($cfg.server)`n" } else { '' }   # адрес сервера друзей; нет его - лаунчер прячет список друзей
$body = "versiya=$ver`nfajl=sborka-$ver.zip`nsha256=$sha`nrazmer=$($zip.Length)`nkod=$kod`nlauncher=$xv`nlauncher-sha256=$(Get-Sha $xb)`nlauncher-razmer=$($xb.Length)`n$server"
$rsa = New-Object Security.Cryptography.RSACryptoServiceProvider; $rsa.PersistKeyInCsp = $false; $rsa.FromXmlString([IO.File]::ReadAllText((Join-Path $here 'zakrytyj-klyuch.xml'), $utf8))
if ($rsa.PublicOnly) { Stop-Vse 'В zakrytyj-klyuch.xml нет закрытого ключа.' }
if ($rsa.ToXmlString($false) -ne $cfg.klyuch) { Stop-Vse 'Закрытый ключ не подходит к открытому в nastrojki.json: лаунчеры друзей такую сборку не примут.' }
[IO.File]::WriteAllText($mf, $body + 'podpis=' + [Convert]::ToBase64String($rsa.SignData($utf8.GetBytes($body), 'SHA256')) + "`n", $utf8)
[IO.File]::WriteAllText((Join-Path $repo '.gitattributes'), "* -text`n", $utf8)   # git не должен менять ни байта: иначе не сойдётся подпись
Copy-Item -LiteralPath (Join-Path $here 'README.md') -Destination $repo -Force
foreach ($n in 'ishodniki', 'kartinki') { if (Test-Path -LiteralPath "$repo\$n") { Remove-Item -LiteralPath "$repo\$n" -Recurse -Force }; New-Item -ItemType Directory -Force "$repo\$n" | Out-Null }
Copy-Item "$here\kartinki\*.png" "$repo\kartinki"
foreach ($n in 'kod', 'okno', 'risunki', 'dannye', 'app.manifest') { Copy-Item -LiteralPath "$here\src\$n" -Destination "$repo\ishodniki" -Recurse }
foreach ($n in 'server', 'testy', 'sobrat.ps1', 'vylozhit.ps1', 'kartinki.ps1', 'KAK-USTROENO.md') { Copy-Item -LiteralPath "$here\$n" -Destination "$repo\ishodniki" -Recurse }

# 4. Личного в открытой папке быть не должно
$me = $env:USERNAME; $bad = @('765611\d{11}', '10977524\d{10}', 'C:\\Users\\\w', '@gmail', '@mail\.ru', '<D>', [regex]::Escape($me)) | Where-Object { $_ }
foreach ($f in @(Get-ChildItem -LiteralPath $repo -Recurse -File) + $all) {
    if ($f.Name -eq 'vylozhit.ps1') { continue }   # в нём самом записано, что искать
    $x = [IO.File]::ReadAllBytes($f.FullName); $t = [Text.Encoding]::UTF8.GetString($x) + [Text.Encoding]::Unicode.GetString($x)
    foreach ($w in $bad) { if ($t -match $w) { Stop-Vse "В $($f.Name) нашлось личное, ничего не отправляю." } }
}
# Запасной архив для друга без лаунчера: те же файлы, а в промпте для его агента новые числа
if (-not $Kuda) {
    $root = Split-Path $here; [IO.File]::WriteAllBytes((Join-Path $root 'Isaac-online-sborka-dlya-druga.zip'), $zip)
    $pf = Join-Path $root 'PROMPT-DLYA-AGENTA-DRUGA.txt'
    if (Test-Path -LiteralPath $pf) {
        $p = [IO.File]::ReadAllText($pf, $utf8); $p2 = $p -replace '(?m)^(SHA256 архива: )[0-9A-F]{64}', "`${1}$sha" -replace '(ВЕРСИЯ СБОРКИ: |Версия должна остаться )\d+\.\d+\.\d+', "`${1}$ver"
        if ($p2 -ne $p) { [IO.File]::WriteAllText($pf, $p2, $utf8) }
    }
}
Write-Ok "Собрано и подписано: сборка $ver, лаунчер $xv"
if ($Kuda) { exit 0 }

# 5. Отправка. При первом разе Git откроет окно входа в GitHub.
[void](Invoke-Git @('add', '-A'))
if (-not (Invoke-Git @('status', '--porcelain'))) { Write-Host 'Файлы те же, что в прошлый раз.' }
else { [void](Invoke-Git @('-c', 'user.name=Isaac sborka', '-c', 'user.email=sborka@localhost', 'commit', '-m', "Сборка $ver, лаунчер $xv")) }
Write-Host 'Отправляю на GitHub...'
[void](Invoke-Git @('push', '-u', 'origin', 'main'))
Write-Ok "Выложено: https://github.com/$($cfg.akkaunt)/$($cfg.repo)"
