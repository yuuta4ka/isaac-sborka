// Окно. Внутри него страница (папка okno), её показывает движок Internet Explorer: он есть в любой Windows.
// Кнопка на странице -> Bridge.Do("команда", "что") -> MainWindow.Do. Обратно: Js("функция", ...) из okno.js.
// Долгая работа идёт в фоне по одной (InBackground), окно при этом живое.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

[ComVisible(true)]
public class Bridge
{
    readonly MainWindow window;
    internal Bridge(MainWindow w) { window = w; }
    public void Ready() { window.BeginInvoke(new Action(window.PageIsReady)); }
    public void Do(string command, string argument) { window.BeginInvoke(new Action(delegate { window.Do(command, argument ?? ""); })); }
    public void ScriptError(string text) { window.PageError(text); }
    public string Sheet(int width, int height) { return window.Sheet(width, height); }
}

class MainWindow : Form
{
    const string DefaultTheme = "pokoj";
    static readonly TimeSpan FriendsPeriod = TimeSpan.FromSeconds(60), SavePeriod = TimeSpan.FromSeconds(5);

    public string StartPage, StartTheme, PageErrorsFile;
    public DateTime? Today;                      // только для проверок новогоднего вида

    readonly Launcher launcher;
    readonly WebBrowser browser = new WebBrowser();
    readonly System.Windows.Forms.Timer minute = new System.Windows.Forms.Timer(), saveWatch = new System.Windows.Forms.Timer();
    readonly string pageFolder;
    readonly Thread look;                        // достаёт из игры бумагу и шрифт, пока открывается страница
    string status = "", theme, lastDay = DateTime.Now.ToShortDateString();
    Version thumbsFor;                           // для какой версии сборки странице уже отданы маленькие картинки
    volatile bool checking = true;              // при запуске спрашиваем GitHub: закрыть окно в это время ничему не мешает
    bool busy, pageReady, closeConfirmed, syncing;
    bool resting;    // окно не активно: снег и подарки замирают, чтобы не мешать игре

    public MainWindow(Launcher l)
    {
        launcher = l;
        Text = Say.T("Сборка Айзека", "Isaac Launcher");
        Icon = Icon.ExtractAssociatedIcon(Updater.Exe);
        BackColor = Color.FromArgb(46, 37, 38);
        float scale;
        using (Graphics g = CreateGraphics()) scale = g.DpiX / 96f;
        Rectangle screen = Screen.PrimaryScreen.WorkingArea;
        ClientSize = new Size(Math.Min((int)(900 * scale), screen.Width - 20), Math.Min((int)(800 * scale), screen.Height - 50));
        MinimumSize = new Size(560, 480);
        StartPosition = FormStartPosition.CenterScreen;
        RestoreSize(screen);

        pageFolder = UnpackPage();
        look = new Thread(LoadLook);
        look.IsBackground = true;
        look.Start();
        browser.Dock = DockStyle.Fill;
        browser.IsWebBrowserContextMenuEnabled = false;
        browser.AllowWebBrowserDrop = false;
        browser.ScriptErrorsSuppressed = true;
        browser.ObjectForScripting = new Bridge(this);
        browser.Navigating += delegate(object s, WebBrowserNavigatingEventArgs e) { if (pageReady) e.Cancel = true; };
        browser.NewWindow += delegate(object s, System.ComponentModel.CancelEventArgs e) { e.Cancel = true; };
        Controls.Add(browser);
        browser.Navigate(Path.Combine(pageFolder, "index.html"));

        launcher.Log = delegate(string kind, string text) { Js("log", kind, text); };
        launcher.Progress = delegate(int percent, string text) { Js("progress", percent, text); };
        launcher.Toast = delegate(string text) { Js("toast", text); };
        minute.Interval = (int)FriendsPeriod.TotalMilliseconds;
        minute.Tick += delegate { SyncFriends(); };
        saveWatch.Interval = (int)SavePeriod.TotalMilliseconds;
        saveWatch.Tick += delegate { CheckSave(false); };
        FormClosing += AskBeforeClosing;
        Activated += delegate { resting = false; Js("rest", resting); };
        Deactivate += delegate { resting = true; Js("rest", resting); };
        FormClosing += delegate(object s, FormClosingEventArgs e) { if (!e.Cancel) SaveSize(); };
        FormClosed += delegate { minute.Stop(); saveWatch.Stop(); DeleteFolder(pageFolder); };
    }

