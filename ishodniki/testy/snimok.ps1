param([string]$Exe, [string]$Out, [string[]]$Shots, [int]$Width = 900, [int]$Height = 800, [string]$Extra = '')
# Снимает окно лаунчера, не выводя его вперёд. Каждый снимок: "имя|страница|тема|язык|дата". Пример:
#   snimok.ps1 -Exe ..\Isaac-launcher.exe -Out снимки -Shots 'glavnaya|home|pokoj|ru|2026-12-31','mody|mods|win95|en|2026-07-01'
# Ошибки страницы печатаются словом NET.
$ErrorActionPreference = 'Stop'; [Console]::OutputEncoding = New-Object Text.UTF8Encoding $false
Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @'
using System; using System.Drawing; using System.Runtime.InteropServices; using System.Text;
public static class Snimok {
    public delegate bool Kazhdoe(IntPtr h, IntPtr l);
    [DllImport("user32.dll")] static extern bool EnumWindows(Kazhdoe f, IntPtr l);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint p);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr h, IntPtr dc, uint f);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr a, int x, int y, int w, int v, uint f);
    [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int kak);
    public struct RECT { public int L, T, R, B; }
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, System.Text.StringBuilder s, int n);
    static string Klass(IntPtr h) { System.Text.StringBuilder s = new System.Text.StringBuilder(100); GetClassName(h, s, 100); return s.ToString(); }   // у процесса бывает и служебное окно Internet Explorer
    public static IntPtr Okno(int pid) { IntPtr res = IntPtr.Zero; EnumWindows(delegate(IntPtr h, IntPtr l) { uint p; GetWindowThreadProcessId(h, out p); if (p == pid && IsWindowVisible(h) && Klass(h).StartsWith("WindowsForms")) { res = h; return false; } return true; }, IntPtr.Zero); return res; }
    public static void Snyat(IntPtr h, string file) { RECT r; GetWindowRect(h, out r); using (Bitmap b = new Bitmap(r.R - r.L, r.B - r.T)) { using (Graphics g = Graphics.FromImage(b)) { IntPtr dc = g.GetHdc(); PrintWindow(h, dc, 2); g.ReleaseHdc(dc); } b.Save(file); } }
}
'@
[void][Snimok]::SetProcessDPIAware(); New-Item -ItemType Directory -Force $Out | Out-Null
$run = foreach ($s in $Shots) {
    $p = $s.Split('|'); $err = Join-Path $Out "$($p[0]).oshibki.txt"; Remove-Item $err -ErrorAction SilentlyContinue
    @{ Name = $p[0]; Err = $err; P = Start-Process $Exe -PassThru -WindowStyle Minimized -ArgumentList "/stranica $($p[1]) /tema $($p[2]) /yazyk $($p[3]) /data $($p[4]) /oshibki `"$err`" /bez-igry $Extra" }
}
Start-Sleep -Seconds 4
foreach ($r in $run) {
    $h = [Snimok]::Okno($r.P.Id); if ($h -eq [IntPtr]::Zero) { "NET $($r.Name): окна нет"; continue }
    [void][Snimok]::ShowWindow($h, 4); [void][Snimok]::SetWindowPos($h, [IntPtr]1, 40, 40, $Width, $Height, 0x10); $r.H = $h   # позади всех окон и без фокуса
}
Start-Sleep -Milliseconds 2500
foreach ($r in $run) {
    if ($r.H) { [Snimok]::Snyat($r.H, (Join-Path $Out "$($r.Name).png")) }
    if (Test-Path $r.Err) { Get-Content $r.Err -Encoding UTF8 | ForEach-Object { "NET $($r.Name): $_" } }
    if (-not $r.P.HasExited) { $r.P.Kill() }
}
'GOTOVO'
