// Выбор модов и обмен сборками.
//
// Сборка = версия сборки хозяина + что выключено + что добавлено из Мастерской. Поэтому вся сборка влезает в одну строку:
//     ISAAC-1.2.0-561EF4A7+1234567890-2490145239
//       версия, номер сборки, +добавленные моды, -выключенные моды
// Файлы модов по этой строке каждый скачивает из Steam сам. Номер (561E-F4A7) считает sborka.ps1 из самих файлов:
// одинаковые номера у двух игроков значат одинаковые моды и версии.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

// Мод из каталога сборки (MODY.txt) или добавленный пользователем
class ModInfo { public string Id, Section, Title, Picture, About; public bool Locked, Added; }

class ModChoice
{
    public readonly SortedSet<string> Off = new SortedSet<string>(StringComparer.Ordinal);                 // выключенные моды сборки
    public readonly SortedDictionary<string, string> Added = new SortedDictionary<string, string>(StringComparer.Ordinal);   // номер в Мастерской -> название

    public ModChoice Copy()
    {
        ModChoice c = new ModChoice();
        c.Off.UnionWith(Off);
        foreach (KeyValuePair<string, string> m in Added) c.Added[m.Key] = m.Value;
        return c;
    }

    // Файл vybor.txt. Его же читает sborka.ps1 (Read-Choice), формат менять только вместе.
    public static ModChoice Load(string path)
    {
        ModChoice c = new ModChoice();
        foreach (string line in (Files.ReadOrNull(path) ?? "").Replace("\r", "").Split('\n'))
        {
            Match off = Regex.Match(line, @"^-(\w{1,12})$"), added = Regex.Match(line, @"^\+(\d{6,12})(?: (.*))?$");
            if (off.Success) c.Off.Add(off.Groups[1].Value);
            if (added.Success) c.Added[added.Groups[1].Value] = added.Groups[2].Value;
        }
        return c;
    }

    public void Save(string path)
    {
        StringBuilder b = new StringBuilder("lang=" + Say.Language + "\n");
        foreach (string id in Off) b.Append('-').Append(id).Append('\n');
        foreach (KeyValuePair<string, string> m in Added) b.Append('+').Append(m.Key).Append(' ').Append(Regex.Replace(m.Value, @"[\r\n]", " ")).Append('\n');
        Files.WriteSafely(path, b.ToString());
    }

    // Одинаковый выбор - одинаковая строка
    public string Key
    {
        get
        {
            StringBuilder b = new StringBuilder();
            foreach (string id in Added.Keys) b.Append('+').Append(id);
            foreach (string id in Off) b.Append('-').Append(id);
            return b.ToString();
        }
    }
}

class ShareCode
{
    public const string UnknownNumber = "00000000";
    public Version Build;
    public string Number;
    public readonly ModChoice Choice = new ModChoice();

    public static string Write(Version build, string number, ModChoice choice)
    {
        return "ISAAC-" + build + "-" + (number.Length == 8 ? number : UnknownNumber) + choice.Key;
    }

    // Ищет код в любом тексте: друг мог прислать его вместе со словами. null - кода нет.
    public static ShareCode Find(string text)
    {
        Match m = Regex.Match(text ?? "", @"ISAAC-(\d{1,4}\.\d{1,4}\.\d{1,4})-([0-9A-F]{8})((?:[+-][a-z0-9]{1,12}){0,300})(?![0-9a-z])", RegexOptions.IgnoreCase);
        if (!m.Success) return null;
        ShareCode c = new ShareCode();
        c.Build = new Version(m.Groups[1].Value);
        c.Number = m.Groups[2].Value.ToUpperInvariant();
        foreach (Match part in Regex.Matches(m.Groups[3].Value.ToLowerInvariant(), "([+-])([a-z0-9]+)"))
        {
            string id = part.Groups[2].Value;
            if (part.Groups[1].Value == "-") c.Choice.Off.Add(id);
            else if (Regex.IsMatch(id, @"\A\d{6,12}\z")) c.Choice.Added[id] = "";
        }
        return c;
    }

    // 561EF4A7 -> 561E-F4A7: так проще сверять голосом
    public static string Pretty(string number) { return number.Length == 8 && number != UnknownNumber ? number.Substring(0, 4) + "-" + number.Substring(4) : ""; }
}

// Каталог Мастерской: названия и картинки модов, состав коллекций. Ключ и вход в Steam для этого не нужны.
class SteamCatalog
{
    const string IsaacAppId = "250900";
    const int MaxMods = 200;
    public string Api = "https://api.steampowered.com";
    readonly string cacheFile;
    readonly Dictionary<string, ModInfo> known = new Dictionary<string, ModInfo>();

