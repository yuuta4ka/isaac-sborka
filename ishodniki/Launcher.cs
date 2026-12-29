// Лаунчер сборки Isaac. Один exe для обоих: у хозяина рядом лежит закрытый ключ, у друга его нет.
//   Друг:   забирает с GitHub новую версию, проверяет подпись хозяина, ставит сборку, запускает игру.
//   Хозяин: проверяет свою сборку, запускает игру, кнопкой в «Админке» выкладывает сборку на GitHub.
// Саму сборку ставит sborka.ps1, лаунчер только запускает его без чёрного окна и показывает, что происходит.
// Собирается компилятором, который есть в Windows (C# 5): sobrat.ps1.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("Сборка Айзека")]
[assembly: AssemblyProduct("Сборка Айзека")]
[assembly: AssemblyDescription("Лаунчер сборки модов Isaac для онлайна вдвоём")]

class Otkaz : Exception { public Otkaz(string t) : base(t) { } }

// Описание выложенной версии: строки «имя=значение», последняя строка - подпись всего, что выше.
class Opis
{
    public Version Versiya, Launcher; public string Fajl, Sha, Kod, LauncherSha; public int Razmer, LauncherRazmer;

    public static Opis Razobrat(byte[] b, string klyuch)
    {
        string t = Encoding.ASCII.GetString(b); int i = t.LastIndexOf("podpis=", StringComparison.Ordinal);
        if (i <= 0) throw new Otkaz("Описание версии испорчено, ничего не ставлю.");
        bool ok = false;
        try
        {
            using (RSACryptoServiceProvider r = new RSACryptoServiceProvider())
            {
                r.PersistKeyInCsp = false; r.FromXmlString(klyuch); byte[] telo = new byte[i]; Buffer.BlockCopy(b, 0, telo, 0, i);
                ok = r.VerifyData(telo, "SHA256", Convert.FromBase64String(t.Substring(i + 7).Trim()));
            }
        }
        catch (FormatException) { }
        catch (CryptographicException) { }
        if (!ok) throw new Otkaz("Подпись не сходится. Эту сборку сделал не ваш друг, ничего не ставлю.");
        Dictionary<string, string> d = Pary(t.Substring(0, i)); Opis o = new Opis();
        o.Versiya = new Version(d["versiya"]); o.Fajl = d["fajl"]; o.Sha = d["sha256"]; o.Razmer = int.Parse(d["razmer"]); o.Kod = d["kod"];
        o.Launcher = new Version(d["launcher"]); o.LauncherSha = d["launcher-sha256"]; o.LauncherRazmer = int.Parse(d["launcher-razmer"]);
        if (!Regex.IsMatch(o.Fajl, @"\Asborka-\d+\.\d+\.\d+\.zip\z")) throw new Otkaz("Неправильное имя архива.");
        return o;
    }
    public static Dictionary<string, string> Pary(string t)
    {
        Dictionary<string, string> d = new Dictionary<string, string>();
        foreach (string s in t.Split('\n')) { int k = s.IndexOf('='); if (k > 0) d[s.Substring(0, k).Trim()] = s.Substring(k + 1).Trim(); }
        return d;
    }
}

// Вся работа без окна: его же гоняют тесты.
class Dvizhok
{
    public const int MaxZip = 5 * 1024 * 1024, MaxExe = 8 * 1024 * 1024;
    public static readonly string Exe = Assembly.GetExecutingAssembly().Location;
    public static readonly string Dom = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Programs\Isaac-launcher");
    public string Papka, Klyuch; public string[] Adresa; public Version MoyLauncher; public static readonly Version Net = new Version(0, 0, 0); public bool Hozyain, BezIgry;
    public string Kod = "", KodDruga = ""; public Opis Novoe;
    public Action<string, string> Log = delegate { }; public Action<int, string> Polosa = delegate { };

