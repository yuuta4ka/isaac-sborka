// Сердце лаунчера: что происходит по каждой кнопке. Окна здесь нет, поэтому то же самое гоняют проверки (Program, /tiho).
//
// Кто здесь кто:  Updater - GitHub и подпись,  Script - запуск sborka.ps1,  Choice - выбор модов,
//                 Steam - каталог Мастерской,  Friends - друзья,  Goals - цели,  Settings - личные настройки,  Journal - журнал.
// Хозяин сборки - тот, у кого рядом с лаунчером лежит закрытый ключ. У него сборка своя, обновления он не качает, а выкладывает.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

class Launcher
{
    public readonly string Folder;
    public readonly bool IsOwner;
    public readonly Journal Journal;
    public readonly Settings Settings;
    public readonly Updater Updater;
    public readonly BuildScript Script;
    public readonly SteamCatalog Steam;
    public readonly FriendsClient Friends;
    public bool LookReady;      // бумага и шрифт спокойной темы уже лежат рядом со страницей
    public readonly Goals Goals;
    public ModChoice Choice;
    public Dictionary<string, ModState> ModStates = new Dictionary<string, ModState>();   // что sborka.ps1 сказал о каждом моде
    public bool NewGameVersion;     // игра обновилась, а сборка под неё ещё не вышла
    public bool DoNotStartGame;

    // Куда показывать ход работы. Окно подставляет сюда свои функции.
    Action<string, string> showLog = delegate { };
    public Action<string, string> Log
    {
        get { return showLog; }
        set { showLog = delegate(string kind, string text) { Journal.Write(kind, text); value(kind, text); }; }
    }
    public Action<int, string> Progress = delegate { };
    public Action<string> Toast = delegate { };   // короткое сообщение внизу окна

    public Launcher(string folder)
    {
        Folder = folder ?? Path.GetDirectoryName(Updater.Exe);
        IsOwner = File.Exists(Path.Combine(Folder, "zakrytyj-klyuch.xml"));
        Journal = new Journal(Folder);
        Settings = new Settings(Folder);
        if (Settings["lang"] == "ru" || Settings["lang"] == "en") Say.Language = Settings["lang"];
        Updater = new Updater(this);
        Script = new BuildScript(this);
        Steam = new SteamCatalog(Folder);
        Friends = new FriendsClient(this);
        Goals = new Goals(this);
        Choice = ModChoice.Load(ChoiceFile);
        Log = delegate { };
    }

    // --- Сборка на этом компьютере ---
    public string BuildFolder { get { return IsOwner ? Path.Combine(Path.GetDirectoryName(Folder), "Isaac-online-sborka") : Path.Combine(Folder, "sborka"); } }

    // Текст из папки сборки на языке пользователя: NOVOSTI.txt или NOVOSTI-EN.txt
    public string BuildText(string name)
    {
        string english = Say.English ? Files.ReadOrNull(Path.Combine(BuildFolder, name + "-EN.txt")) : null;
        return english ?? Files.ReadOrNull(Path.Combine(BuildFolder, name + ".txt")) ?? "";
    }

    string ScriptText { get { return Files.ReadOrNull(Path.Combine(BuildFolder, "sborka.ps1")) ?? ""; } }

    public Version BuildVersion
    {
        get
        {
            Match m = Regex.Match(ScriptText, @"(?m)^\$Versiya = '(\d+\.\d+\.\d+)'");
            return m.Success ? new Version(m.Groups[1].Value) : Updater.NoBuild;
        }
    }

    // --- Выбор модов ---
    string ChoiceFile { get { return Path.Combine(Folder, "vybor.txt"); } }
    public string SaveChoiceForScript() { Choice.Save(ChoiceFile); return ChoiceFile; }

    // Каталог: моды сборки из MODY.txt и добавленные пользователем
    public List<ModInfo> Catalog()
    {
        List<ModInfo> list = new List<ModInfo>();
        string script = ScriptText;
        foreach (string line in BuildText("MODY").Replace("\r", "").Split('\n'))
        {
            string[] p = line.Split(new[] { '|' }, 5);
            if (p.Length < 5) continue;
            Match flags = Regex.Match(script, @"(?m)Id='" + Regex.Escape(p[0]) + "'.*$");
            if (Say.English && flags.Value.Contains("RuOnly=$true")) continue;
            ModInfo m = new ModInfo();
            m.Id = p[0]; m.Section = p[1]; m.Title = p[2]; m.Picture = p[3]; m.About = p[4];
            m.Locked = flags.Value.Contains("Locked=$true");
            list.Add(m);
        }
        foreach (KeyValuePair<string, string> a in Choice.Added)
        {
            ModInfo known = Steam.Known(a.Key), m = new ModInfo();
            m.Id = a.Key;
            m.Added = true;
            m.Section = Say.T("Добавлены вами", "Added by you");
            m.Title = known != null ? known.Title : a.Value.Length > 0 ? a.Value : a.Key;
            m.Picture = known != null ? known.Picture : "";
            m.About = "";
            list.Add(m);
        }
        return list;
    }

