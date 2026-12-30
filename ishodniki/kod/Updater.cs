// Обновления с GitHub: узнать, что выложено, проверить подпись хозяина, скачать сборку, обновить сам лаунчер.
// Без верной подписи ничего не ставится, откуда бы файл ни пришёл.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

// Описание выложенной версии (versiya.txt): строки «имя=значение», последняя строка - подпись всего, что выше.
class ReleaseInfo
{
    public Version Build, Launcher;
    public string ArchiveName, ArchiveSha, Number, LauncherSha, FriendsServer;
    public int ArchiveSize, LauncherSize;

    public static ReleaseInfo Parse(byte[] bytes, string publicKey)
    {
        string text = Encoding.ASCII.GetString(bytes);
        int i = text.LastIndexOf("podpis=", StringComparison.Ordinal);
        if (i <= 0 || !SignatureIsGood(bytes, i, text.Substring(i + 7).Trim(), publicKey))
            throw new Refusal(Say.T("Подпись обновления не сходится, такое обновление не ставлю.", "The signature of the update is wrong, it is not installed."));

        Dictionary<string, string> d = Files.Pairs(text.Substring(0, i));
        ReleaseInfo r = new ReleaseInfo();
        r.Build = new Version(d["versiya"]);
        r.ArchiveName = d["fajl"];
        r.ArchiveSha = d["sha256"];
        r.ArchiveSize = int.Parse(d["razmer"]);
        r.Number = d["kod"];
        r.Launcher = new Version(d["launcher"]);
        r.LauncherSha = d["launcher-sha256"];
        r.LauncherSize = int.Parse(d["launcher-razmer"]);
        string server;
        r.FriendsServer = d.TryGetValue("server", out server) && server.StartsWith("https://") ? server.TrimEnd('/') : "";
        if (!Regex.IsMatch(r.ArchiveName, @"\Asborka-\d+\.\d+\.\d+\.zip\z")) throw new Refusal("versiya.txt: " + r.ArchiveName);
        return r;
    }

    static bool SignatureIsGood(byte[] bytes, int length, string signature, string publicKey)
    {
        try
        {
            using (RSACryptoServiceProvider rsa = new RSACryptoServiceProvider())
            {
                rsa.PersistKeyInCsp = false;
                rsa.FromXmlString(publicKey);
                byte[] body = new byte[length];
                Buffer.BlockCopy(bytes, 0, body, 0, length);
                return rsa.VerifyData(body, "SHA256", Convert.FromBase64String(signature));
            }
        }
        catch (FormatException) { return false; }
        catch (CryptographicException) { return false; }
    }
}

class Updater
{
    const int MaxArchive = 5 * 1024 * 1024, MaxExe = 8 * 1024 * 1024;
    public static readonly Version NoBuild = new Version(0, 0, 0);
    public static readonly string Exe = Assembly.GetExecutingAssembly().Location;

    readonly Launcher launcher;
    readonly string publicKey;
    public string[] Addresses;
    public readonly Version MyVersion;
    public ReleaseInfo Release;     // что выложено; null - ещё не узнали или GitHub не отвечает

    public Updater(Launcher owner)
    {
        launcher = owner;
        Dictionary<string, string> d = Files.Pairs(Encoding.UTF8.GetString(Resource("nastrojki.txt")).TrimStart('\uFEFF'));
        publicKey = d["klyuch"];
        Addresses = d["adresa"].Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        MyVersion = new Version(d["launcher"]);
    }

    // Файлы внутри exe: страница, картинки, настройки сборки лаунчера
    public static byte[] Resource(string name)
    {
        using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
        {
            MemoryStream m = new MemoryStream();
            s.CopyTo(m);
            return m.ToArray();
        }
    }

    public string GitHubPage
    {
        get
        {
            string[] p = new Uri(Addresses[0]).AbsolutePath.Split('/');
            return "https://github.com/" + p[1] + "/" + (p.Length > 2 ? p[2] : "");
        }
    }

    static string Sha(byte[] b)
    {
        using (SHA256 s = SHA256.Create()) return BitConverter.ToString(s.ComputeHash(b)).Replace("-", "");
    }

    // Узнать, что выложено. Адресов несколько: не отвечает один или отдаёт испорченное - берём следующий.
    public ReleaseInfo FetchRelease()
    {
        Refusal problem = null;
        foreach (string address in Addresses)
        {
            try { Release = ReleaseInfo.Parse(Net.Get(address + "versiya.txt", 8192), publicKey); return Release; }
            catch (WebException e) { launcher.Journal.Write("net", address + " " + e.Message); }
            catch (Refusal e) { problem = e; launcher.Journal.Write("bad", address + " " + e.Message); }
        }
        if (problem != null) throw problem;
        return null;
    }

    byte[] DownloadChecked(string file, int max, int size, string sha)
    {
        foreach (string address in Addresses)
        {
            try
            {
                byte[] b = Net.Get(address + file, max);
                if (b.Length == size && Sha(b) == sha) return b;
                launcher.Journal.Write("bad", address + file + " не совпал с подписанным описанием");
            }
            catch (WebException e) { launcher.Journal.Write("net", address + file + " " + e.Message); }
        }
        return null;
    }