    public Dvizhok(string papka)
    {
        Dictionary<string, string> d = Opis.Pary(Resurs("nastrojki.txt"));
        Klyuch = d["klyuch"]; Adresa = d["adresa"].Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries); MoyLauncher = new Version(d["launcher"]);
        Papka = papka ?? Path.GetDirectoryName(Exe);
        Hozyain = File.Exists(Path.Combine(Papka, "zakrytyj-klyuch.xml"));
    }
    public static byte[] ResursBajty(string n)
    {
        using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream(n)) { MemoryStream m = new MemoryStream(); s.CopyTo(m); return m.ToArray(); }
    }
    static string Resurs(string n) { return Encoding.UTF8.GetString(ResursBajty(n)).TrimStart('\uFEFF'); }

    public string Sborka { get { return Hozyain ? Path.Combine(Path.GetDirectoryName(Papka), "Isaac-online-sborka") : Path.Combine(Papka, "sborka"); } }
    string FajlVersii { get { return Path.Combine(Papka, "versiya.txt"); } }
    public string Tekst(string n) { string p = Path.Combine(Sborka, n); return File.Exists(p) ? File.ReadAllText(p, Encoding.UTF8) : null; }
    // Версия сборки, которая лежит рядом: строка $Versiya в sborka.ps1. 0.0.0 - сборки нет.
    public Version Moya() { Match m = Regex.Match(Tekst("sborka.ps1") ?? "", @"(?m)^\$Versiya = '(\d+\.\d+\.\d+)'"); return m.Success ? new Version(m.Groups[1].Value) : Net; }
    string MoyaSha() { string s; return File.Exists(FajlVersii) && Opis.Pary(File.ReadAllText(FajlVersii)).TryGetValue("sha256", out s) ? s : ""; }
    public static bool IgraOtkryta() { return Process.GetProcessesByName("isaac-ng").Length > 0; }
    static string Sha(byte[] b) { using (SHA256 s = SHA256.Create()) return BitConverter.ToString(s.ComputeHash(b)).Replace("-", ""); }

    static byte[] Skachat(string url, int max)
    {
        HttpWebRequest q = (HttpWebRequest)WebRequest.Create(url); q.Timeout = 10000; q.ReadWriteTimeout = 15000; q.AllowAutoRedirect = false; q.UserAgent = "Isaac-launcher";
        using (HttpWebResponse a = (HttpWebResponse)q.GetResponse())
        {
            if (a.StatusCode != HttpStatusCode.OK) throw new WebException("ответ " + (int)a.StatusCode);
            using (Stream s = a.GetResponseStream())
            {
                MemoryStream m = new MemoryStream(); byte[] b = new byte[65536]; int n;
                while ((n = s.Read(b, 0, b.Length)) > 0) { m.Write(b, 0, n); if (m.Length > max) throw new Otkaz("Ответ слишком большой, ничего не ставлю."); }
                return m.ToArray();
            }
        }
    }
    byte[] SkachatSProverkoj(string fajl, int max, int razmer, string sha)
    {
        foreach (string a in Adresa)
            try { byte[] b = Skachat(a + fajl, max); if (b.Length == razmer && Sha(b) == sha) return b; Log("note", "Файл с " + new Uri(a).Host + " не совпал с подписью, пробую дальше."); }
            catch (WebException) { }
            catch (IOException) { }
        return null;
    }

    // Узнать, что выложено. null - интернета или страницы нет.
    public Opis Uznat()
    {
        foreach (string a in Adresa)
        {
            byte[] b;
            try { b = Skachat(a + "versiya.txt", 8192); } catch (WebException) { continue; } catch (IOException) { continue; }
            Novoe = Opis.Razobrat(b, Klyuch); KodDruga = Novoe.Kod; return Novoe;
        }
        return null;
    }

    // Скачать сборку, если на GitHub новее. true - файлы сборки сменились.
    public bool Obnovit()
    {
        Log("", "Смотрю, есть ли новая версия..."); Polosa(5, "Проверяю обновления");
        Opis o = Uznat(); Version moya = Moya();
        if (o == null) { Log("note", "GitHub не отвечает. Беру сборку, которая уже есть."); return false; }
        if (o.Versiya < moya) { Log("note", "На GitHub версия " + o.Versiya + ", а у вас уже " + moya + ". Старую не ставлю."); return false; }
        if (o.Versiya == moya && o.Sha == MoyaSha() && File.Exists(Path.Combine(Sborka, "sborka.ps1"))) { Log("ok", "Версия " + moya + ", самая свежая"); return false; }
        Polosa(12, "Скачиваю версию " + o.Versiya);
        byte[] zip = SkachatSProverkoj(o.Fajl, MaxZip, o.Razmer, o.Sha);
        if (zip == null) throw new Otkaz("Новая версия не скачалась целиком, ничего не ставлю. Попробуйте через пять минут.");
        string novaya = Sborka + ".novaya", staraya = Sborka + ".staraya";
        if (Directory.Exists(novaya)) Directory.Delete(novaya, true);
        Directory.CreateDirectory(novaya);
        using (ZipArchive z = new ZipArchive(new MemoryStream(zip), ZipArchiveMode.Read))
            foreach (ZipArchiveEntry e in z.Entries)
            {
                if (!Regex.IsMatch(e.FullName, @"\A[A-Za-z0-9-]{1,60}\.(ps1|cmd|lua|txt|xml)\z")) throw new Otkaz("Лишний файл в архиве: " + e.FullName);
                using (Stream s = e.Open()) using (FileStream f = File.Create(Path.Combine(novaya, e.FullName))) s.CopyTo(f);
            }
        if (Directory.Exists(Sborka)) { if (Directory.Exists(staraya)) Directory.Delete(staraya, true); Directory.Move(Sborka, staraya); }
        Directory.Move(novaya, Sborka);
        File.WriteAllText(FajlVersii, "versiya=" + o.Versiya + "\nsha256=" + o.Sha + "\n");
        Log("ok", "Скачана версия " + o.Versiya); return true;
    }

    // Новый exe лаунчера: скачать, сверить с подписанным описанием, подменить себя. true - нужен перезапуск.
    public bool ObnovitSebya()
    {
        if (Hozyain || Novoe == null || Novoe.Launcher <= MoyLauncher) return false;
        byte[] b = SkachatSProverkoj("Isaac-launcher.exe", MaxExe, Novoe.LauncherRazmer, Novoe.LauncherSha);
        if (b == null) { Log("note", "Новый лаунчер пока не скачался, попробую в другой раз."); return false; }
        string staryj = Exe + ".staryj", novyj = Exe + ".novyj";
        try
        {
            File.WriteAllBytes(novyj, b); if (File.Exists(staryj)) File.Delete(staryj);
            File.Move(Exe, staryj); try { File.Move(novyj, Exe); } catch { File.Move(staryj, Exe); throw; }
        }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
        Log("ok", "Лаунчер обновлён до версии " + Novoe.Launcher); return true;
    }

    // Запустить скрипт PowerShell без окна. Строки сразу уходят в журнал.
    public int Skript(string fajl, string klyuchi, Action<string> stroka)
    {
        string cmd = "[Console]::OutputEncoding=New-Object Text.UTF8Encoding $false; try { & '" + fajl.Replace("'", "''") + "' " + klyuchi + "; if (-not $?) { exit 1 }; exit 0 } catch { Write-Host ('[!!] ' + $_.Exception.Message); exit 1 }";
        ProcessStartInfo i = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe"),
            "-NoProfile -NonInteractive -ExecutionPolicy Bypass -EncodedCommand " + Convert.ToBase64String(Encoding.Unicode.GetBytes(cmd)));
        i.UseShellExecute = false; i.CreateNoWindow = true; i.RedirectStandardOutput = true; i.RedirectStandardError = true; i.StandardOutputEncoding = new UTF8Encoding(false); i.WorkingDirectory = Path.GetDirectoryName(fajl);
        using (Process p = new Process())
        {
            p.StartInfo = i;
            p.OutputDataReceived += delegate(object s, DataReceivedEventArgs e) { if (e.Data != null) stroka(e.Data); };
            p.Start(); p.BeginOutputReadLine(); p.BeginErrorReadLine(); p.WaitForExit();
            return p.ExitCode;
        }
    }

    // sborka.ps1: "-CheckOnly", "-Restore" или "" (поставить)
    public int Zapustit(string klyuchi)
    {
        string ps = Path.Combine(Sborka, "sborka.ps1");
        if (!File.Exists(ps)) throw new Otkaz("Сборки ещё нет: она не скачалась. Проверьте интернет и попробуйте снова.");
        int vsego = 0, bylo = 0; string kody = Tekst("KODY-MODOV.txt"); if (kody != null) vsego = Regex.Matches(kody, @"(?m)^\[[0-9A-F]{8}\]").Count;
        int rc = Skript(ps, klyuchi, delegate(string s)
        {
            string t = s.Trim(); if (t.Length == 0) return;
            Match k = Regex.Match(t, @"^Отпечаток модов: ([0-9A-F]{8})"); if (k.Success) { Kod = k.Groups[1].Value; return; }
            if (Regex.IsMatch(t, @"^\[OK\] \[[0-9A-F]{8}\]") && vsego > 0) { bylo++; Polosa(20 + Math.Min(70, bylo * 70 / vsego), "Моды: " + bylo + " из " + vsego); }
            t = Regex.Replace(t, @"^(\[OK\]|\[!!\]) \[[0-9A-F]{8}\] ", "$1 "); t = t.Replace(" Запустите 1-USTANOVIT.", ""); // отпечатки модов людям не нужны
            Log(t.StartsWith("[OK]") ? "ok" : t.StartsWith("[!!]") || t.StartsWith("Осталось") ? "bad" : t.StartsWith("[i]") ? "note" : t.StartsWith("ВЕРСИЯ") ? "kod" : "", t);
        });
        return rc;
    }

    public bool Postavit()
    {
        if (IgraOtkryta()) throw new Otkaz("Айзек запущен. Закройте его и нажмите ещё раз.");
        ZhdatSteam(); Polosa(18, "Ставлю сборку. Первый раз это несколько минут");
        Log("", "Ставлю сборку. Если моды ещё не скачаны, подождите несколько минут..."); return Zapustit("") == 0;
    }

    // Для скачивания модов Steam должен быть открыт, а пользователь - войти в аккаунт.
    void ZhdatSteam()
    {
        if (SteamGotov()) return;
        Log("note", "Открываю Steam и жду, пока вы войдёте в аккаунт..."); Polosa(16, "Жду Steam");
        try { Process.Start("steam://open/main"); } catch (System.ComponentModel.Win32Exception) { throw new Otkaz("Steam не найден. Установите Steam и игру."); }
        for (int i = 0; i < 120; i++) { Thread.Sleep(1000); if (SteamGotov()) { Thread.Sleep(3000); return; } }
        throw new Otkaz("Steam так и не открылся. Войдите в него сами и нажмите ещё раз.");
    }
    static bool SteamGotov()
    {
        if (Process.GetProcessesByName("steam").Length == 0) return false;
        object u = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam\ActiveProcess", "ActiveUser", 0); return u is int && (int)u != 0;
    }

    public bool Igrat()
    {
        if (IgraOtkryta()) throw new Otkaz("Айзек уже запущен.");
        bool novaya = !Hozyain && Obnovit();
        Polosa(18, "Проверяю сборку");
        bool ok = !novaya && Zapustit("-CheckOnly") == 0;
        if (!ok) { if (!novaya) Log("note", "Сборка отличается, ставлю заново."); ok = Postavit(); }
        if (!ok) { Polosa(0, "Сборка не встала"); Log("bad", "Сборка не встала, игру не запускаю. Покажите это окно другу."); return false; }
        if (KodDruga.Length > 0 && Kod.Length > 0 && Kod != KodDruga) Log("bad", "Версия та же, но моды отличаются от модов друга: какой-то мод обновился. Нажмите оба «Починка», «Поставить заново». Если не поможет, пусть хозяин выложит сборку ещё раз.");
        Polosa(100, "Приятной игры!");
        if (BezIgry) Log("note", "Запуск игры пропущен."); else { Process.Start("steam://rungameid/250900"); Log("ok", "Айзек запускается!"); }
        return true;
    }

    // --- Настройки игры ---
    public static string Options { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), @"My Games\Binding of Isaac Repentance+\options.ini"); } }
    static string Nastrojka(string imya) { try { Match m = File.Exists(Options) ? Regex.Match(File.ReadAllText(Options), @"(?m)^" + imya + @"=(\S+)") : Match.Empty; return m.Success ? m.Groups[1].Value : ""; } catch (IOException) { return ""; } }
    public static List<string> Sovety()
    {
        List<string> r = new List<string>(); int d;
        if (Nastrojka("EosCrossplay") == "2") r.Add("Crossplay включён. Выключите: в игре Options, Online. Иначе друг может не войти к вам.");
        if (int.TryParse(Nastrojka("OnlineInputDelay"), out d) && d < 3) r.Add("Input Delay = " + d + ". Поставьте 3 там же: игра может замедляться у обоих.");
        if (Nastrojka("ItemDescriptionsEnabled") == "1") r.Add("Описания игры перекроют русские. Уберите их кнопкой в «Починке».");
        return r;
    }
    public void VyklyuchitOpisaniya()
    {
        if (IgraOtkryta()) throw new Otkaz("Сначала закройте Айзека: он перезапишет настройки.");
        if (!File.Exists(Options)) throw new Otkaz("Настроек игры ещё нет. Запустите Айзека один раз и закройте.");
        if (Nastrojka("ItemDescriptionsEnabled") == "0") { Log("ok", "Английские описания уже выключены."); return; }
        Encoding e = new UTF8Encoding(false); string t = File.ReadAllText(Options, e), n = Regex.Replace(t, @"(?m)^ItemDescriptionsEnabled=\d+", "ItemDescriptionsEnabled=0");
        if (n == t) throw new Otkaz("В настройках игры нет такой строки. Запустите Айзека один раз и закройте.");
        string kopiya = Options + ".do-launchera"; if (!File.Exists(kopiya)) File.Copy(Options, kopiya);
        File.WriteAllText(Options, n, e); Log("ok", "Готово: остались только русские описания.");
    }

    // --- Ярлыки и установка ---
    public static void Yarlyk(string papka, string cel)
    {
        object sh = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")); Type t = sh.GetType();
        object l = t.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, sh, new object[] { Path.Combine(papka, "Сборка Айзека.lnk") }); Type lt = l.GetType();
        lt.InvokeMember("TargetPath", BindingFlags.SetProperty, null, l, new object[] { cel });
        lt.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, l, new object[] { Path.GetDirectoryName(cel) });
        lt.InvokeMember("Description", BindingFlags.SetProperty, null, l, new object[] { "Играть в Айзека вдвоём" });
        lt.InvokeMember("Save", BindingFlags.InvokeMethod, null, l, null);
    }
    public static string Ustanovit()
    {
        Directory.CreateDirectory(Dom); string cel = Path.Combine(Dom, "Isaac-launcher.exe"); File.WriteAllBytes(cel, File.ReadAllBytes(Exe));
        Yarlyk(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), cel); Yarlyk(Environment.GetFolderPath(Environment.SpecialFolder.Programs), cel); return cel;
    }
}

