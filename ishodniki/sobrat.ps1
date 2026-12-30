param([string]$Akkaunt, [string]$Repo = 'isaac-sborka', [string]$Versiya, [string]$Kuda, [string]$Nomer, [string]$Klyuch)
# Собирает Isaac-launcher.exe компилятором, который уже есть в Windows.
#   src\kod - программа, src\okno - страница окна, src\dannye - каталог целей, их значки и подарки, src\ui - готовые картинки, src\risunki - чем они нарисованы.
#   -Akkaunt <имя>    один раз: имя аккаунта GitHub, оно запоминается в nastrojki.json.
#   -Versiya 1.0.1    новый номер лаунчера: тогда лаунчер друга обновит и сам себя.
#   -Kuda, -Nomer, -Klyuch   для проверок: другой файл, номер и открытый ключ.
$ErrorActionPreference = 'Stop'
$here = $PSScriptRoot; $src = Join-Path $here 'src'; $utf8 = New-Object Text.UTF8Encoding $false
$cfgFile = Join-Path $here 'nastrojki.json'
$cfg = [IO.File]::ReadAllText($cfgFile, $utf8) | ConvertFrom-Json
$c = @{ akkaunt = [string]$cfg.akkaunt; repo = [string]$cfg.repo; klyuch = [string]$cfg.klyuch; launcher = [string]$cfg.launcher; server = [string]$cfg.server }
if ($Akkaunt) { if ($Akkaunt -notmatch '^[A-Za-z0-9-]{1,39}$') { throw 'Это не похоже на имя аккаунта GitHub.' }; $c.akkaunt = $Akkaunt; $c.repo = $Repo }
if ("$Versiya$Nomer" -and "$Versiya$Nomer" -notmatch '^\d+\.\d+\.\d+$') { throw 'Версия пишется так: 1.0.1' }
if ($Versiya) { $c.launcher = $Versiya } elseif ($c.launcher -notmatch '^\d+\.\d+\.\d+$') { $c.launcher = '1.0.0' }
if ($c.akkaunt -ne $cfg.akkaunt -or $c.repo -ne $cfg.repo -or $c.launcher -ne $cfg.launcher) { [IO.File]::WriteAllText($cfgFile, ($c | ConvertTo-Json -Compress), $utf8) }

