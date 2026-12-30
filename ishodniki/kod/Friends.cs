// Друзья. Сервер хранит о человеке три вещи: код друга, имя и строку сборки (ISAAC-...). Файлы модов через него не идут.
// Без сервера всё остальное работает: сборку можно передать текстом.
//
// Личность на этом компьютере - случайный секрет. Код друга сервер получает из него сам (sha256), поэтому
// чужим кодом не назваться. Пока человек не нажал «Включить», лаунчер серверу ничего не отправляет.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

class Friend { public string Code, Nick, Build; public bool Online; }

class FriendsClient
{
    readonly Launcher launcher;
    public string TestServer;                       // только для проверок
    public List<Friend> List = new List<Friend>();
    public string Problem = "";                     // почему список не обновился; пусто - всё хорошо
    readonly object gate = new object();

    public FriendsClient(Launcher owner) { launcher = owner; }

    // Адрес сервера приходит в подписанном описании версии. Нет адреса - раздел друзей показывает только обмен текстом.
    public string Server { get { return TestServer ?? (launcher.Updater.Release != null ? launcher.Updater.Release.FriendsServer : launcher.Settings["server"]); } }
    public bool Available { get { return Server.Length > 0; } }
    public bool On { get { return Available && launcher.Settings["secret"].Length > 0; } }
    public string MyCode { get { return launcher.Settings["my-code"]; } }

    public void TurnOn(string nick)
    {
        if (launcher.Settings["secret"].Length == 0)
        {
            byte[] b = new byte[24];
            using (RNGCryptoServiceProvider r = new RNGCryptoServiceProvider()) r.GetBytes(b);
            launcher.Settings["secret"] = BitConverter.ToString(b).Replace("-", "").ToLowerInvariant();
        }
        Rename(nick);
        Sync(null, null);
        if (Problem.Length > 0) throw new Refusal(Problem);
    }

    public void Rename(string nick)
    {
        nick = Regex.Replace(nick ?? "", @"[\p{C}<>|]", "").Trim();
        launcher.Settings["nick"] = nick.Length > 20 ? nick.Substring(0, 20) : nick;
    }

    // Один запрос делает всё: говорит «я здесь», отдаёт мою сборку, добавляет или убирает друга и приносит список.
    public void Sync(string add, string remove)
    {
        if (!On) return;
        lock (gate)
        {
            Dictionary<string, object> q = new Dictionary<string, object>();
            q["secret"] = launcher.Settings["secret"];
            q["nick"] = launcher.Settings["nick"];
            q["build"] = launcher.ShareCode;
            if (add != null) q["add"] = CleanCode(add);
            if (remove != null) q["remove"] = CleanCode(remove);
            JavaScriptSerializer json = new JavaScriptSerializer();
            IDictionary a;
            try { a = (IDictionary)json.DeserializeObject(Net.PostJson(Server + "/v1/sync", json.Serialize(q))); }
            catch (WebException e) { launcher.Journal.Write("net", "друзья: " + e.Message); Fail(Say.T("Сервер друзей не отвечает. Сборку можно передать текстом.", "The friends server does not answer. You can still send the build as text."), add); return; }
            catch (ArgumentException) { Fail(Say.T("Сервер друзей ответил непонятно.", "The friends server gave a strange answer."), add); return; }

            Problem = "";
            launcher.Settings["my-code"] = Convert.ToString(a["code"]);
            List<Friend> list = new List<Friend>();
            foreach (IDictionary f in (object[])a["friends"])
            {
                Friend x = new Friend();
                x.Code = Convert.ToString(f["code"]);
                x.Nick = Convert.ToString(f["nick"]);
                x.Build = Convert.ToString(f["build"]);
                x.Online = Convert.ToBoolean(f["online"]);
                list.Add(x);
            }
            List = list;
            string error = a.Contains("error") ? Convert.ToString(a["error"]) : "";
            if (error == "not-found") throw new Refusal(Say.T("Такого кода нет. Проверьте буквы: друг должен был включить у себя раздел «Друзья».", "There is no such code. Check the letters: your friend has to turn the Friends page on first."));
            if (error == "self") throw new Refusal(Say.T("Это ваш собственный код. Нужен код друга.", "This is your own code. Enter the code of your friend."));
            if (error == "too-many") throw new Refusal(Say.T("Больше 50 друзей добавить нельзя.", "No more than 50 friends can be added."));
        }
    }

    void Fail(string text, string add)
    {
        Problem = text;
        if (add != null) throw new Refusal(text);
    }

    static string CleanCode(string code) { return Regex.Replace(code.ToUpperInvariant(), "[^A-Z0-9]", ""); }

    public Friend Find(string code)
    {
        foreach (Friend f in List) if (f.Code == code) return f;
        return null;
    }
}
