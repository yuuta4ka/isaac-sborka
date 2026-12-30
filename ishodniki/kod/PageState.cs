// Всё, что видит страница, одним куском данных. Страница сама ничего не хранит: получила state(...) и перерисовалась.
// Поля разбирает функция state в okno.js, менять их вместе.
using System;
using System.Collections.Generic;
using System.IO;
using System.Web.Script.Serialization;

static class PageState
{
    public static string Build(Launcher l, string theme, bool winter, string status)
    {
        Dictionary<string, object> s = new Dictionary<string, object>();
        Version build = l.BuildVersion;
        s["lang"] = Say.Language;
        s["theme"] = theme;
        s["winter"] = winter;
        s["look"] = l.LookReady;
        s["owner"] = l.IsOwner;
        s["counter"] = l.Settings["counter"];
        s["launcher"] = l.Updater.MyVersion.ToString();
        s["build"] = build == Updater.NoBuild ? "" : build.ToString();
        s["published"] = l.Updater.Release == null ? "" : l.Updater.Release.Build.ToString();
        s["status"] = status;
        s["number"] = ShareCode.Pretty(l.Number);
        s["expected"] = ShareCode.Pretty(l.Settings["expected"]);
        s["mods"] = Mods(l);
        s["news"] = l.BuildText("NOVOSTI");
        s["manual"] = l.BuildText("INSTRUKCIYA");
        s["tips"] = l.DoNotStartGame ? new List<string>() : Game.Tips();
        s["friendsAvailable"] = l.Friends.Available;
        s["friendsOn"] = l.Friends.On;
        s["friendsProblem"] = l.Friends.Problem;
        s["myCode"] = l.Friends.MyCode;
        s["nick"] = l.Settings["nick"];
        s["friends"] = FriendsList(l);
        s["goals"] = GoalsState(l.Goals);
        JavaScriptSerializer json = new JavaScriptSerializer();
        json.MaxJsonLength = 16 * 1024 * 1024;
        return json.Serialize(s);
    }

    static List<object> Mods(Launcher l)
    {
        List<object> list = new List<object>();
        foreach (ModInfo m in l.Catalog())
        {
            ModState state;
            bool known = l.ModStates.TryGetValue(m.Id, out state);
            Dictionary<string, object> d = new Dictionary<string, object>();
            d["id"] = m.Id;
            d["section"] = m.Section;
            d["title"] = m.Title;
            d["picture"] = m.Picture;
            d["about"] = m.About;
            d["locked"] = m.Locked;
            d["added"] = m.Added;
            d["on"] = m.Locked || m.Added || !l.Choice.Off.Contains(m.Id);
            d["skipped"] = known && state.Skipped;
            d["risk"] = known && m.Added ? state.Risk : "";
            d["why"] = known && m.Added ? state.Why : "";
            list.Add(d);
        }
        return list;
    }

    // --- Цели ---
    static Dictionary<string, object> GoalsState(Goals g)
    {
        Dictionary<string, object> s = new Dictionary<string, object>();
        s["ok"] = g.Save != null;
        s["problem"] = g.Save != null ? "" : g.SaveIsBroken
            ? Say.T("Не получается прочитать сохранение игры. Обычно это значит, что вышла новая версия игры.", "The save file cannot be read. Usually it means the game got a new version.")
            : Say.T("Сохранение игры не найдено. Запустите Айзека один раз, и цели появятся.", "No save file was found. Start Isaac once and the goals appear.");
        s["slot"] = g.Slot;
        s["slots"] = Array.ConvertAll<SaveSlot, object>(g.Slots, delegate(SaveSlot one) { return new { n = one.Number, exists = one.Exists, ok = one.Save != null, got = one.Save == null ? 0 : one.Save.UnlockedCount, total = one.Save == null ? 0 : one.Save.Total }; });
        s["pictures"] = g.PicturesReady;
        s["gifts"] = g.Gifts;
        s["giftPictures"] = GiftPicture.All.ConvertAll<object>(delegate(GiftPicture p) { return new { name = p.Name, w = p.Width, h = p.Height, frames = p.Frames.Length, play = p.Play }; });
        List<object> done = new List<object>();
        foreach (KeyValuePair<int, string> one in g.Done) done.Insert(0, new { id = one.Key, title = Tr(g.Catalog.ById[one.Key].Title), reward = Tr(g.Catalog.ById[one.Key].Reward), day = one.Value });
        s["done"] = done;
        if (g.Save == null) return s;
        s["got"] = g.Save.UnlockedCount;
        s["total"] = g.Save.Total;
        s["full"] = g.Taken.Count >= Goals.MaxTaken;
        s["taken"] = g.Taken.ConvertAll<object>(delegate(int id) { return GoalRow(g, g.Catalog.ById[id]); });
        s["offers"] = g.Offers().ConvertAll<object>(delegate(int id) { return GoalRow(g, g.Catalog.ById[id]); });
        s["groups"] = GoalGroups(g);
        s["group"] = g.OpenGroup;
        s["list"] = GroupGoals(g, g.OpenGroup).ConvertAll<object>(delegate(Goal one) { return GoalRow(g, one); });
        return s;
    }