    // Скачать сборку, если на GitHub новее. true - файлы сборки сменились.
    // Беда с обновлением не мешает играть: если сборка уже есть, играем с ней.
    public bool UpdateBuild()
    {
        launcher.Progress(5, Say.T("Проверяю обновления", "Checking for updates"));
        Version mine = launcher.BuildVersion;
        try
        {
            ReleaseInfo r = FetchRelease();
            if (r == null) throw new Refusal(Say.T("GitHub не отвечает.", "GitHub does not answer."));
            if (r.Build < mine) { launcher.Log("note", Say.T("На GitHub версия старше вашей, её не ставлю.", "The version on GitHub is older than yours, it is not installed.")); return false; }
            if (r.Build == mine && r.ArchiveSha == InstalledSha()) { launcher.Log("ok", Say.T("Версия ", "Version ") + mine + Say.T(", самая свежая", " is the latest")); return false; }

            launcher.Progress(12, Say.T("Скачиваю версию ", "Downloading version ") + r.Build);
            byte[] zip = DownloadChecked(r.ArchiveName, MaxArchive, r.ArchiveSize, r.ArchiveSha);
            if (zip == null) throw new Refusal(Say.T("Новая версия не скачалась целиком, попробуйте через пять минут.", "The new version was not downloaded completely, try again in five minutes."));
            Unpack(zip);
            Files.WriteSafely(SeenVersionFile, "versiya=" + r.Build + "\nsha256=" + r.ArchiveSha + "\n");
            launcher.Log("ok", Say.T("Скачана версия ", "Downloaded version ") + r.Build);
            return true;
        }
        catch (Refusal e)
        {
            if (mine == NoBuild) throw;
            launcher.Log("note", e.Message + Say.T(" Играем со сборкой, которая уже есть.", " Playing with the build that is already here."));
            return false;
        }
    }

    string SeenVersionFile { get { return Path.Combine(launcher.Folder, "versiya.txt"); } }
    string InstalledSha()
    {
        string sha;
        return Files.Pairs(Files.ReadOrNull(SeenVersionFile)).TryGetValue("sha256", out sha) ? sha : "";
    }

    // Новая сборка распаковывается рядом и встаёт на место старой одним переименованием.
    void Unpack(byte[] zip)
    {
        string target = launcher.BuildFolder, fresh = target + ".novaya", old = target + ".staraya";
        if (Directory.Exists(fresh)) Directory.Delete(fresh, true);
        Directory.CreateDirectory(fresh);
        using (ZipArchive z = new ZipArchive(new MemoryStream(zip), ZipArchiveMode.Read))
            foreach (ZipArchiveEntry e in z.Entries)
            {
                // Только простые имена: из архива нельзя записать файл в чужую папку.
                if (!Regex.IsMatch(e.FullName, @"\A[A-Za-z0-9-]{1,60}\.(ps1|cmd|lua|txt|xml)\z")) throw new Refusal(Say.T("Лишний файл в архиве: ", "Unexpected file in the archive: ") + e.FullName);
                using (Stream s = e.Open())
                using (FileStream f = File.Create(Path.Combine(fresh, e.FullName))) s.CopyTo(f);
            }
        if (Directory.Exists(old)) Directory.Delete(old, true);
        if (Directory.Exists(target)) Directory.Move(target, old);
        try { Directory.Move(fresh, target); }
        catch { if (Directory.Exists(old)) Directory.Move(old, target); throw; }
    }

    // Новый exe лаунчера: скачать, сверить, подменить себя. true - нужен перезапуск.
    public bool UpdateMyself()
    {
        if (launcher.IsOwner || Release == null || Release.Launcher <= MyVersion) return false;
        byte[] b = DownloadChecked("Isaac-launcher.exe", MaxExe, Release.LauncherSize, Release.LauncherSha);
        if (b == null) return false;
        string old = Exe + ".staryj", fresh = Exe + ".novyj";
        try
        {
            File.WriteAllBytes(fresh, b);
            if (File.Exists(old)) File.Delete(old);
            File.Move(Exe, old);     // открытый exe удалить нельзя, а переименовать можно
            try { File.Move(fresh, Exe); }
            catch { File.Move(old, Exe); throw; }
        }
        catch (IOException e) { launcher.Journal.Write("bad", "обновление лаунчера: " + e.Message); return false; }
        catch (UnauthorizedAccessException e) { launcher.Journal.Write("bad", "обновление лаунчера: " + e.Message); return false; }
        launcher.Log("ok", Say.T("Лаунчер обновлён до версии ", "The launcher was updated to version ") + Release.Launcher);
        return true;
    }

    public static void DeleteOldExe()
    {
        try { foreach (string f in Directory.GetFiles(Path.GetDirectoryName(Exe), Path.GetFileName(Exe) + "*.staryj")) File.Delete(f); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}
