// Мелочи, которые нужны всем: понятный отказ, текст на двух языках, журнал, личные настройки, работа с сетью.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

// Отказ с текстом для человека. Всё остальное считается сбоем и пишется в журнал целиком.
class Refusal : Exception { public Refusal(string text) : base(text) { } }

static class Say
{
    public static string Language = DefaultLanguage();
    public static bool English { get { return Language == "en"; } }
    public static string T(string russian, string english) { return English ? english : russian; }

    // Русский - для Windows на русском, украинском, белорусском и казахском, остальным английский.
    static string DefaultLanguage()
    {
        string w = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
        return Array.IndexOf(new[] { "ru", "uk", "be", "kk" }, w) >= 0 ? "ru" : "en";
    }
}

static class Files
{
    // Запись через соседний файл: при обрыве питания останется либо старый файл, либо новый, но не половина.
    public static void WriteSafely(string path, string text)
    {
        string fresh = path + ".tmp";
        File.WriteAllText(fresh, text, new UTF8Encoding(false));
        if (File.Exists(path)) File.Replace(fresh, path, null); else File.Move(fresh, path);
    }

    public static string ReadOrNull(string path)
    {
        try { return File.Exists(path) ? File.ReadAllText(path, Encoding.UTF8).TrimStart('\uFEFF') : null; }
        catch (IOException) { return null; }
        catch (UnauthorizedAccessException) { return null; }
    }

    // Строки "имя=значение"
    public static Dictionary<string, string> Pairs(string text)
    {
        Dictionary<string, string> d = new Dictionary<string, string>();
        foreach (string line in (text ?? "").Split('\n'))
        {
            int i = line.IndexOf('=');
            if (i > 0) d[line.Substring(0, i).Trim()] = line.Substring(i + 1).Trim();
        }
        return d;
    }
}

// Журнал на диске: zhurnal.txt рядом с лаунчером. По нему ищут причину, если что-то сломалось.
class Journal
{
    const long MaxSize = 512 * 1024;
    public readonly string FilePath;
    readonly object gate = new object();

    public Journal(string folder) { FilePath = Path.Combine(folder, "zhurnal.txt"); }

    public void Write(string kind, string text)
    {
        lock (gate)
        {
            try
            {
                if (File.Exists(FilePath) && new FileInfo(FilePath).Length > MaxSize)
                {
                    File.Copy(FilePath, FilePath + ".staryj", true);
                    File.Delete(FilePath);
                }
                File.AppendAllText(FilePath, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " " + (kind.Length == 0 ? "-" : kind) + " " + text + "\r\n", new UTF8Encoding(true));
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    // Последние строки без имени пользователя Windows: такой текст можно отправлять.
    public string Report(int lines)
    {
        string[] all = (Files.ReadOrNull(FilePath) ?? "").Split('\n');
        int from = Math.Max(0, all.Length - lines);
        string text = string.Join("\n", all, from, all.Length - from);
        string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        return Regex.Replace(Regex.Replace(text, Regex.Escape(home), "%USERPROFILE%", RegexOptions.IgnoreCase), @"\b765611\d{11}\b", "<steam-id>");
    }
}

// Личные настройки этого компьютера: moi-nastrojki.txt. Испорченный или пропавший файл значит «всё по умолчанию».
// Пишут сюда и окно, и фоновая работа, поэтому по одному (gate). Файл в этот миг может читать антивирус, поэтому пробуем несколько раз.
class Settings
{
    readonly string path;
    readonly Dictionary<string, string> values;
    readonly object gate = new object();

    public Settings(string folder)
    {
        path = Path.Combine(folder, "moi-nastrojki.txt");
        string text = Files.ReadOrNull(path);
        values = Files.Pairs(text);
        if (text == null) TakeOldFiles(folder);
    }

    // Лаунчер 1.0 хранил тему и счётчик отдельными файлами.
    void TakeOldFiles(string folder)
    {
        string theme = Files.ReadOrNull(Path.Combine(folder, "tema.txt")), counter = Files.ReadOrNull(Path.Combine(folder, "schetchik.txt"));
        if (theme != null) values["theme"] = theme.Trim();
        if (counter != null) values["counter"] = counter.Trim();
    }

    public string this[string name]
    {
        get { lock (gate) { string v; return values.TryGetValue(name, out v) ? v : ""; } }
        set
        {
            lock (gate)
            {
                value = (value ?? "").Replace("\r", "").Replace("\n", " ");
                if (this[name] == value) return;
                values[name] = value;
                StringBuilder b = new StringBuilder();
                foreach (KeyValuePair<string, string> v in values) b.Append(v.Key).Append('=').Append(v.Value).Append("\r\n");
                for (int attempt = 0; attempt < 8; attempt++)
                {
                    try { Files.WriteSafely(path, b.ToString()); return; }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                    Thread.Sleep(10);
                }
            }
        }
    }
}

static class Net
{
    // Любая беда с сетью приходит наружу как WebException, слишком большой ответ тоже.
    public static byte[] Get(string url, int maxBytes, int timeout = 15000) { return Send(url, null, null, maxBytes, timeout); }
    public static string PostForm(string url, string form) { return Encoding.UTF8.GetString(Send(url, Encoding.UTF8.GetBytes(form), "application/x-www-form-urlencoded", 8 * 1024 * 1024, 20000)); }
    public static string PostJson(string url, string json) { return Encoding.UTF8.GetString(Send(url, Encoding.UTF8.GetBytes(json), "application/json", 256 * 1024, 10000)); }

    static byte[] Send(string url, byte[] body, string type, int maxBytes, int timeout)
    {
        HttpWebRequest q = (HttpWebRequest)WebRequest.Create(url);
        q.Timeout = timeout;
        q.ReadWriteTimeout = timeout;
        q.AllowAutoRedirect = false;
        q.UserAgent = "Isaac-launcher";
        try
        {
            if (body != null)
            {
                q.Method = "POST";
                q.ContentType = type;
                q.ContentLength = body.Length;
                using (Stream s = q.GetRequestStream()) s.Write(body, 0, body.Length);
            }
            using (HttpWebResponse a = (HttpWebResponse)q.GetResponse())
            using (Stream s = a.GetResponseStream())
            {
                if (a.StatusCode != HttpStatusCode.OK) throw new WebException("ответ " + (int)a.StatusCode);
                MemoryStream m = new MemoryStream();
                byte[] buffer = new byte[65536];
                int n;
                while ((n = s.Read(buffer, 0, buffer.Length)) > 0)
                {
                    m.Write(buffer, 0, n);
                    if (m.Length > maxBytes) throw new WebException("ответ слишком большой");
                }
                return m.ToArray();
            }
        }
        catch (IOException e) { throw new WebException(e.Message, e); }
    }
}