    public SteamCatalog(string folder)
    {
        cacheFile = Path.Combine(folder, "mody-iz-steam.txt");   // строки "номер|картинка|название"
        foreach (string line in (Files.ReadOrNull(cacheFile) ?? "").Replace("\r", "").Split('\n'))
        {
            string[] p = line.Split(new[] { '|' }, 3);
            if (p.Length == 3) known[p[0]] = Make(p[0], p[2], p[1]);
        }
    }

    static ModInfo Make(string id, string title, string picture)
    {
        ModInfo m = new ModInfo();
        m.Id = id;
        m.Title = title;
        m.Picture = picture;
        m.Added = true;
        return m;
    }

    public ModInfo Known(string id) { ModInfo m; lock (known) return known.TryGetValue(id, out m) ? m : null; }

    // Ссылка или номер. Мод даёт один номер, коллекция - все моды из неё.
    public List<ModInfo> Resolve(string text)
    {
        Match m = Regex.Match(text ?? "", @"(?:[?&]id=|^\s*)(\d{6,12})\b");
        if (!m.Success) throw new Refusal(Say.T("Нужна ссылка на мод или коллекцию из Мастерской Steam.", "A link to a mod or a collection from the Steam Workshop is needed."));
        string id = m.Groups[1].Value;
        List<string> ids = CollectionItems(id);
        if (ids.Count == 0) ids.Add(id);
        List<ModInfo> mods = Details(ids);
        if (mods.Count == 0) throw new Refusal(Say.T("В Мастерской Isaac такого мода нет, или он скрыт.", "There is no such mod in the Isaac Workshop, or it is hidden."));
        return mods;
    }

    List<string> CollectionItems(string id)
    {
        List<string> ids = new List<string>();
        IDictionary root = Ask("GetCollectionDetails", "collectioncount=1&publishedfileids[0]=" + id);
        foreach (IDictionary c in Items(root, "collectiondetails"))
            foreach (IDictionary child in Items(c, "children"))
                if (Convert.ToString(child["filetype"]) == "0" && ids.Count < MaxMods) ids.Add(Convert.ToString(child["publishedfileid"]));   // 2 - вложенная коллекция
        return ids;
    }

    // Названия и картинки. Чужие игры и удалённые моды пропускаются.
    public List<ModInfo> Details(ICollection<string> ids)
    {
        List<ModInfo> mods = new List<ModInfo>();
        if (ids.Count == 0) return mods;
        StringBuilder form = new StringBuilder("itemcount=" + ids.Count);
        int i = 0;
        foreach (string id in ids) form.Append("&publishedfileids[").Append(i++).Append("]=").Append(id);
        foreach (IDictionary d in Items(Ask("GetPublishedFileDetails", form.ToString()), "publishedfiledetails"))
        {
            if (Convert.ToString(d["result"]) != "1" || Convert.ToString(d["consumer_app_id"]) != IsaacAppId) continue;
            string title = Regex.Replace(Convert.ToString(d["title"], CultureInfo.InvariantCulture), @"[\r\n|]", " ").Trim();
            ModInfo m = Make(Convert.ToString(d["publishedfileid"]), title, Convert.ToString(d["preview_url"]).Replace("|", ""));
            mods.Add(m);
            lock (known) known[m.Id] = m;
        }
        SaveCache();
        return mods;
    }

    void SaveCache()
    {
        StringBuilder b = new StringBuilder();
        lock (known) foreach (ModInfo m in known.Values) b.Append(m.Id).Append('|').Append(m.Picture).Append('|').Append(m.Title).Append('\n');
        try { Files.WriteSafely(cacheFile, b.ToString()); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    IDictionary Ask(string method, string form)
    {
        try
        {
            string json = Net.PostForm(Api + "/ISteamRemoteStorage/" + method + "/v1/", form);
            JavaScriptSerializer s = new JavaScriptSerializer();
            s.MaxJsonLength = 16 * 1024 * 1024;
            IDictionary root = (IDictionary)s.DeserializeObject(json);
            return (IDictionary)root["response"];
        }
        catch (WebException) { throw new Refusal(Say.T("Steam сейчас не отвечает, попробуйте позже.", "Steam does not answer right now, try later.")); }
        catch (ArgumentException) { throw new Refusal(Say.T("Steam ответил непонятно, попробуйте позже.", "Steam gave a strange answer, try later.")); }
    }

    static IEnumerable Items(IDictionary d, string name)
    {
        object[] a = d != null && d.Contains(name) ? d[name] as object[] : null;
        return a ?? new object[0];
    }
}
