// Цели на день: что предложить, что взято, что выполнено. Прогресс всегда берётся из сохранения игры, сам лаунчер помнит только выбор.
// В настройках: goals-<ячейка> взятые цели, goals-offer-<ячейка> день и предложенное в этот день, goals-done выполненные с датами, save-slot ячейка.
// За каждую выполненную цель человек получает подарок: картинку из podarki.js. Подарков столько, сколько выполнено целей.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

// Одна из трёх ячеек сохранения в игре
class SaveSlot
{
    public readonly int Number;
    public bool Exists;
    public SaveFile Save;       // null - файла нет или его не прочитать
    public string Stamp = "";   // какой файл прочитан: по нему видно, что он изменился

    public SaveSlot(int number) { Number = number; }

    public void Look(FileInfo file)
    {
        Exists = file != null;
        if (!Exists) { Save = null; Stamp = ""; return; }
        string now = file.FullName + "|" + file.LastWriteTimeUtc.Ticks + "|" + file.Length;
        if (now == Stamp) return;
        SaveFile fresh = SaveFinder.Read(file);
        if (fresh == null && Save != null) return;   // игра как раз пишет: спросим ещё раз позже
        Save = fresh;
        Stamp = fresh == null ? "" : now;
    }
}

class Goals
{
    public const int MaxTaken = 3, OffersADay = 3;
    const int NearListSize = 15;

    public readonly GoalCatalog Catalog = new GoalCatalog(Encoding.UTF8.GetString(Updater.Resource("celi.txt")));
    public readonly SaveFinder Finder = new SaveFinder();
    public SaveFile Save;                        // null - сохранения нет или его не прочитать
    public bool SaveIsBroken;
    public readonly SaveSlot[] Slots = { new SaveSlot(1), new SaveSlot(2), new SaveSlot(3) };
    public int Slot;                             // какая ячейка выбрана, 0 - сохранений нет
    public bool PicturesReady;                   // значки целей и подарки уже лежат рядом со страницей
    public string OpenGroup = "near";            // какой раздел открыт на странице «Все цели»
    public DateTime? Today;                      // только для проверок

    readonly Launcher launcher;
    readonly Random random = new Random();

    public Goals(Launcher owner) { launcher = owner; }