    public int EnabledModsCount
    {
        get
        {
            int n = 0;
            foreach (ModInfo m in Catalog()) if (m.Locked || !Choice.Off.Contains(m.Id)) n++;
            return n;
        }
    }

    void ChoiceChanged(string expectedNumber)
    {
        Settings["expected"] = expectedNumber;   // номер, который должен получиться после «Взять сборку друга»
        ModStates.Clear();
        SaveChoiceForScript();
    }

    public void ToggleMod(string id)
    {
        foreach (ModInfo m in Catalog())
        {
            if (m.Id != id) continue;
            if (m.Locked) return;
            if (m.Added) { Choice.Added.Remove(id); Toast(Say.T("Убран из сборки: ", "Removed from the build: ") + m.Title); }
            else if (!Choice.Off.Remove(id)) Choice.Off.Add(id);
            ChoiceChanged("");
            return;
        }
    }

    public void ResetChoice() { Choice = new ModChoice(); ChoiceChanged(""); }

    public void TurnAllOff()
    {
        foreach (ModInfo m in Catalog()) if (!m.Locked && !m.Added) Choice.Off.Add(m.Id);
        ChoiceChanged("");
    }

    // Добавить мод или целую коллекцию по ссылке
    public void AddMods(string link)
    {
        HashSet<string> own = new HashSet<string>();
        foreach (ModInfo m in Catalog()) if (!m.Added) own.Add(m.Id);
        int added = 0;
        List<ModInfo> found = Steam.Resolve(link);
        ModChoice next = Choice.Copy();   // окно в это время может читать нынешний выбор
        foreach (ModInfo m in found)
        {
            if (own.Contains(m.Id)) { if (next.Off.Remove(m.Id)) added++; }   // мод уже в сборке: просто включаем
            else if (!next.Added.ContainsKey(m.Id)) { next.Added[m.Id] = m.Title; added++; }
        }
        if (added > 0) { Choice = next; ChoiceChanged(""); }
        Toast(added == 0 ? Say.T("Эти моды уже включены", "These mods are already on") : Say.T("Добавлено модов: ", "Mods added: ") + added);
    }

    // --- Обмен сборкой ---
    // Номер известен, только если нынешний выбор уже проходил через sborka.ps1.
    public string Number { get { return Settings["number-for"] == NumberKey ? Settings["number"] : ""; } }
    string NumberKey { get { return BuildVersion + Choice.Key; } }
    public string ShareCode { get { return global::ShareCode.Write(BuildVersion, Number, Choice); } }

    public void TakeCode(string text)
    {
        ShareCode c = global::ShareCode.Find(text);
        if (c == null) throw new Refusal(Say.T("Здесь нет сборки. Нужна строка, которая начинается со слова ISAAC.", "There is no build here. The line has to start with the word ISAAC."));
        List<string> unknown = new List<string>();
        foreach (string id in c.Choice.Added.Keys) if (Steam.Known(id) == null) unknown.Add(id);
        try { Steam.Details(unknown); }
        catch (Refusal) { }   // без названий обойдёмся: останутся номера
        foreach (string id in new List<string>(c.Choice.Added.Keys)) { ModInfo m = Steam.Known(id); c.Choice.Added[id] = m == null ? "" : m.Title; }
        Choice = c.Choice;
        ChoiceChanged(c.Number == global::ShareCode.UnknownNumber ? "" : c.Number);
        Toast(c.Build == BuildVersion
            ? Say.T("Готово. Нажмите «Играть»", "Done. Press Play")
            : Say.T("У друга сборка ", "Your friend has build ") + c.Build + Say.T(". Нажмите «Играть» оба, и сборки совпадут", ". Both press Play to get the same one"));
    }

    // Запомнить, что показал sborka.ps1, и сравнить номер с ожидаемым
    void Remember(ScriptResult r)
    {
        ModStates = r.Mods;
        NewGameVersion = r.NewGame;
        if (r.Number.Length == 0) return;
        Settings["number"] = r.Number;
        Settings["number-for"] = NumberKey;
    }