    static string Tr(string[] text) { return text[Say.English ? 1 : 0]; }

    static object GoalRow(Goals g, Goal goal)
    {
        const int NamesShown = 5;
        GoalProgress p = g.Catalog.Progress(g.Save, goal);
        Goal first = g.Save.Has(goal.Id) ? null : g.FirstStep(goal);
        string left = string.Join(", ", p.Left.GetRange(0, Math.Min(NamesShown, p.Left.Count)).ToArray());
        if (p.Left.Count > NamesShown) left += Say.T(" и ещё ", " and ") + (p.Left.Count - NamesShown) + Say.T("", " more");
        return new {
            id = goal.Id, title = Tr(goal.Title), how = Tr(goal.How), reward = Tr(goal.Reward), level = goal.Level, now = p.Now, target = p.Target, left = left,
            first = first == null ? "" : Tr(first.Title), done = g.Save.Has(goal.Id), taken = g.Taken.Contains(goal.Id) };
    }

    // Разделы страницы «Все цели»: сначала общие, потом по героям
    static List<object> GoalGroups(Goals g)
    {
        List<object> list = new List<object>();
        list.Add(new { id = "near", name = Say.T("Почти готово", "Almost there"), done = 0, total = g.Near().Count });
        string[] ids = { "pers", "mir", "kop", "isp", "raz" };
        string[] names = { Say.T("Персонажи", "Characters"), Say.T("Этажи и боссы", "Floors and bosses"), Say.T("Копилки", "Donations"), Say.T("Испытания", "Challenges"), Say.T("Разное", "Other") };
        for (int i = 0; i < ids.Length; i++) list.Add(GoalGroup(g, ids[i], names[i]));
        for (int h = 0; h < g.Catalog.Heroes.Count; h++) list.Add(GoalGroup(g, "h" + h, Tr(g.Catalog.Heroes[h].Name)));
        return list;
    }

    static object GoalGroup(Goals g, string id, string name)
    {
        List<Goal> all = GroupGoals(g, id);
        return new { id = id, name = name, done = all.FindAll(delegate(Goal one) { return g.Save.Has(one.Id); }).Count, total = all.Count };
    }

    // Сначала то, что можно делать, потом закрытое, в конце выполненное
    static List<Goal> GroupGoals(Goals g, string id)
    {
        if (id == "near") return g.Near();
        List<Goal> all = g.Catalog.All.FindAll(delegate(Goal one) { return one.Group == id; });
        List<Goal> sorted = all.FindAll(g.CanStart);
        sorted.AddRange(all.FindAll(delegate(Goal one) { return !g.Save.Has(one.Id) && !g.CanStart(one); }));
        sorted.AddRange(all.FindAll(delegate(Goal one) { return g.Save.Has(one.Id); }));
        return sorted;
    }

    static List<object> FriendsList(Launcher l)
    {
        List<object> list = new List<object>();
        string mine = l.ShareCode;
        foreach (Friend f in l.Friends.List)
        {
            ShareCode c = ShareCode.Find(f.Build);
            Dictionary<string, object> d = new Dictionary<string, object>();
            d["code"] = f.Code;
            d["nick"] = f.Nick.Length > 0 ? f.Nick : f.Code;
            d["online"] = f.Online;
            d["number"] = c == null ? "" : ShareCode.Pretty(c.Number);
            d["version"] = c == null ? "" : c.Build.ToString();
            d["same"] = c != null && l.Number.Length > 0 && c.Number == l.Number && c.Build == l.BuildVersion;
            list.Add(d);
        }
        return list;
    }
}