[ComVisible(true)]
public class Most
{
    readonly Okno o; internal Most(Okno f) { o = f; }
    public void Nazhal(string chto) { o.BeginInvoke(new Action(delegate { o.Nazhal(chto); })); }
    public void Gotovo() { o.BeginInvoke(new Action(o.Gotovo)); }
    public void Oshibka(string t) { o.OshibkaStranicy(t); }
    public void Tema(string t) { o.ZapomnitTemu(t); }
    // Открывает в браузере страницу мода по номеру или страницу сборки. Других адресов отсюда не открыть.
    public void Mod(string id) { if (Regex.IsMatch(id, @"\A\d{6,12}\z")) Process.Start("https://steamcommunity.com/sharedfiles/filedetails/?id=" + id); else if (id == "github") Process.Start(o.StranicaGitHub()); }
}

class Okno : Form
{
    readonly WebBrowser wb = new WebBrowser(); readonly Dvizhok d; readonly string ui, startStranica, startTema, zhurnal; bool zanyat, gotovo;

    public Okno(Dvizhok dv, string stranica, string tem, string zh)
    {
        d = dv; startStranica = stranica; startTema = tem; zhurnal = zh;
        Text = "-=[ Лаунчер Сборки Айзека ]=-"; Icon = Icon.ExtractAssociatedIcon(Dvizhok.Exe); BackColor = Color.FromArgb(5, 5, 42);
        float k; using (Graphics g = CreateGraphics()) k = g.DpiX / 96f;
        Rectangle r = Screen.PrimaryScreen.WorkingArea; ClientSize = new Size(Math.Min((int)(820 * k), r.Width - 20), Math.Min((int)(790 * k), r.Height - 50)); StartPosition = FormStartPosition.CenterScreen; MinimumSize = new Size(500, 400);
        ui = Path.Combine(Path.GetTempPath(), "isaac-launcher-" + d.MoyLauncher + "-" + Process.GetCurrentProcess().Id); Directory.CreateDirectory(ui);
        foreach (string n in Assembly.GetExecutingAssembly().GetManifestResourceNames()) if (n.StartsWith("ui.")) File.WriteAllBytes(Path.Combine(ui, n.Substring(3)), Dvizhok.ResursBajty(n));
        wb.Dock = DockStyle.Fill; wb.IsWebBrowserContextMenuEnabled = false; wb.WebBrowserShortcutsEnabled = false; wb.AllowWebBrowserDrop = false; wb.ScriptErrorsSuppressed = true; wb.ObjectForScripting = new Most(this);
        wb.Navigating += delegate(object s, WebBrowserNavigatingEventArgs e) { if (gotovo) e.Cancel = true; };
        wb.NewWindow += delegate(object s, System.ComponentModel.CancelEventArgs e) { e.Cancel = true; };
        Controls.Add(wb); wb.Navigate(Path.Combine(ui, "index.html"));
        FormClosing += delegate(object s, FormClosingEventArgs e) { if (zanyat && e.CloseReason == CloseReason.UserClosing && MessageBox.Show(this, "Сборка ещё ставится. Точно закрыть?", "Погодите!", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) e.Cancel = true; };
        FormClosed += delegate { try { Directory.Delete(ui, true); } catch (IOException) { } catch (UnauthorizedAccessException) { } };
        d.Log = delegate(string v, string t) { Js("log", v, t); }; d.Polosa = delegate(int p, string t) { Js("polosa", p, t); };
    }
    void Js(string f, params object[] a) { if (IsDisposed) return; if (InvokeRequired) { try { BeginInvoke(new Action(delegate { Js(f, a); })); } catch (InvalidOperationException) { } return; } if (wb.Document != null) wb.Document.InvokeScript(f, a); }
    public void OshibkaStranicy(string t) { if (zhurnal != null) File.AppendAllText(zhurnal, t + "\r\n"); }

    string FajlTemy { get { return Path.Combine(d.Papka, "tema.txt"); } }
    public void ZapomnitTemu(string t) { if (!Regex.IsMatch(t, @"\A[a-z0-9]{1,20}\z")) return; try { File.WriteAllText(FajlTemy, t); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
    public string StranicaGitHub() { string[] p = new Uri(d.Adresa[0]).AbsolutePath.Split('/'); return "https://github.com/" + p[1] + "/" + (p.Length > 2 ? p[2] : ""); }

    public void Gotovo()
    {
        gotovo = true; string tm = startTema; try { if (tm == null && File.Exists(FajlTemy)) tm = File.ReadAllText(FajlTemy).Trim(); } catch (IOException) { }
        DateTime n = DateTime.Now; Js("start", (n.Month == 12 && n.Day >= 15) || (n.Month == 1 && n.Day <= 15)); Js("tema", tm ?? "kolhoz");
        string sf = Path.Combine(d.Papka, "schetchik.txt"); int c = 0; try { if (File.Exists(sf)) int.TryParse(File.ReadAllText(sf), out c); File.WriteAllText(sf, (++c).ToString()); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        Js("schet", c.ToString("000000")); Js("pole", "v-laun", d.MoyLauncher.ToString()); if (d.Hozyain) Js("vidno", "m-admin", true);
        Osvezhit();
        bool nado = !d.Hozyain && !Dvizhok.Exe.StartsWith(Dvizhok.Dom, StringComparison.OrdinalIgnoreCase);
        Js("stranica", startStranica ?? (nado ? "ustanovka" : "glavnaya"));
        V_fone("Смотрю на GitHub...", delegate
        {
            string t = "";
            try { Opis o = d.Uznat(); Js("pole", "v-novaya", o == null ? "не отвечает" : o.Versiya.ToString()); if (d.Hozyain) t = "Вы хозяин сборки"; else if (o == null) t = "GitHub не отвечает, но играть можно"; else if (o.Versiya > d.Moya()) t = d.Moya() == Dvizhok.Net ? "Нажмите, и сборка скачается сама" : "Есть новая версия: " + o.Versiya + "!"; else t = "Всё свежее, можно играть!"; if (!nado && d.ObnovitSebya()) Perezapusk(); }
            catch (Otkaz e) { Js("pole", "v-novaya", "ошибка"); d.Log("bad", e.Message); t = "С GitHub что-то не так"; }
            Js("pole", "stat", t);
        });
    }
    void Perezapusk() { BeginInvoke(new Action(delegate { zanyat = false; Program.Otpustit(); Process.Start(Dvizhok.Exe); Close(); })); }

    void Osvezhit()
    {
        Version v = d.Moya(); Js("pole", "v-moya", v == Dvizhok.Net ? "нет" : v.ToString()); Js("pole", "vyl", d.Novoe == null ? "пока нет" : d.Novoe.Versiya.ToString());
        string kody = d.Tekst("MODY.txt"), t = d.Tekst("INSTRUKCIYA.txt"), n = d.Tekst("NOVOSTI.txt");
        Js("pole", "mody-ok", d.Kod.Length == 0 ? "не проверял" : d.KodDruga.Length == 0 ? "на месте" : d.Kod == d.KodDruga ? "как у друга" : "ОТЛИЧАЮТСЯ");
        if (kody != null) Js("mody", kody.TrimStart('\uFEFF')); if (t != null) Js("instr", t.TrimStart('\uFEFF')); if (n != null) Js("novosti", n.TrimStart('\uFEFF'));
        List<string> s = Dvizhok.Sovety(); Js("vidno", "b-vnimanie", s.Count > 0); if (s.Count > 0) Js("pole", "sovety", "* " + string.Join("\n* ", s.ToArray()));
    }

    void V_fone(string nadpis, Action delo)
    {
        if (zanyat) return; zanyat = true; Js("rabota", true, nadpis);
        Thread t = new Thread(delegate()
        {
            try { delo(); }
            catch (Otkaz e) { d.Log("bad", e.Message); d.Polosa(0, "Не получилось"); }
            catch (Exception e) { d.Log("bad", "Ошибка: " + e.Message); d.Polosa(0, "Не получилось"); }
            try { BeginInvoke(new Action(delegate { zanyat = false; Js("rabota", false, "ИГРАТЬ!!!"); Osvezhit(); })); } catch (InvalidOperationException) { }
        });
        t.IsBackground = true; t.SetApartmentState(ApartmentState.STA); t.Start();
    }

    public void Nazhal(string chto)
    {
        if (zanyat) return;
        if (chto == "vernut" && MessageBox.Show(this, "Вернуть оригинальный exe игры? Моды в онлайне перестанут работать, пока вы не нажмёте «Играть» снова.", "Точно?", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        Js("chisto");
        switch (chto)
        {
            case "igrat": V_fone("Секундочку...", delegate { d.Igrat(); }); break;
            case "proverit": V_fone("Проверяю...", delegate { bool ok = d.Zapustit("-CheckOnly") == 0; d.Polosa(ok ? 100 : 0, ok ? "Всё в порядке" : "Нажмите «Поставить заново»"); }); break;
            case "postavit": V_fone("Ставлю...", delegate { if (!d.Hozyain) d.Obnovit(); bool ok = d.Postavit(); d.Polosa(ok ? 100 : 0, ok ? "Готово" : "Не получилось"); }); break;
            case "opisaniya": V_fone("Секундочку...", delegate { d.VyklyuchitOpisaniya(); }); break;
            case "vernut": V_fone("Возвращаю...", delegate { d.Zapustit("-Restore"); }); break;
            case "yarlyk": V_fone("Секундочку...", delegate { Dvizhok.Yarlyk(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), Dvizhok.Exe); d.Log("ok", "Ярлык на рабочем столе."); }); break;
            case "vylozhit": if (d.Hozyain) V_fone("Выкладываю...", delegate { int rc = d.Skript(Path.Combine(d.Papka, "vylozhit.ps1"), "", delegate(string s) { string t = s.Trim(); if (t.Length > 0) d.Log(t.StartsWith("[OK]") ? "ok" : t.StartsWith("[!!]") ? "bad" : t.StartsWith("[i]") ? "note" : "", t); }); d.Log(rc == 0 ? "ok" : "bad", rc == 0 ? "Готово! Друг получит сборку, когда нажмёт «Играть»." : "Не выложено."); }); break;
            case "ustanovit": V_fone("Ставлю...", delegate { string cel = Dvizhok.Ustanovit(); BeginInvoke(new Action(delegate { zanyat = false; Program.Otpustit(); Process.Start(cel); Close(); })); }); break;
        }
    }
}

static class Program
{
    static Mutex odin; static bool moj;
    public static void Otpustit() { if (moj) { odin.ReleaseMutex(); moj = false; } }
    static string Znach(string[] a, string k) { int i = Array.IndexOf(a, k); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; }

    [STAThread]
    static int Main(string[] a)
    {
        ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072; // TLS 1.2
        // Для проверок: /papka <папка>, /adres <адрес>, /bez-igry, /tiho <журнал>, /stranica <имя>, /tema <имя>, /oshibki <журнал>.
        // Подмена адреса безопасна: подпись хозяина проверяется всегда.
        Dvizhok d = new Dvizhok(Znach(a, "/papka")); if (Znach(a, "/adres") != null) d.Adresa = Znach(a, "/adres").Split(' '); d.BezIgry = Array.IndexOf(a, "/bez-igry") >= 0;
        string tiho = Znach(a, "/tiho");
        if (tiho != null)
        {
            using (StreamWriter w = new StreamWriter(tiho, false, new UTF8Encoding(true)))
            {
                w.AutoFlush = true; d.Log = delegate(string v, string t) { lock (w) w.WriteLine(v + "|" + t); };
                try { bool ok = d.Igrat(); if (d.ObnovitSebya()) w.WriteLine("|PEREZAPUSK"); return ok ? 0 : 1; } catch (Otkaz e) { w.WriteLine("bad|" + e.Message); return 1; } catch (Exception e) { w.WriteLine("bad|СБОЙ " + e); return 2; }
            }
        }
        odin = new Mutex(false, "Isaac-launcher-sborka" + (Znach(a, "/oshibki") != null ? "-proba" : "")); try { moj = odin.WaitOne(3000); } catch (AbandonedMutexException) { moj = true; }
        if (!moj) { MessageBox.Show("Лаунчер уже открыт.", "Сборка Айзека"); return 0; }
        try { if (File.Exists(Dvizhok.Exe + ".staryj")) File.Delete(Dvizhok.Exe + ".staryj"); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false); Application.Run(new Okno(d, Znach(a, "/stranica"), Znach(a, "/tema"), Znach(a, "/oshibki"))); Otpustit(); return 0;
    }
}