    // Размер окна, каким его оставили в прошлый раз: "900x800" или "900x800 max"
    void RestoreSize(Rectangle screen)
    {
        Match m = Regex.Match(launcher.Settings["window"], @"\A(\d{3,5})x(\d{3,5})( max)?\z");
        if (!m.Success) return;
        Size = new Size(Math.Min(int.Parse(m.Groups[1].Value), screen.Width), Math.Min(int.Parse(m.Groups[2].Value), screen.Height));
        if (m.Groups[3].Success) WindowState = FormWindowState.Maximized;
    }

    void SaveSize()
    {
        Size s = WindowState == FormWindowState.Normal ? Size : RestoreBounds.Size;
        launcher.Settings["window"] = s.Width + "x" + s.Height + (WindowState == FormWindowState.Maximized ? " max" : "");
    }

    // Лаунчер запустили второй раз: вместо второго окна показываем это
    [DllImport("user32.dll")]
    static extern bool ShowWindow(IntPtr window, int how);
    protected override void WndProc(ref Message m)
    {
        if (m.Msg == Program.ShowYourself)
        {
            const int Restore = 9;
            if (WindowState == FormWindowState.Minimized) ShowWindow(Handle, Restore);
            Activate();
        }
        base.WndProc(ref m);
    }

    // --- Страница ---
    // Страница и картинки лежат внутри exe, движку нужны файлы: кладём их во временную папку.
    string UnpackPage()
    {
        string root = Path.Combine(Path.GetTempPath(), "isaac-launcher");
        if (Directory.Exists(root))
            foreach (string old in Directory.GetDirectories(root)) if (!ProcessIsAlive(Path.GetFileName(old))) DeleteFolder(old);   // остались после сбоя
        string folder = Path.Combine(root, Process.GetCurrentProcess().Id.ToString());
        Directory.CreateDirectory(folder);
        foreach (string name in Assembly.GetExecutingAssembly().GetManifestResourceNames())
            if (name.StartsWith("ui.")) File.WriteAllBytes(Path.Combine(folder, name.Substring(3)), Updater.Resource(name));
        return folder;
    }

    static bool ProcessIsAlive(string id)
    {
        int n;
        if (!int.TryParse(id, out n)) return false;
        // Файл лаунчера могли переименовать, поэтому сверяем и со своим именем
        try { using (Process p = Process.GetProcessById(n), me = Process.GetCurrentProcess()) return p.ProcessName == me.ProcessName || p.ProcessName.IndexOf("isaac", StringComparison.OrdinalIgnoreCase) >= 0; }
        catch (ArgumentException) { return false; }
        catch (InvalidOperationException) { return false; }
    }