    string Day { get { return (Today ?? DateTime.Now).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture); } }

    // --- Сохранение ---
    // Перечитать, если файл изменился. Возвращает цели, которые за это время выполнены.
    public List<Goal> Update()
    {
        SortedDictionary<int, FileInfo> files = Finder.Find();
        SaveSlot chosen = null, newest = null;
        foreach (SaveSlot s in Slots)
        {
            FileInfo file;
            s.Look(files.TryGetValue(s.Number, out file) ? file : null);
            if (!s.Exists) continue;
            if (launcher.Settings["save-slot"] == s.Number.ToString()) chosen = s;
            if (newest == null || file.LastWriteTimeUtc > files[newest.Number].LastWriteTimeUtc) newest = s;
        }
        chosen = chosen ?? newest;   // человек не выбирал: берём то, в которое играли последним
        Slot = chosen == null ? 0 : chosen.Number;
        Save = chosen == null ? null : chosen.Save;
        SaveIsBroken = chosen != null && chosen.Save == null;
        return Save == null ? new List<Goal>() : CollectDone();
    }

    public void ChooseSlot(int slot) { foreach (SaveSlot s in Slots) if (s.Number == slot && s.Exists) launcher.Settings["save-slot"] = slot.ToString(); }

    // --- Взятые и выполненные ---
    string TakenKey { get { return "goals-" + Slot; } }
    string OfferKey { get { return "goals-offer-" + Slot; } }

    List<int> Numbers(string text)
    {
        List<int> list = new List<int>();
        foreach (string one in text.Split(','))
        {
            int n;
            if (int.TryParse(one, out n) && Catalog.ById.ContainsKey(n) && !list.Contains(n)) list.Add(n);
        }
        return list;
    }

    public List<int> Taken
    {
        get { return Numbers(launcher.Settings[TakenKey]); }
        private set { launcher.Settings[TakenKey] = string.Join(",", value); }
    }

    // Выполненные: номер -> день, по порядку
    public List<KeyValuePair<int, string>> Done
    {
        get
        {
            List<KeyValuePair<int, string>> list = new List<KeyValuePair<int, string>>();
            foreach (string one in launcher.Settings["goals-done"].Split(','))
            {
                string[] p = one.Split(':');
                int n;
                if (p.Length == 2 && int.TryParse(p[0], out n) && Catalog.ById.ContainsKey(n)) list.Add(new KeyValuePair<int, string>(n, p[1]));
            }
            return list;
        }
    }

    public int Gifts { get { return Done.Count; } }

    List<Goal> CollectDone()
    {
        List<Goal> fresh = new List<Goal>();
        List<int> taken = Taken;
        foreach (int id in taken.ToArray())
        {
            if (!Save.Has(id)) continue;
            taken.Remove(id);
            fresh.Add(Catalog.ById[id]);
        }
        if (fresh.Count == 0) return fresh;
        string done = launcher.Settings["goals-done"];
        foreach (Goal g in fresh) done += (done.Length > 0 ? "," : "") + g.Id + ":" + Day;
        launcher.Settings["goals-done"] = done;
        Taken = taken;
        return fresh;
    }

    public void Take(int id)
    {
        if (Save == null || !Catalog.ById.ContainsKey(id) || !CanStart(Catalog.ById[id])) return;
        List<int> taken = Taken;
        if (taken.Contains(id)) return;
        if (taken.Count >= MaxTaken) throw new Refusal(Say.T("Уже взято 3 цели. Выполните или уберите одну из них.", "You already have 3 goals. Finish or drop one of them."));
        taken.Add(id);
        Taken = taken;
    }

    public void Drop(int id)
    {
        List<int> taken = Taken;
        taken.Remove(id);
        Taken = taken;
    }

    // --- Что можно начать ---
    public bool CanStart(Goal g) { return !Save.Has(g.Id) && g.Needs.TrueForAll(Save.Has); }

    // С чего начать, если цель ещё закрыта: первый шаг, который можно сделать уже сейчас
    public Goal FirstStep(Goal g)
    {
        foreach (int n in g.Needs) if (!Save.Has(n)) return CanStart(Catalog.ById[n]) ? Catalog.ById[n] : FirstStep(Catalog.ById[n]);
        return null;
    }

    double Share(Goal g) { GoalProgress p = Catalog.Progress(Save, g); return p.Target > 1 ? (double)p.Now / p.Target : 0; }

    // «50 монет», «100 монет» и «150 монет» - одна лесенка: предлагаем только ближайшую ступень.
    static string Ladder(Goal g) { return g.Rule.IndexOf(':') > 0 && "clw".IndexOf(g.Rule[0]) >= 0 ? g.Rule.Substring(0, g.Rule.IndexOf(':')) : null; }

    List<Goal> Startable()
    {
        Dictionary<string, Goal> steps = new Dictionary<string, Goal>();
        List<Goal> list = new List<Goal>();
        foreach (Goal g in Catalog.All)
        {
            if (!CanStart(g)) continue;
            string ladder = Ladder(g);
            if (ladder == null) { list.Add(g); continue; }
            if (!steps.ContainsKey(ladder) || Catalog.Progress(Save, g).Target < Catalog.Progress(Save, steps[ladder]).Target) steps[ladder] = g;
        }
        list.AddRange(steps.Values);
        return list;
    }

    // Начатое, сначала то, что ближе к концу
    public List<Goal> Near()
    {
        List<Goal> list = Startable().FindAll(delegate(Goal g) { return Share(g) > 0; });
        list.Sort(delegate(Goal a, Goal b) { int c = Share(b).CompareTo(Share(a)); return c != 0 ? c : a.Id.CompareTo(b.Id); });
        return list.Count > NearListSize ? list.GetRange(0, NearListSize) : list;
    }

    // --- Предложения на день ---
    public List<int> Offers()
    {
        if (Save == null) return new List<int>();
        List<int> taken = Taken;
        string saved = launcher.Settings[OfferKey];
        List<int> offers = saved.StartsWith(Day + ":") ? LastOffers : Pick(new List<int>());
        return offers.FindAll(delegate(int id) { return !taken.Contains(id) && CanStart(Catalog.ById[id]); });
    }

    List<int> LastOffers { get { string saved = launcher.Settings[OfferKey]; return Numbers(saved.Substring(saved.IndexOf(':') + 1)); } }

    public void OtherOffers() { if (Save != null) Pick(LastOffers); }

    // Три разные цели: почти готовая, спокойная и потруднее. Те, что уже показывали (old), второй раз подряд не берём.
    List<int> Pick(List<int> old)
    {
        List<int> taken = Taken, picked = new List<int>();
        List<Goal> pool = Startable().FindAll(delegate(Goal g) { return !taken.Contains(g.Id) && (g.Level < 4 || Share(g) >= 0.7); });
        List<Goal> fresh = pool.FindAll(delegate(Goal g) { return !old.Contains(g.Id); });
        if (fresh.Count >= OffersADay) pool = fresh;
        List<Goal> near = Near().FindAll(delegate(Goal g) { return pool.Contains(g) && Share(g) >= 0.5; });
        if (near.Count > 4) near = near.GetRange(0, 4);
        PickOne(picked, near, pool);
        PickOne(picked, pool.FindAll(delegate(Goal g) { return g.Level <= 2 && Share(g) < 0.5; }), pool);
        PickOne(picked, pool.FindAll(delegate(Goal g) { return g.Level == 3 || g.Group == "pers"; }), pool);
        launcher.Settings[OfferKey] = Day + ":" + string.Join(",", picked);
        return picked;
    }

    void PickOne(List<int> picked, List<Goal> wanted, List<Goal> any)
    {
        foreach (List<Goal> from in new[] { wanted, any })
        {
            // Сначала раздел, потом цель: иначе почти всегда выпадали бы победы за героев, их больше всего
            Dictionary<string, List<Goal>> groups = new Dictionary<string, List<Goal>>();
            foreach (Goal g in from)
            {
                if (picked.Contains(g.Id) || picked.Exists(delegate(int id) { return Catalog.ById[id].Group == g.Group; })) continue;
                string key = g.Hero >= 0 ? "h" + g.Hero % 4 : g.Group;
                if (!groups.ContainsKey(key)) groups[key] = new List<Goal>();
                groups[key].Add(g);
            }
            if (groups.Count == 0) continue;
            List<List<Goal>> list = new List<List<Goal>>(groups.Values);
            List<Goal> group = list[random.Next(list.Count)];
            picked.Add(group[random.Next(group.Count)].Id);
            return;
        }
    }
}
