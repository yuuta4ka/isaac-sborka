// Вход в программу. Здесь только разбор параметров, защита от второго окна и ловля сбоев.
// Карта всего лаунчера: KAK-USTROENO.md в папке launcher.
using System;
using System.IO;
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("Isaac Launcher")]
[assembly: AssemblyProduct("Isaac Launcher")]
[assembly: AssemblyDescription("Сборка модов Isaac для онлайна вдвоём / Isaac mods for online co-op")]

static class Program
{
    static Mutex singleWindow;
    static bool ownsMutex;

    // Второй запуск просит первое окно показаться: рассылает всем окнам это сообщение, понимает его только лаунчер
    public static readonly uint ShowYourself = RegisterWindowMessage("Isaac-launcher-show");
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern uint RegisterWindowMessage(string name);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr window, uint message, IntPtr a, IntPtr b);
    [DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(int process);

    // Параметры нужны только проверкам (папка testy):
    //   /papka <папка>     где лежат сборка и настройки
    //   /adres <адреса>    откуда брать обновления; подмена безопасна, подпись хозяина проверяется всегда
    //   /server <адрес>    сервер друзей
    //   /steam <адрес>     вместо api.steampowered.com
    //   /igra, /masterskaya <папка>   другая папка игры и скачанных модов
    //   /sohranenie <папка>  другая папка сохранений игры
    //   /bez-igry          не запускать игру и не читать её настройки и сохранения
    //   /tiho <журнал>     без окна: выполнить команды из /delo (через запятую) и выйти
    //   /stranica, /tema, /yazyk, /data   открыть сразу эту страницу, тему, язык, день
    //   /oshibki <журнал>  записывать ошибки страницы; при этом можно открыть второе окно
    [STAThread]
    static int Main(string[] args)
    {
        AllowModernTls();
        Launcher launcher = new Launcher(Arg(args, "/papka"));
        launcher.Journal.Write("start", "лаунчер " + launcher.Updater.MyVersion + ", Windows " + Environment.OSVersion.Version);
        AppDomain.CurrentDomain.UnhandledException += delegate(object s, UnhandledExceptionEventArgs e) { launcher.Journal.Write("crash", Convert.ToString(e.ExceptionObject)); };

        if (Arg(args, "/adres") != null) launcher.Updater.Addresses = Arg(args, "/adres").Split(' ');
        if (Arg(args, "/server") != null) launcher.Friends.TestServer = Arg(args, "/server");
        if (Arg(args, "/steam") != null) launcher.Steam.Api = Arg(args, "/steam");
        launcher.Script.GameDir = Arg(args, "/igra");
        launcher.Script.WorkshopDir = Arg(args, "/masterskaya");
        launcher.DoNotStartGame = Array.IndexOf(args, "/bez-igry") >= 0;
        launcher.Goals.Finder.TestFolder = Arg(args, "/sohranenie") ?? (launcher.DoNotStartGame ? launcher.Folder : null);
        if (Arg(args, "/data") != null) launcher.Goals.Today = DateTime.Parse(Arg(args, "/data"), System.Globalization.CultureInfo.InvariantCulture);
        if (Arg(args, "/yazyk") != null) Say.Language = Arg(args, "/yazyk");

        if (Arg(args, "/tiho") != null) return RunQuietly(launcher, Arg(args, "/tiho"), Arg(args, "/delo") ?? "play");

        bool testWindow = Arg(args, "/oshibki") != null;
        singleWindow = new Mutex(false, "Isaac-launcher-sborka" + (testWindow ? "-proba" + System.Diagnostics.Process.GetCurrentProcess().Id : ""));
        try
        {
            ownsMutex = singleWindow.WaitOne(0);
            if (!ownsMutex)
            {
                const int AnyProcess = -1, AllWindows = 0xFFFF;
                AllowSetForegroundWindow(AnyProcess);
                PostMessage((IntPtr)AllWindows, ShowYourself, IntPtr.Zero, IntPtr.Zero);
                ownsMutex = singleWindow.WaitOne(3000);   // первое окно как раз закрывается, например после обновления
            }
        }
        catch (AbandonedMutexException) { ownsMutex = true; }
        if (!ownsMutex) return 0;

        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.ThreadException += delegate(object s, ThreadExceptionEventArgs e)
        {
            // Сбой одной кнопки не должен закрывать лаунчер.
            launcher.Journal.Write("crash", e.Exception.ToString());
            launcher.Log("bad", Say.T("Ошибка лаунчера: ", "Launcher error: ") + e.Exception.Message);
        };
        MainWindow window = new MainWindow(launcher);
        window.StartPage = Arg(args, "/stranica");
        window.StartTheme = Arg(args, "/tema");
        window.PageErrorsFile = Arg(args, "/oshibki");
        window.Today = launcher.Goals.Today;
        Application.Run(window);
        ReleaseMutex();
        return 0;
    }

    public static void ReleaseMutex()
    {
        if (ownsMutex) { singleWindow.ReleaseMutex(); ownsMutex = false; }
    }

    static string Arg(string[] args, string name)
    {
        int i = Array.IndexOf(args, name);
        return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
    }

    static void AllowModernTls()
    {
        // 3072 - TLS 1.2, 12288 - TLS 1.3. Старая Windows второго не знает.
        try { ServicePointManager.SecurityProtocol = (SecurityProtocolType)(3072 | 12288); }
        catch (NotSupportedException) { ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072; }
    }

    // Работа без окна для проверок. 0 - всё получилось, 1 - понятный отказ, 2 - сбой.
    static int RunQuietly(Launcher launcher, string logFile, string commands)
    {
        using (StreamWriter w = new StreamWriter(logFile, false, new UTF8Encoding(true)))
        {
            w.AutoFlush = true;
            launcher.Log = delegate(string kind, string text) { lock (w) w.WriteLine(kind + "|" + text); };
            launcher.Toast = delegate(string text) { lock (w) w.WriteLine("toast|" + text); };
            try
            {
                bool ok = true;
                foreach (string command in commands.Split(',')) ok = QuietCommand(launcher, command, w) && ok;
                return ok ? 0 : 1;
            }
            catch (Refusal e) { w.WriteLine("bad|" + e.Message); return 1; }
            catch (Exception e) { w.WriteLine("crash|" + e); return 2; }
        }
    }

    static bool QuietCommand(Launcher launcher, string command, StreamWriter w)
    {
        string[] p = command.Split(new[] { '=' }, 2);
        string argument = p.Length > 1 ? p[1] : "";
        switch (p[0])
        {
            case "play": return launcher.Play();
            case "check": return launcher.Check();
            case "install": return launcher.Install();
            case "undo": return launcher.Undo();
            case "update-self": if (launcher.Updater.UpdateMyself()) w.WriteLine("restart|"); return true;
            case "toggle": launcher.ToggleMod(argument); return true;
            case "add": launcher.AddMods(argument); return true;
            case "take": launcher.TakeCode(argument); return true;
            case "code": w.WriteLine("code|" + launcher.ShareCode); return true;
            case "release": launcher.Updater.FetchRelease(); return true;
            case "friends-on": launcher.Friends.TurnOn(argument); w.WriteLine("mycode|" + launcher.Friends.MyCode); return true;
            case "friend-add": launcher.Friends.Sync(argument, null); return true;
            case "friends":
                launcher.Friends.Sync(null, null);
                foreach (Friend f in launcher.Friends.List) w.WriteLine("friend|" + f.Code + "|" + f.Nick + "|" + f.Online + "|" + f.Build);
                return true;
            case "goals":   // выполненное, взятое, предложенное и весь каталог: номер, сколько есть, сколько надо, можно ли начать, с чего начать, что осталось
                foreach (Goal g in launcher.Goals.Update()) w.WriteLine("goal-done|" + g.Id);
                w.WriteLine("save|" + (launcher.Goals.Save == null ? launcher.Goals.SaveIsBroken ? "broken" : "none" : launcher.Goals.Slot + "|" + launcher.Goals.Save.UnlockedCount + "|" + launcher.Goals.Save.Total));
                foreach (SaveSlot s in launcher.Goals.Slots) w.WriteLine("slot|" + s.Number + "|" + (!s.Exists ? "empty" : s.Save == null ? "broken" : s.Save.UnlockedCount.ToString()));
                w.WriteLine("gifts|" + launcher.Goals.Gifts);
                w.WriteLine("taken|" + string.Join(",", launcher.Goals.Taken));
                w.WriteLine("offers|" + string.Join(",", launcher.Goals.Offers()));
                if (launcher.Goals.Save == null) return true;
                foreach (Goal g in launcher.Goals.Catalog.All)
                {
                    GoalProgress o = launcher.Goals.Catalog.Progress(launcher.Goals.Save, g);
                    Goal first = launcher.Goals.FirstStep(g);
                    w.WriteLine("goal|" + g.Id + "|" + o.Now + "|" + o.Target + "|" + (launcher.Goals.Save.Has(g.Id) ? "done" : launcher.Goals.CanStart(g) ? "open" : "locked") + "|" + (first == null ? 0 : first.Id) + "|" + string.Join(", ", o.Left.ToArray()));
                }
                return true;
            case "goal-take": launcher.Goals.Take(int.Parse(argument)); return true;
            case "goal-drop": launcher.Goals.Drop(int.Parse(argument)); return true;
            case "goals-more": launcher.Goals.OtherOffers(); return true;
            case "save-slot": launcher.Goals.ChooseSlot(int.Parse(argument)); return true;
            case "look":
                System.Diagnostics.Stopwatch watch = System.Diagnostics.Stopwatch.StartNew();
                w.WriteLine("look|" + CalmPictures.Extract(launcher.Script.GameDir ?? Game.Folder, argument) + "|" + watch.ElapsedMilliseconds);
                return true;
            case "pictures": w.WriteLine("pictures|" + GoalPictures.Extract(launcher.Script.GameDir ?? Game.Folder, argument, launcher.Goals.Catalog.ById.ContainsKey)); return true;
            default: throw new Refusal("неизвестная команда " + p[0]);
        }
    }
}