    static void DeleteFolder(string folder)
    {
        try { Directory.Delete(folder, true); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    void Js(string function, params object[] arguments)
    {
        if (IsDisposed || !IsHandleCreated) return;
        if (InvokeRequired)
        {
            try { BeginInvoke(new Action(delegate { Js(function, arguments); })); }
            catch (InvalidOperationException) { }
            return;
        }
        if (pageReady && browser.Document != null) browser.Document.InvokeScript(function, arguments);
    }

    public string Sheet(int width, int height)
    {
        try { return CalmPictures.MakeSheet(pageFolder, width, height); }
        catch (Exception e) { PageError("лист: " + e.Message); return ""; }
    }

    public void PageError(string text)
    {
        launcher.Journal.Write("page", text);
        if (PageErrorsFile != null) File.AppendAllText(PageErrorsFile, text + "\r\n");
    }

    void Refresh(string newStatus)
    {
        if (newStatus != null) status = newStatus;
        Js("state", PageState.Build(launcher, theme, IsWinter, status));
        if (pageReady && !launcher.BuildVersion.Equals(thumbsFor)) { thumbsFor = launcher.BuildVersion; Js("thumbs", launcher.BuildText("KARTINKI")); }
    }

    // Тёмная рамка окна под тёмную тему. Старые Windows этого не умеют и просто вернут ошибку.
    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);
    void DarkFrame(bool dark)
    {
        const int UseImmersiveDarkMode = 20;
        int value = dark ? 1 : 0;
        try { DwmSetWindowAttribute(Handle, UseImmersiveDarkMode, ref value, sizeof(int)); }
        catch (DllNotFoundException) { }
        catch (EntryPointNotFoundException) { }
    }

    // Новогоднее оформление само появляется 15 декабря и пропадает после 14 января.
    bool IsWinter
    {
        get
        {
            DateTime d = Today ?? DateTime.Now;
            return (d.Month == 12 && d.Day >= 15) || (d.Month == 1 && d.Day <= 14);
        }
    }

    public void PageIsReady()
    {
        pageReady = true;
        look.Join(1500);    // обычно он уже закончил; ждём, чтобы лист не менялся на глазах
        if (resting) Js("rest", resting);
        Updater.DeleteOldExe();
        theme = StartTheme ?? (launcher.Settings["theme"].Length > 0 ? launcher.Settings["theme"] : DefaultTheme);
        DarkFrame(theme == DefaultTheme);
        int count;
        int.TryParse(launcher.Settings["counter"], out count);
        launcher.Settings["counter"] = (count + 1).ToString();
        bool offerInstall = !launcher.IsOwner && !Game.LauncherIsInstalled;
        List<Goal> finished = launcher.Goals.Update();
        Refresh(StatusText());
        Js("page", StartPage ?? (offerInstall ? "setup" : "home"));
        LoadPictures(finished);
        minute.Start();
        saveWatch.Start();
        InBackground(Say.T("Секунду...", "One moment..."), delegate
        {
            try { launcher.Updater.FetchRelease(); }
            catch (Refusal e) { launcher.Log("bad", e.Message); }
            finally { checking = false; }
            if (launcher.Updater.Release != null) launcher.Settings["server"] = launcher.Updater.Release.FriendsServer;
            status = StatusText();
            if (!offerInstall && launcher.Updater.UpdateMyself()) { Restart(Updater.Exe); return; }
            SyncFriends();
        });
    }

    string StatusText()
    {
        if (checking) return Say.T("Смотрю, есть ли обновления...", "Looking for updates...");
        ReleaseInfo r = launcher.Updater.Release;
        Version mine = launcher.BuildVersion;
        if (launcher.IsOwner) return "";
        if (mine == Updater.NoBuild) return r == null ? Say.T("Нет связи с GitHub. Проверьте интернет.", "GitHub does not answer. Check your connection.") : Say.T("Моды скачаются сами", "The mods download themselves");
        if (r == null) return Say.T("Нет связи с GitHub, но играть можно", "GitHub does not answer, but you can play");
        return r.Build > mine ? Say.T("Есть новая сборка ", "New build ") + r.Build : "";   // всё хорошо - ничего не пишем
    }

    // --- Фоновая работа ---
    // Обычно беда видна в ходе работы на главной. Для кнопок с других страниц (quiet) она показывается окошком.
    void InBackground(string caption, Action work, bool quiet = false)
    {
        if (busy) return;
        busy = true;
        Js("busy", true, caption);
        Thread t = new Thread(delegate()
        {
            try { work(); }
            catch (Refusal e)
            {
                if (quiet) { launcher.Journal.Write("bad", e.Message); Tell(e.Message); }
                else { launcher.Log("bad", e.Message); launcher.Progress(0, Say.T("Не получилось", "It did not work")); }
            }
            catch (Exception e)
            {
                launcher.Journal.Write("crash", e.ToString());
                if (quiet) Tell(Say.T("Ошибка: ", "Error: ") + e.Message);
                launcher.Log("bad", Say.T("Ошибка: ", "Error: ") + e.Message);
                launcher.Progress(0, Say.T("Не получилось", "It did not work"));
            }
            try { BeginInvoke(new Action(delegate { busy = false; Js("busy", false, ""); Refresh(null); })); }
            catch (InvalidOperationException) { }
        });
        t.IsBackground = true;
        t.SetApartmentState(ApartmentState.STA);
        t.Start();
    }

    // Друзья обновляются сами по себе, работе не мешают.
    void SyncFriends()
    {
        if (syncing || !launcher.Friends.On) return;
        syncing = true;
        ThreadPool.QueueUserWorkItem(delegate
        {
            try { launcher.Friends.Sync(null, null); }
            catch (Exception e) { launcher.Journal.Write("bad", "друзья: " + e.Message); }
            syncing = false;
            try { BeginInvoke(new Action(delegate { Refresh(null); })); }
            catch (InvalidOperationException) { }
        });
    }

    // --- Цели ---
    // Игра сама пишет сохранение по ходу забега, поэтому выполненная цель видна здесь через несколько секунд.
    void CheckSave(bool always)
    {
        string before = SaveStamps;
        string day = DateTime.Now.ToShortDateString();
        List<Goal> finished = launcher.Goals.Update();
        if (always || before != SaveStamps || day != lastDay) Refresh(null);
        lastDay = day;
        Celebrate(finished);
    }

    string SaveStamps { get { return string.Join("|", Array.ConvertAll<SaveSlot, string>(launcher.Goals.Slots, delegate(SaveSlot s) { return s.Exists + s.Stamp; })); } }

    void Celebrate(List<Goal> finished)
    {
        int gift = launcher.Goals.Gifts - finished.Count;   // номер подарка, считая с нуля
        foreach (Goal g in finished)
        {
            launcher.Journal.Write("goal", "выполнена цель " + g.Id);
            Js("goalDone", g.Id, g.Title[Say.English ? 1 : 0], g.Reward[Say.English ? 1 : 0], gift++);
        }
    }

    // Папка с игрой. null - игры нет или её просили не трогать
    string GameFolder { get { return launcher.Script.GameDir ?? (launcher.DoNotStartGame ? null : Game.Folder); } }

    void LoadLook()
    {
        try
        {
            string game = GameFolder;
            launcher.LookReady = game != null && CalmPictures.Extract(game, pageFolder);
        }
        catch (Exception e) { launcher.Journal.Write("bad", "вид спокойной темы: " + e.Message); }
    }

    // Рисунки достаются около секунды. Праздник за цели, выполненные без лаунчера, ждёт их.
    void LoadPictures(List<Goal> finished)
    {
        ThreadPool.QueueUserWorkItem(delegate
        {
            bool ready = false;
            try
            {
                string game = GameFolder;
                ready = game != null && GoalPictures.Extract(game, pageFolder, launcher.Goals.Catalog.ById.ContainsKey) > 0;
            }
            catch (Exception e) { launcher.Journal.Write("bad", "значки целей: " + e.Message); }
            try { BeginInvoke(new Action(delegate { launcher.Goals.PicturesReady = ready; if (ready) Refresh(null); Celebrate(finished); })); }
            catch (InvalidOperationException) { }
        });
    }

    void Restart(string exe)
    {
        BeginInvoke(new Action(delegate { closeConfirmed = true; Program.ReleaseMutex(); Process.Start(exe); Close(); }));
    }

    void AskBeforeClosing(object sender, FormClosingEventArgs e)
    {
        if (!busy || checking || !pageReady || closeConfirmed || e.CloseReason != CloseReason.UserClosing) return;
        e.Cancel = true;
        Ask(Say.T("Лаунчер ещё работает. Точно закрыть?", "The launcher is still working. Close it anyway?"), "close-yes", "");
    }

    void Ask(string question, string command, string argument) { Js("ask", question, command, argument); }
    void Tell(string text) { Js("ask", text, "", ""); }

    // --- Кнопки ---
    public void Do(string command, string argument)
    {
        switch (command)
        {
            // Можно и во время работы
            case "close-yes": closeConfirmed = true; Close(); return;
            case "theme": if (Regex.IsMatch(argument, @"\A[a-z0-9]{1,20}\z")) { theme = argument; launcher.Settings["theme"] = theme; DarkFrame(theme == DefaultTheme); } return;
            case "open": Open(argument); return;
            case "lang":
                Say.Language = argument == "en" ? "en" : "ru";
                launcher.Settings["lang"] = Say.Language;
                Text = Say.T("Сборка Айзека", "Isaac Launcher");
                launcher.SaveChoiceForScript();
                Refresh(StatusText());
                return;
            case "copy-build":
                if (launcher.BuildVersion == Updater.NoBuild) { Tell(Say.T("Делиться пока нечем. Нажмите «Играть», и сборка скачается.", "There is nothing to share yet. Press Play to download the build.")); return; }
                Copy(launcher.ShareCode, Say.T("Скопировано. Отправьте эту строку другу", "Copied. Send this line to your friend")); return;
            case "copy-my-code": Copy(launcher.Friends.MyCode, Say.T("Скопировано. Отправьте код другу", "Copied. Send the code to your friend")); return;
            case "goal-take":
            case "goal-drop":
            case "goals-more":
            case "goals-group":
            case "save-slot": ChangeGoals(command, argument); return;
            case "copy-report": Copy(launcher.Journal.Report(200), Say.T("Журнал скопирован", "The log is copied")); return;
        }
        if (busy) return;
        try { DoWhenFree(command, argument); }
        catch (Refusal e) { Tell(e.Message); }
        catch (Exception e) { launcher.Journal.Write("crash", e.ToString()); Tell(Say.T("Ошибка: ", "Error: ") + e.Message); }
    }

    void ChangeGoals(string command, string argument)
    {
        Goals g = launcher.Goals;
        try
        {
            if (command == "goal-take") g.Take(int.Parse(argument));
            else if (command == "goal-drop") g.Drop(int.Parse(argument));
            else if (command == "goals-more") g.OtherOffers();
            else if (command == "goals-group") g.OpenGroup = argument;
            else g.ChooseSlot(int.Parse(argument));
        }
        catch (Refusal e) { Js("toast", e.Message); return; }
        CheckSave(true);
    }

    void DoWhenFree(string command, string argument)
    {
        switch (command)
        {
            // Моды
            case "mod": launcher.ToggleMod(argument); Refresh(null); return;
            case "mods-all":
                if (launcher.Choice.Added.Count > 0) Ask(Say.T("Включить все моды сборки? Те, что вы добавили сами, из неё уберутся: ", "Turn on every mod of the build? The mods you added yourself will be removed: ") + launcher.Choice.Added.Count + ".", "mods-all-yes", "");
                else { launcher.ResetChoice(); Refresh(null); }
                return;
            case "mods-all-yes": launcher.ResetChoice(); Refresh(null); return;
            case "mods-none": launcher.TurnAllOff(); Refresh(null); return;
            case "mod-add": Quietly(Say.T("Спрашиваю Steam...", "Asking Steam..."), delegate { launcher.AddMods(argument); }); return;

            // Обмен сборкой
            case "paste-build":
                string text = Clipboard.ContainsText() ? Clipboard.GetText() : "";
                if (ShareCode.Find(text) == null) throw new Refusal(Say.T("Попросите друга нажать «Поделиться», скопируйте строку, которую он пришлёт, и нажмите эту кнопку ещё раз.", "Ask your friend to press Share, copy the line they send you and press this button again."));
                AskToTake(text, Say.T("из скопированной строки", "from the copied line"));
                return;
            case "friend-take":
                Friend f = launcher.Friends.Find(argument);
                if (f == null || ShareCode.Find(f.Build) == null) throw new Refusal(Say.T("Друг ещё не ставил сборку.", "Your friend has not installed the build yet."));
                AskToTake(f.Build, Say.T("игрока ", "of ") + f.Nick);
                return;
            case "take-yes": Quietly(Say.T("Беру сборку...", "Taking the build..."), delegate { launcher.TakeCode(argument); }); return;

            // Друзья
            case "friends-on": Quietly(Say.T("Подключаюсь...", "Connecting..."), delegate { launcher.Friends.TurnOn(argument); }); return;
            case "nick": launcher.Friends.Rename(argument); SyncFriends(); Refresh(null); Js("toast", Say.T("Имя сохранено", "The name is saved")); return;
            case "friend-add": Quietly(Say.T("Добавляю...", "Adding..."), delegate { launcher.Friends.Sync(argument, null); }); return;
            case "friend-remove": Ask(Say.T("Убрать этого друга из списка? У него вы тоже пропадёте.", "Remove this friend? You will disappear from their list as well."), "friend-remove-yes", argument); return;
            case "friend-remove-yes": Quietly(Say.T("Убираю...", "Removing..."), delegate { launcher.Friends.Sync(null, argument); }); return;

            // Игра и починка
            case "undo": Ask(Say.T("Вернуть игру как была? Моды сборки выключатся, ваши прежние включатся.", "Undo everything? The mods of the build are switched off, your own mods are switched on."), "undo-yes", ""); return;
            case "play-plain": if (!launcher.DoNotStartGame) Game.Start(); Js("toast", Say.T("Айзек запускается", "Isaac is starting")); return;
            case "shortcut": Game.MakeShortcut(Environment.SpecialFolder.DesktopDirectory, Updater.Exe); Js("toast", Say.T("Ярлык на рабочем столе", "The shortcut is on the desktop")); return;
        }
        Js("clearLog");
        switch (command)
        {
            case "play": Work(Say.T("Работаю...", "Working..."), delegate { launcher.Play(); SyncFriends(); }); break;
            case "check": Work(Say.T("Проверяю...", "Checking..."), delegate { Finish(launcher.Check(), Say.T("Всё в порядке", "Everything is fine"), Say.T("Нажмите «Поставить заново»", "Press Install again")); }); break;
            case "install": Work(Say.T("Ставлю...", "Installing..."), delegate { Finish(launcher.Reinstall(), Say.T("Готово", "Done"), Say.T("Не получилось", "It did not work")); SyncFriends(); }); break;
            case "undo-yes": Work(Say.T("Возвращаю...", "Undoing..."), delegate { Finish(launcher.Undo(), Say.T("Готово", "Done"), Say.T("Не получилось", "It did not work")); }); break;
            case "descriptions": Work(Say.T("Секунду...", "One moment..."), delegate { Game.HideOwnDescriptions(launcher); Finish(true, Say.T("Готово", "Done"), ""); }); break;
            case "publish": if (launcher.IsOwner) Work("Выкладываю...", delegate { launcher.Progress(10, "Выкладываю"); Finish(launcher.Publish(), "Готово", "Не выложено"); }); break;
            case "setup": Work(Say.T("Ставлю...", "Installing..."), delegate { Restart(Game.InstallLauncher()); }); break;
        }
    }

    void Work(string caption, Action work) { InBackground(caption, work); }
    void Quietly(string caption, Action work) { InBackground(caption, work, true); }
    void Finish(bool ok, string good, string bad) { launcher.Progress(ok ? 100 : 0, ok ? good : bad); }

    void AskToTake(string text, string from)
    {
        ShareCode c = ShareCode.Find(text);
        Ask(Say.T("Взять моды ", "Take the mods ") + from + Say.T("? Они заменят ваш выбор. Добавлено к сборке: ", "? They replace your own choice. Added to the build: ") + c.Choice.Added.Count +
            Say.T(", выключено: ", ", switched off: ") + c.Choice.Off.Count + ".", "take-yes", ShareCode.Write(c.Build, c.Number, c.Choice));
    }

    void Copy(string text, string message)
    {
        if (text.Length == 0) return;
        try { Clipboard.SetDataObject(text, true, 5, 100); Js("toast", message); }
        catch (ExternalException) { Tell(Say.T("Буфер обмена занят другой программой, попробуйте ещё раз.", "Another program is using the clipboard, try again.")); }
    }

    // Страница открывает в браузере только эти адреса
    void Open(string what)
    {
        if (Regex.IsMatch(what, @"\A\d{6,12}\z")) Process.Start("https://steamcommunity.com/sharedfiles/filedetails/?id=" + what);
        else if (what == "github") Process.Start(launcher.Updater.GitHubPage);
        else if (what == "workshop") Process.Start("https://steamcommunity.com/app/250900/workshop/");
        else if (what == "log" && File.Exists(launcher.Journal.FilePath)) Process.Start("notepad.exe", "\"" + launcher.Journal.FilePath + "\"");
    }
}