$tmp = Join-Path $env:TEMP "isaac-launcher-sborka-$PID"; New-Item -ItemType Directory -Force "$tmp\ui", "$tmp\kadry" | Out-Null
try {
    $csc = Join-Path $env:SystemRoot 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
    # Картинки рисуются один раз: перерисовать - удалить src\ui.
    $ui = Join-Path $src 'ui'
    if (-not (Test-Path -LiteralPath "$ui\logo.png")) {
        $ff = @('C:\Program Files\ShareX\ffmpeg.exe', (Get-Command ffmpeg -ErrorAction SilentlyContinue).Source) | Where-Object { $_ -and (Test-Path $_) } | Select-Object -First 1
        if (-not $ff) { throw 'Нужен ffmpeg, чтобы собрать анимации.' }
        & $csc /nologo /codepage:65001 "/out:$tmp\Risunki.exe" /r:System.Drawing.dll "$src\risunki\Risunki.cs" "$src\risunki\Risunki2.cs"; if ($LASTEXITCODE) { throw 'Risunki.cs не собрался' }
        # Второй раз рисуем по-английски и берём только картинки с надписями.
        & "$tmp\Risunki.exe" "$tmp\kadry"; & "$tmp\Risunki.exe" "$tmp\kadry-en" en; if ($LASTEXITCODE) { throw 'картинки не нарисовались' }
        foreach ($k in 'logo', 'logo-kosmos', 'deviz', 'bilet', 'k-ie', 'k-800', 'k-bloknot', 'k-modem', 'mod-predmet') { Copy-Item "$tmp\kadry-en\$k-en.png" "$tmp\kadry" -ErrorAction Stop }
        Copy-Item "$tmp\kadry-en\banner-en_*.png" "$tmp\kadry"
        New-Item -ItemType Directory -Force $ui | Out-Null
        $fps = @{ ajzek = 8; ogon = 12; fon = 2; raduga = 12; strojka = 8; new = 3; girlyanda = 2; moneta = 8; serdce = 2; 'k-isaac' = 2; pk = 5; master = 5; kosmos = 2; raketa = 10; tarelka = 5; zvezda = 10; blesk = 4; banner = 1; 'banner-en' = 1; pochta = 8 }
        foreach ($k in $fps.Keys) {
            & $ff -v error -y -framerate $fps[$k] -i "$tmp\kadry\${k}_%02d.png" -filter_complex 'split[a][b];[a]palettegen=reserve_transparent=1[p];[b][p]paletteuse=dither=none:alpha_threshold=128' -loop 0 "$ui\$k.gif"; if ($LASTEXITCODE) { throw "анимация $k" }
        }
        Get-ChildItem "$tmp\kadry" -File | Where-Object { $_.Name -notmatch '_\d\d\.png$' } | Copy-Item -Destination $ui
    }
    $n = if ($Nomer) { $Nomer } else { $c.launcher }; $key = if ($Klyuch) { $Klyuch } else { $c.klyuch }
    $who = if ($c.akkaunt) { $c.akkaunt } else { 'akkaunt-ne-zadan' }; $rp = if ($c.repo) { $c.repo } else { $Repo }
    $adresa = "https://raw.githubusercontent.com/$who/$rp/main/ https://cdn.jsdelivr.net/gh/$who/$rp@main/"
    [IO.File]::WriteAllText("$tmp\nastrojki.txt", "adresa=$adresa`nlauncher=$n`nklyuch=$key`n", $utf8)
    [IO.File]::WriteAllText("$tmp\Versiya.cs", "[assembly: System.Reflection.AssemblyVersion(`"$n.0`")]", $utf8)
    $out = if ($Kuda) { $Kuda } else { Join-Path $here 'Isaac-launcher.exe' }
    # Если лаунчер сейчас открыт, его файл нельзя перезаписать, но можно переименовать. Старый уберёт сам лаунчер при следующем запуске.
    if (Test-Path -LiteralPath $out) { try { [IO.File]::Delete($out) } catch { $st = "$out.staryj"; if (Test-Path -LiteralPath $st) { $st = "$out.$(Get-Date -Format HHmmss).staryj" }; Move-Item -LiteralPath $out -Destination $st } }
    $res = @("/res:$tmp\nastrojki.txt,nastrojki.txt", "/res:$src\dannye\celi.txt,celi.txt", "/res:$src\dannye\risunki.txt,risunki.txt", "/res:$src\dannye\podarki.txt,podarki.txt") + @(Get-ChildItem (Join-Path $src 'okno') -File | ForEach-Object { "/res:$($_.FullName),ui.$($_.Name)" }) + @(Get-ChildItem $ui -File | Where-Object { $_.Extension -ne '.ico' } | ForEach-Object { "/res:$($_.FullName),ui.$($_.Name)" })
    & $csc /nologo /utf8output /codepage:65001 /target:winexe /optimize+ /warn:4 "/out:$out" "/win32icon:$ui\ikonka.ico" "/win32manifest:$src\app.manifest" /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.IO.Compression.dll /r:System.Web.Extensions.dll @res "$src\kod\*.cs" "$tmp\Versiya.cs"
    if ($LASTEXITCODE) { throw 'лаунчер не собрался, ошибки выше' }
    Write-Host "  [OK] $out, версия лаунчера $n, $([math]::Round((Get-Item $out).Length / 1KB)) КБ, GitHub: $who/$rp"
} finally { Remove-Item -LiteralPath $tmp -Recurse -Force -ErrorAction SilentlyContinue }
