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
        s["owner"] = l.IsOwner;
        s["counter"] = l.Settings["counter"];
        s["launcher"] = l.Updater.MyVersion.ToString();
        s["build"] = build == Updater.NoBuild ? "" : build.ToString();
        s["published"] = l.Updater.Release == null ? "" : l.Updater.Release.Build.ToString();
        s["status"] = status;
        s["number"] = ShareCode.Pretty(l.Number);
        s["expected"] = ShareCode.Pretty(l.Settings["expected"]);
        s["share"] = build == Updater.NoBuild ? "" : l.ShareCode;
        s["changed"] = l.Choice.Off.Count + l.Choice.Added.Count;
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
