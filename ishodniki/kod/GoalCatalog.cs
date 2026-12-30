// Каталог целей: читает src\dannye\celi.txt и считает по сохранению, сколько уже сделано.
// Номер цели - это номер достижения в игре. Как устроены строки, написано в самом celi.txt.
using System;
using System.Collections.Generic;

class Goal
{
    public int Id, Level, Hero = -1;      // Hero - за кого играть, -1 за любого
    public string Group, Rule;            // раздел и как считать
    public readonly List<int> Needs = new List<int>();   // без каких достижений цель не начать
    public string[] Title, Reward, How;   // по-русски, по-английски
}

struct GoalProgress { public int Now, Target; public List<string> Left; }

class GoalCatalog
{
    class Mark { public int Level; public string Needs; public string[] Title, How; }
    public class Named { public int Unlock; public string[] Name; public string As; }

    // Где в счётчиках лежат отметки: первые 14 героев, Забытый, остальные подряд. У двух последних боссов подряд лежат все.
    static readonly Dictionary<string, int[]> Places = new Dictionary<string, int[]> {
        { "heart", new[] { 27, 203, 214 } }, { "isaac", new[] { 41, 204, 233 } }, { "satan", new[] { 55, 205, 252 } }, { "rush", new[] { 69, 206, 271 } },
        { "bb", new[] { 83, 207, 290 } }, { "lamb", new[] { 97, 208, 309 } }, { "mega", new[] { 116, 209, 328 } }, { "greed", new[] { 130, 210, 347 } },
        { "greedier", new[] { 130, 210, 347 } }, { "hush", new[] { 144, 211, 366 } }, { "delir", new[] { 173, 213, 404 } },
        { "mother", new[] { 423, 437, 438 } }, { "beast", new[] { 457, 471, 472 } } };
    static readonly string[] AllMarks = { "heart", "isaac", "satan", "rush", "bb", "lamb", "mega", "greedier", "hush", "delir", "mother", "beast" };
    static readonly string[] FourBosses = { "isaac", "satan", "bb", "lamb" };
    static readonly string[] RushAndHush = { "rush", "hush" };

    public readonly List<Goal> All = new List<Goal>();
    public readonly Dictionary<int, Goal> ById = new Dictionary<int, Goal>();
    public readonly List<Named> Heroes = new List<Named>();
    readonly Dictionary<string, Mark> marks = new Dictionary<string, Mark>();
    readonly Dictionary<int, string[]> bosses = new Dictionary<int, string[]>(), items = new Dictionary<int, string[]>();

    public GoalCatalog(string text)
    {
        foreach (string line in text.Replace("\r", "").Split('\n'))
        {
            if (line.Length == 0 || line[0] == '#') continue;
            string[] p = line.Split('|');
            switch (p[0])
            {
                case "hero": Heroes.Add(new Named { Unlock = int.Parse(p[2]), Name = new[] { p[3], p[5] }, As = p[4] }); break;
                case "mark": marks[p[1]] = new Mark { Level = int.Parse(p[2]), Needs = p[3], Title = new[] { p[4], p[5] }, How = new[] { p[6], p[7] } }; break;
                case "boss": bosses[int.Parse(p[1])] = new[] { p[2], p[3] }; break;
                case "item": items[int.Parse(p[1])] = new[] { p[2], p[3] }; break;
                case "kill": AddKill(int.Parse(p[1]), p[2], int.Parse(p[3]), new[] { p[4], p[5] }); break;
                case "test": AddChallenge(p); break;
                case "goal":
                    Add(new Goal { Id = int.Parse(p[1]), Group = p[2], Level = int.Parse(p[3]), Rule = p[4], Title = new[] { p[6], p[7] }, Reward = new[] { p[8], p[9] }, How = new[] { p[10], p[11] } }, p[5]);
                    break;
                default: throw new FormatException("celi.txt: " + line);
            }
        }
    }

    void Add(Goal g, string needs)
    {
        if (needs != "-") foreach (string n in needs.Split(',')) if (!g.Needs.Contains(int.Parse(n))) g.Needs.Add(int.Parse(n));
        All.Add(g);
        ById.Add(g.Id, g);
    }

    void AddKill(int id, string mark, int hero, string[] reward)
    {
        Mark m = marks[mark];
        Named h = Heroes[hero];
        Goal g = new Goal { Id = id, Group = "h" + hero, Hero = hero, Level = Math.Max(m.Level, hero >= 17 || hero == 10 ? 3 : 1), Rule = "m" + mark + ":" + hero, Reward = reward, How = m.How };   // Потерянный и порченые труднее
        g.Title = new[] { m.Title[0] + " за " + h.As, m.Title[1] + " as " + h.Name[1] };
        if (h.Unlock != 0) g.Needs.Add(h.Unlock);
        Add(g, m.Needs);
    }

