param([string]$Only, [string]$Work)
# Проверка установщика sborka.ps1 на копиях игры. Настоящую игру не трогает: из неё только читает.
# Каждый сценарий идёт в своей папке и отдельным процессом, все сразу. Запуск: test-sborka.ps1   Один сценарий: -Only yazyk
$ErrorActionPreference = 'Stop'; [Console]::OutputEncoding = New-Object Text.UTF8Encoding $false
$ps = Join-Path (Split-Path (Split-Path $PSScriptRoot)) 'Isaac-online-sborka\sborka.ps1'
$steam = (Get-ItemProperty 'HKCU:\Software\Valve\Steam').SteamPath
$lib = @($steam) + @([regex]::Matches([IO.File]::ReadAllText("$steam\steamapps\libraryfolders.vdf"), '"path"\s+"([^"]+)"') | ForEach-Object { $_.Groups[1].Value -replace '\\\\', '\' }) | Where-Object { Test-Path "$_\steamapps\appmanifest_250900.acf" } | Select-Object -First 1
$realGame = "$lib\steamapps\common\The Binding of Isaac Rebirth"; $realShop = "$lib\steamapps\workshop\content\250900"

if (-not $Only) {
    $all = 'obychnaya', 'yazyk', 'vybor', 'slomannyj', 'vernut', 'novaya-igra'
    # Песочницы лежат на диске с игрой: большой архив подключается жёсткой ссылкой и места не занимает.
    $Work = "$lib\isaac-sborka-testy-$PID"; New-Item -ItemType Directory -Force $Work | Out-Null
    try {
        $run = foreach ($s in $all) { @{ Name = $s; P = Start-Process powershell.exe -PassThru -WindowStyle Hidden -RedirectStandardOutput "$Work\$s.txt" -RedirectStandardError "$Work\$s.err" -ArgumentList "-NoProfile -ExecutionPolicy Bypass -File `"$PSCommandPath`" -Only $s -Work `"$Work\$s`"" } }
        $bad = 0
        foreach ($r in $run) { [void]$r.P.Handle; if (-not $r.P.WaitForExit(240000)) { $r.P.Kill() }; $t = @(Get-Content "$Work\$($r.Name).txt" -Encoding UTF8) + @(Get-Content "$Work\$($r.Name).err" -Encoding UTF8); $t | ForEach-Object { "$($r.Name): $_" }; if (-not ($t -match '^GOTOVO$') -or $t -match '^NET ') { $bad++ } }
        if ($bad) { "ПЛОХО: сценариев с ошибками $bad"; exit 1 }; 'ВСЁ ХОРОШО'
    } finally { Remove-Item -LiteralPath $Work -Recurse -Force -ErrorAction SilentlyContinue }
    exit 0
}

[Console]::OutputEncoding = New-Object Text.UTF8Encoding $false
function Assert($ok, $what) { if ($ok) { "da  $what" } else { "NET $what" } }
function New-Game([string]$name) {
    $g = "$Work\$name"; New-Item -ItemType Directory -Force "$g\resources\packed", "$g\mods", "$g\mods-backup" | Out-Null
    New-Item -ItemType HardLink -Path "$g\resources\packed\afterbirthp.a" -Value "$realGame\resources\packed\afterbirthp.a" | Out-Null
    $exe = if (Test-Path "$realGame\isaac-ng.exe.original-J527") { "$realGame\isaac-ng.exe.original-J527" } else { "$realGame\isaac-ng.exe" }
    $ru = if (Test-Path "$realGame\repentance_ru.a.original") { "$realGame\repentance_ru.a.original" } else { "$realGame\resources\packed\repentance_ru.a" }
    Copy-Item $exe "$g\isaac-ng.exe"; Copy-Item $ru "$g\resources\packed\repentance_ru.a"; $g
}
function New-Shop { $w = "$Work\masterskaya"; New-Item -ItemType Directory -Force $w | Out-Null; Get-ChildItem $realShop -Directory | ForEach-Object { New-Item -ItemType Junction -Path "$w\$($_.Name)" -Value $_.FullName | Out-Null }; $w }
function Write-Choice([string]$name, [string[]]$lines) { $f = "$Work\$name.txt"; [IO.File]::WriteAllLines($f, $lines); $f }
# Запуск установщика: код возврата, строки и номер сборки
function Invoke-Sborka([string]$game, [string]$choice, [string]$keys = '', [string]$shop = $realShop) {
    $o = & powershell.exe -NoProfile -ExecutionPolicy Bypass -Command "[Console]::OutputEncoding=New-Object Text.UTF8Encoding `$false; & '$ps' -GameDir '$game' -WorkshopDir '$shop' -Choice '$choice' $keys; exit `$LASTEXITCODE"
    @{ Rc = $LASTEXITCODE; Text = $o -join "`n"; Number = [regex]::Match($o -join "`n", '(?m)^#number\|([0-9A-F]{8})').Groups[1].Value }
}
function Test-On([string]$game, [string]$folder) { (Test-Path "$game\mods\$folder") -and -not (Test-Path "$game\mods\$folder\disable.it") }
New-Item -ItemType Directory -Force $Work | Out-Null
$ruAll = Write-Choice 'ru' @('lang=ru'); $enAll = Write-Choice 'en' @('lang=en')

switch ($Only) {
    'obychnaya' {
        $g = New-Game 'igra'; New-Item -ItemType Directory "$g\mods\chuzhoj" | Out-Null
        $a = Invoke-Sborka $g $ruAll; $b = Invoke-Sborka $g $ruAll '-CheckOnly'; $n = Invoke-Sborka $g $ruAll '-NumberOnly'
        Assert ($a.Rc -eq 0) 'обычная установка проходит'; Assert ($b.Rc -eq 0) "после неё проверка чистая $(if ($b.Rc) { $b.Text })"
        Assert ($a.Number -and $a.Number -eq $b.Number -and $a.Number -eq $n.Number) "номер один и тот же: $($a.Number)"
        Assert (-not (Test-On $g 'chuzhoj')) 'чужой мод выключен'
        Remove-Item "$g\mods\minimapi\metadata.xml"; Assert ((Invoke-Sborka $g $ruAll '-CheckOnly').Rc -eq 1) 'испорченный мод замечен'
    }
    'yazyk' {
        $g = New-Game 'igra'; $en = Invoke-Sborka $g $enAll; $ru = Invoke-Sborka $g $ruAll '-NumberOnly'
        Assert ($en.Rc -eq 0) 'английская установка проходит'; Assert ($en.Number -eq $ru.Number) 'номер от языка не зависит'
        Assert ($en.Text -notmatch '[а-яё]{3}') "сообщения по-английски"
        Assert (-not (Test-Path "$g\mods\russkiy_perevod")) 'перевода нет'; Assert ((Get-FileHash "$g\resources\packed\repentance_ru.a").Hash -eq (Get-FileHash $(if (Test-Path "$realGame\repentance_ru.a.original") { "$realGame\repentance_ru.a.original" } else { "$realGame\resources\packed\repentance_ru.a" })).Hash) 'архив языка не тронут'
        Assert ((Invoke-Sborka $g $ruAll '-CheckOnly').Rc -eq 1) 'смена языка замечена'; Assert ((Invoke-Sborka $g $ruAll).Rc -eq 0) 'переход на русский'
        Assert (Test-On $g 'russkiy_perevod') 'перевод поставлен'; Assert ((Invoke-Sborka $g $enAll).Rc -eq 0) 'переход на английский'; Assert (-not (Test-On $g 'russkiy_perevod')) 'перевод выключен'
    }
    'vybor' {
        # Любые два мода не из сборки, которые уже скачаны
        $base = [regex]::Matches([IO.File]::ReadAllText($ps), "Id='(\d+)'") | ForEach-Object { $_.Groups[1].Value }
        $extra = @(Get-ChildItem $realShop -Directory | Where-Object { $_.Name -notin $base -and (Test-Path "$($_.FullName)\metadata.xml") -and ([IO.File]::ReadAllText("$($_.FullName)\metadata.xml") -match '<id>\s*\d+\s*</id>') } | Select-Object -First 2 | ForEach-Object Name)
        $x = Write-Choice 'x' @('lang=ru', '-2490145239', '-836319872', "+$($extra[0]) Pervyj", "+$($extra[1])"); $y = Write-Choice 'y' @("+$($extra[1])", '-836319872', "+$($extra[0])", '-2490145239', 'lang=en')
        $g = New-Game 'igra'; $all = Invoke-Sborka $g $ruAll; $a = Invoke-Sborka $g $x; $b = Invoke-Sborka $g $y '-NumberOnly'
        Assert ($a.Rc -eq 0) 'сборка с выбором ставится'; Assert ($a.Number -ne $all.Number) 'другой набор, другой номер'; Assert ($a.Number -eq $b.Number) 'тот же набор в другом порядке, тот же номер'
        Assert (-not (Test-On $g 'every copy of repentance is personalized')) 'выключенный мод выключен'; Assert (([regex]::Matches($a.Text, "(?m)^#mod\|($($extra -join '|'))\|ok\|(green|yellow|red)\|")).Count -eq 2) 'у добавленных модов есть оценка'
        $lua = [IO.File]::ReadAllText("$g\mods\sborka_proverka\main.lua"); Assert ($lua.Contains($a.Number) -and $lua -notmatch '"EID"' -and $lua -match '"MinimapAPI"') 'проверка сборок знает номер и выключенные моды'
        $lock = Write-Choice 'z' @('-sborka2', '-3832261424'); Assert ((Invoke-Sborka $g $lock '-NumberOnly').Number -eq $all.Number) 'обязательные моды не выключаются'
        $c = Invoke-Sborka $g $ruAll; Assert ($c.Rc -eq 0 -and $c.Number -eq $all.Number -and (Test-On $g 'every copy of repentance is personalized')) 'возврат к полной сборке'
    }
    'slomannyj' {
        # Один мод обновился так, что правка не подходит, второго в Мастерской больше нет
        $w = New-Shop; [IO.Directory]::Delete("$w\2887926286"); Copy-Item "$realShop\2887926286" "$w\2887926286" -Recurse; Add-Content "$w\2887926286\main.lua" 'local indicator = data.IndicatorBrim[index + 1]'; [IO.Directory]::Delete("$w\2406535024")
        $g = New-Game 'igra'; $a = Invoke-Sborka $g $ruAll '' $w; $b = Invoke-Sborka $g $enAll '-NumberOnly' $w
        Assert ($a.Rc -eq 0) 'сборка ставится без двух модов'; Assert ($a.Text -match '#mod\|2887926286\|skipped' -and $a.Text -match '#mod\|2406535024\|skipped') 'пропущенные названы'
        Assert ($a.Number -eq $b.Number) 'у второго игрока с той же бедой номер тот же'; $c = Invoke-Sborka $g $ruAll '-CheckOnly' $w; Assert ($c.Rc -eq 0) "проверка чистая, круга нет $(if ($c.Rc) { $c.Text })"
        Get-ChildItem $w -Directory | Where-Object { $_.Attributes -band [IO.FileAttributes]::ReparsePoint } | ForEach-Object { [IO.Directory]::Delete($_.FullName) }
    }
    'vernut' {
        $g = New-Game 'igra'; New-Item -ItemType Directory "$g\mods\chuzhoj" | Out-Null; $h = (Get-FileHash "$g\isaac-ng.exe").Hash; $r = (Get-FileHash "$g\resources\packed\repentance_ru.a").Hash
        [void](Invoke-Sborka $g $ruAll); Assert ((Get-FileHash "$g\isaac-ng.exe").Hash -ne $h) 'файл игры изменён'
        $a = Invoke-Sborka $g $ruAll '-Restore'; Assert ($a.Rc -eq 0 -and (Get-FileHash "$g\isaac-ng.exe").Hash -eq $h) 'файл игры возвращён'; Assert ((Get-FileHash "$g\resources\packed\repentance_ru.a").Hash -eq $r) 'язык возвращён'
        Assert (Test-On $g 'chuzhoj') 'чужой мод снова включён'; Assert (-not (Test-On $g 'minimapi')) 'моды сборки выключены'
        Assert ((Invoke-Sborka $g $ruAll).Rc -eq 0 -and (Test-On $g 'minimapi') -and -not (Test-On $g 'chuzhoj')) 'сборка ставится снова'
    }
    'novaya-igra' {
        $g = New-Game 'igra'; $e = [Text.Encoding]::GetEncoding(28591); $t = $e.GetString([IO.File]::ReadAllBytes("$g\isaac-ng.exe")); [IO.File]::WriteAllBytes("$g\isaac-ng.exe", $e.GetBytes($t.Replace('.J527', '.J999')))
        $h = (Get-FileHash "$g\isaac-ng.exe").Hash; $a = Invoke-Sborka $g $ruAll
        Assert ($a.Rc -eq 1 -and $a.Text -match '(?m)^#newgame') 'новая версия игры замечена'; Assert ((Get-FileHash "$g\isaac-ng.exe").Hash -eq $h) 'незнакомый файл игры не тронут'
    }
}
'GOTOVO'
