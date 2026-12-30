param([string]$Sborka = (Join-Path (Split-Path $PSScriptRoot) 'Isaac-online-sborka'))
# Делает KARTINKI.txt: маленькие картинки модов для списка в лаунчере, строки "номер|data:image/jpeg;base64,...".
# Берёт адреса картинок из MODY.txt. Уже готовые строки не трогает, пока адрес картинки не сменился (он записан в конце строки),
# поэтому второй запуск проходит мгновенно. Вызывается из vylozhit.ps1, руками запускать не обязательно.
$ErrorActionPreference = 'Stop'; $utf8 = New-Object Text.UTF8Encoding $false; $side = 80
Add-Type -AssemblyName System.Drawing; [Net.ServicePointManager]::SecurityProtocol = 'Tls12'
$out = Join-Path $Sborka 'KARTINKI.txt'; $ready = @{}
if (Test-Path -LiteralPath $out) { foreach ($l in [IO.File]::ReadAllLines($out, $utf8)) { $p = $l.Split('|'); if ($p.Count -eq 3) { $ready["$($p[0])|$($p[2])"] = $p[1] } } }

function Shrink([byte[]]$bytes) {   # квадрат из середины, для GIF берётся первый кадр
    $ms = New-Object IO.MemoryStream(,$bytes); $im = [Drawing.Image]::FromStream($ms)
    $b = New-Object Drawing.Bitmap $side, $side; $g = [Drawing.Graphics]::FromImage($b)
    try {
        $g.InterpolationMode = 'HighQualityBicubic'; $g.PixelOffsetMode = 'HighQuality'; $g.Clear([Drawing.Color]::FromArgb(12, 15, 23))
        $s = [math]::Min($im.Width, $im.Height)
        $g.DrawImage($im, (New-Object Drawing.Rectangle 0, 0, $side, $side), [int](($im.Width - $s) / 2), [int](($im.Height - $s) / 2), $s, $s, [Drawing.GraphicsUnit]::Pixel)
        $jpg = [Drawing.Imaging.ImageCodecInfo]::GetImageEncoders() | Where-Object { $_.MimeType -eq 'image/jpeg' }
        $q = New-Object Drawing.Imaging.EncoderParameters 1; $q.Param[0] = New-Object Drawing.Imaging.EncoderParameter ([Drawing.Imaging.Encoder]::Quality), ([long]82)
        $res = New-Object IO.MemoryStream; $b.Save($res, $jpg, $q); return 'data:image/jpeg;base64,' + [Convert]::ToBase64String($res.ToArray())
    } finally { $g.Dispose(); $b.Dispose(); $im.Dispose(); $ms.Dispose() }
}

$lines = @(); $new = 0
foreach ($l in [IO.File]::ReadAllLines((Join-Path $Sborka 'MODY.txt'), $utf8)) {
    $p = $l.Split('|'); if ($p.Count -lt 5 -or -not $p[3]) { continue }
    $id = $p[0]; $url = $p[3]; $data = $ready["$id|$url"]
    if (-not $data) {
        try {
            $bytes = if ($url.StartsWith('ui:')) { [IO.File]::ReadAllBytes((Join-Path $PSScriptRoot "src\ui\$($url.Substring(3))")) } else { (New-Object Net.WebClient).DownloadData($url) }
            $data = Shrink $bytes; $new++
        } catch { Write-Host "  [!] картинка мода ${id}: $($_.Exception.Message)" -ForegroundColor Yellow; continue }
    }
    $lines += "$id|$data|$url"
}
$text = ($lines -join "`n") + "`n"
if (-not (Test-Path -LiteralPath $out) -or [IO.File]::ReadAllText($out, $utf8) -ne $text) { [IO.File]::WriteAllText($out, $text, $utf8) }
Write-Host "  [OK] картинок $($lines.Count), новых $new, $([math]::Round($text.Length / 1KB)) КБ"