    void CompareNumbers()
    {
        string mine = Number, expected = Settings["expected"];
        if (mine.Length == 0) return;
        Log("kod", Say.T("Номер сборки: ", "Build number: ") + global::ShareCode.Pretty(mine));
        if (expected.Length > 0)
        {
            if (expected == mine) Log("ok", Say.T("Номер такой же, как у друга. Можно играть вместе.", "The number is the same as your friend's. You can play together."));
            else Log("bad", Say.T("У друга номер ", "Your friend's number is ") + global::ShareCode.Pretty(expected) + Say.T(", он отличается: у кого-то старая версия мода. Нажмите оба «Починка», «Поставить заново».", ", it differs: one of you has an old version of a mod. Both of you: Repair, Install again."));
        }
        else if (!IsOwner && Choice.Key.Length == 0 && Updater.Release != null && Updater.Release.Build == BuildVersion && Updater.Release.Number.Length == 8 && Updater.Release.Number != mine)
            Log("note", Say.T("С выхода сборки обновился какой-то мод. Играть можно, если у друга такой же номер.", "Some mod was updated since the build came out. You can play if your friend has the same number."));
    }

    // --- Кнопки ---
    public bool Play()
    {
        if (Game.IsRunning) throw new Refusal(Say.T("Айзек уже запущен.", "Isaac is already running."));
        bool fresh = !IsOwner && Updater.UpdateBuild();
        Progress(18, Say.T("Проверяю сборку", "Checking the build"));
        bool ok = false;
        if (!fresh)
        {
            ScriptResult check = RunQuietCheck();
            Remember(check);
            ok = check.Ok;
        }
        if (!ok) ok = Install();
        else CompareNumbers();
        if (!ok)
        {
            Progress(0, NewGameVersion ? Say.T("Игра обновилась", "The game was updated") : Say.T("Сборка не встала", "The build was not installed"));
            Log("bad", NewGameVersion
                ? Say.T("Вышла новая версия игры, сборка под неё ещё готовится. Пока можно играть без сборки: «Починка», «Запустить без сборки».", "There is a new version of the game and the build for it is not ready yet. You can play without the build: Repair, Start without the build.")
                : Say.T("Сборка не встала, игру не запускаю. Красные строки выше говорят почему.", "The build was not installed, so the game is not started. The red lines above say why."));
            return false;
        }
        Progress(100, Say.T("Приятной игры!", "Have fun!"));
        if (!DoNotStartGame) Game.Start();
        Log("ok", Say.T("Айзек запускается!", "Isaac is starting!"));
        return true;
    }

    // Проверка перед игрой: её «отличается» не беда, а повод поставить, поэтому красных строк не показываем.
    ScriptResult RunQuietCheck()
    {
        Action<string, string> show = showLog;
        showLog = delegate(string kind, string text) { if (kind == "bad") Journal.Write("check", text); else show(kind, text); };
        try { return Script.Run("-CheckOnly"); }
        finally { showLog = show; }
    }

    public bool Install()
    {
        if (Game.IsRunning) throw new Refusal(Say.T("Айзек запущен. Закройте его и нажмите ещё раз.", "Isaac is running. Close it and try again."));
        if (Script.GameDir == null) Game.WaitForSteam(this);
        Progress(18, Say.T("Ставлю моды. Первый раз это несколько минут", "Installing mods. The first time takes a few minutes"));
        ScriptResult r = Script.Run("");
        Remember(r);
        if (r.Ok) CompareNumbers();
        return r.Ok;
    }

    public bool Reinstall()
    {
        if (!IsOwner) Updater.UpdateBuild();
        return Install();
    }

    public bool Check()
    {
        Progress(10, Say.T("Проверяю сборку", "Checking the build"));
        ScriptResult r = Script.Run("-CheckOnly");
        Remember(r);
        if (r.Ok) CompareNumbers();
        return r.Ok;
    }

    public bool Undo()
    {
        if (Game.IsRunning) throw new Refusal(Say.T("Сначала закройте Айзека.", "Close Isaac first."));
        Progress(10, Say.T("Возвращаю игру", "Undoing"));
        return Script.Run("-Restore").Ok;
    }

    // Только хозяин: подписать и выложить сборку на GitHub
    public bool Publish()
    {
        int code = Script.RunPowerShell(Path.Combine(Folder, "vylozhit.ps1"), "", delegate(string line)
        {
            line = line.Trim();
            if (line.Length > 0) Log(BuildScript.KindOf(line), Regex.Replace(line, @"^\[(OK|!!|i)\]\s*", ""));
        });
        Log(code == 0 ? "ok" : "bad", code == 0 ? "Готово! Друг получит сборку, когда нажмёт «Играть»." : "Не выложено.");
        return code == 0;
    }
}