    void AddChallenge(string[] p)
    {
        Goal g = new Goal { Id = int.Parse(p[1]), Group = "isp", Level = 2, Rule = "t" + p[2], Reward = new[] { p[7], p[8] } };
        g.Title = new[] { "Испытание " + p[2] + ": " + p[4], "Challenge " + p[2] + ": " + p[4] };
        g.How = new[] { "В меню игры выберите «Испытания». Последний босс: " + p[5] + ".", "Choose Challenges in the game menu. Last boss: " + p[6] + "." };
        Add(g, p[3]);
    }

    // Отметка: 1 обычная, 2 сложная, 4 и 8 то же самое в сетевой игре
    static bool Done(SaveFile s, string mark, int hero, bool hard)
    {
        int[] place = Places[mark];
        int v = s.Counter(hero < 14 ? place[0] + hero : hero == 14 ? place[1] : place[2] + hero - 15);
        return hard || mark == "heart" || mark == "greedier" ? (v & 10) != 0 : v != 0;
    }

    // Сколько сделано. Цель «x» по сохранению не посчитать: игра говорит только, выполнена она или нет.
    public GoalProgress Progress(SaveFile s, Goal g)
    {
        string rule = g.Rule, rest = rule.Substring(1);
        string[] p = rest.Split(':');
        GoalProgress r = new GoalProgress { Target = 1, Left = new List<string>() };
        switch (rule[0])
        {
            case 'c': r.Now = s.Counter(int.Parse(p[0])); r.Target = int.Parse(p[1]); break;
            case 'l': int floor = int.Parse(p[0]); r.Now = floor < s.Floors.Length ? (int)s.Floors[floor] : 0; r.Target = int.Parse(p[1]); break;
            case 't': int test = int.Parse(rest); r.Now = test < s.Challenges.Length && s.Challenges[test] != 0 ? 1 : 0; break;
            case 's': r.Target = s.Sins.Length; foreach (byte sin in s.Sins) if (sin != 0) r.Now++; break;
            case 'b': Count(ref r, rest, s.Bosses, bosses); break;
            case 'i': Count(ref r, rest, s.Items, items); break;
            case 'k': foreach (string n in rest.Split(',')) if (s.Counter(int.Parse(n)) > 0) r.Now++; r.Target = rest.Split(',').Length; break;
            case 'w':
                r.Target = int.Parse(p[1]);
                for (int h = 0; h < 17; h++) if (Done(s, p[0], h, false)) r.Now++; else if (r.Target == 17) r.Left.Add(Heroes[h].Name[Say.English ? 1 : 0]);
                break;
            case 'h':
                r.Target = int.Parse(rest);
                for (int h = 0; h < r.Target; h++) if (Array.TrueForAll(AllMarks, delegate(string m) { return Done(s, m, h, true); })) r.Now++;
                break;
            case 'm':
                int hero = int.Parse(p[1]);
                string[] list = p[0] == "all" ? AllMarks : p[0] == "four" ? FourBosses : p[0] == "soul" ? RushAndHush : new[] { p[0] };
                r.Target = list.Length;
                foreach (string m in list) if (Done(s, m, hero, p[0] == "all")) r.Now++; else if (list.Length > 1) r.Left.Add(ShortName(m));
                break;
        }
        if (s.Has(g.Id)) r.Now = r.Target;
        r.Now = Math.Min(r.Now, r.Target);
        if (r.Now == 0 || r.Now == r.Target) r.Left.Clear();   // не начато: и так ясно, что осталось всё
        return r;
    }

    void Count(ref GoalProgress r, string ids, byte[] flags, Dictionary<int, string[]> names)
    {
        string[] list = ids.Split(',');
        r.Target = list.Length;
        foreach (string one in list)
        {
            int n = int.Parse(one);
            if (n < flags.Length && flags[n] != 0) r.Now++; else r.Left.Add(names[n][Say.English ? 1 : 0]);
        }
    }

    static string ShortName(string mark)
    {
        switch (mark)
        {
            case "heart": return Say.T("Сердце Мамы", "Mom's Heart");
            case "isaac": return Say.T("Исаак", "Isaac");
            case "satan": return Say.T("Сатана", "Satan");
            case "rush": return Say.T("Босс-раш", "Boss Rush");
            case "bb": return "???";
            case "lamb": return Say.T("Агнец", "The Lamb");
            case "mega": return Say.T("Мегасатана", "Mega Satan");
            case "greedier": return Say.T("Сверхалчность", "Ultra Greedier");
            case "hush": return Say.T("Тишина", "Hush");
            case "delir": return Say.T("Делириум", "Delirium");
            case "mother": return Say.T("Мать", "Mother");
            default: return Say.T("Зверь", "The Beast");
        }
    }
}
