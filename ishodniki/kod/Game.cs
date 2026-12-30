// Всё, что лаунчер знает про саму игру, Steam и Windows: открыта ли игра, настройки онлайна, ярлыки.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.Win32;

static class Game
{
    public static bool IsRunning { get { return Process.GetProcessesByName("isaac-ng").Length > 0; } }
    public static void Start() { Process.Start("steam://rungameid/250900"); }

    // --- Steam: моды скачает только открытый Steam, в который вошли ---
    public static bool SteamIsReady
    {
        get
        {
            if (Process.GetProcessesByName("steam").Length == 0) return false;
            object user = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam\ActiveProcess", "ActiveUser", 0);
            return user is int && (int)user != 0;
        }
    }

    public static void WaitForSteam(Launcher launcher)
    {
        if (SteamIsReady) return;
        launcher.Log("note", Say.T("Открываю Steam и жду, пока вы войдёте в аккаунт...", "Opening Steam and waiting for you to sign in..."));
        launcher.Progress(16, Say.T("Жду Steam", "Waiting for Steam"));
        try { Process.Start("steam://open/main"); }
        catch (System.ComponentModel.Win32Exception) { throw new Refusal(Say.T("Steam не найден. Установите Steam и игру.", "Steam was not found. Install Steam and the game.")); }
        for (int i = 0; i < 180; i++)
        {
            Thread.Sleep(1000);
            if (SteamIsReady) { Thread.Sleep(3000); return; }
        }
        throw new Refusal(Say.T("Steam так и не открылся. Войдите в него сами и нажмите ещё раз.", "Steam did not open. Sign in yourself and try again."));
    }

    // --- Папка игры ---
    // null - не нашли. Библиотек Steam может быть несколько, на разных дисках.
    public static string Folder
    {
        get
        {
            string steam = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string;
            if (steam == null) return null;
            List<string> libraries = new List<string> { steam };
            foreach (Match m in Regex.Matches(Files.ReadOrNull(Path.Combine(steam, @"steamapps\libraryfolders.vdf")) ?? "", "\"path\"\\s+\"([^\"]+)\"")) libraries.Add(m.Groups[1].Value.Replace(@"\\", @"\"));
            foreach (string library in libraries)
                if (File.Exists(Path.Combine(library, @"steamapps\appmanifest_250900.acf"))) return Path.Combine(library, @"steamapps\common\The Binding of Isaac Rebirth");
            return null;
        }
    }

    // --- options.ini ---
    static string OptionsFile { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), @"My Games\Binding of Isaac Repentance+\options.ini"); } }

    static string Option(string name)
    {
        Match m = Regex.Match(Files.ReadOrNull(OptionsFile) ?? "", @"(?m)^" + name + @"=(\S+)");
        return m.Success ? m.Groups[1].Value : "";
    }

    // Самый важный совет первый: страница показывает их по одному
    public static List<string> Tips()
    {
        List<string> tips = new List<string>();
        int delay;
        bool crossplay = Option("EosCrossplay") == "2", slow = int.TryParse(Option("OnlineInputDelay"), out delay) && delay < 3;
        if (crossplay && slow) tips.Add(Say.T("Выключите в игре Crossplay и поставьте Input Delay 3 (Настройки, Онлайн). Иначе друг может не войти, а игра тормозить у обоих.", "In the game, turn Crossplay off and set Input Delay to 3 (Options, Online). Otherwise your friend may not be able to join, and the game may slow down for both of you."));
        else if (crossplay) tips.Add(Say.T("Выключите Crossplay в игре (Настройки, Онлайн), иначе друг может не войти к вам.", "Turn Crossplay off in the game (Options, Online), or your friend may not be able to join."));
        else if (slow) tips.Add(Say.T("Поставьте в игре Input Delay 3, сейчас " + delay + " (Настройки, Онлайн). Иначе игра может тормозить у обоих.", "Set Input Delay to 3 in the game, now it is " + delay + " (Options, Online). Otherwise the game may slow down for both of you."));
        if (Option("ItemDescriptionsEnabled") == "1") tips.Add(Say.T("Описания игры закрывают описания из мода. Уберите их на странице «Починка».", "The game's own descriptions cover the ones from the mod. Hide them on the Repair page."));
        return tips;
    }

    public static void HideOwnDescriptions(Launcher launcher)
    {
        if (IsRunning) throw new Refusal(Say.T("Сначала закройте Айзека: он перезапишет настройки.", "Close Isaac first: it would overwrite the settings."));
        if (!File.Exists(OptionsFile)) throw new Refusal(Say.T("Настроек игры ещё нет. Запустите Айзека один раз и закройте.", "There are no game settings yet. Start Isaac once and close it."));
        if (Option("ItemDescriptionsEnabled") == "0") { launcher.Log("ok", Say.T("Описания самой игры уже выключены.", "The game's own descriptions are already off.")); return; }
        string text = File.ReadAllText(OptionsFile, new UTF8Encoding(false));
        string fresh = Regex.Replace(text, @"(?m)^ItemDescriptionsEnabled=\d+", "ItemDescriptionsEnabled=0");
        if (fresh == text) throw new Refusal(Say.T("В настройках игры нет такой строки. Запустите Айзека один раз и закройте.", "The game settings have no such line. Start Isaac once and close it."));
        string copy = OptionsFile + ".do-launchera";
        if (!File.Exists(copy)) File.Copy(OptionsFile, copy);
        Files.WriteSafely(OptionsFile, fresh);
        launcher.Log("ok", Say.T("Готово: остались только описания из мода.", "Done: only the descriptions from the mod are left."));
    }

    // --- Ярлыки и установка лаунчера ---
    public static readonly string Home = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Programs\Isaac-launcher");
    public static bool LauncherIsInstalled { get { return Updater.Exe.StartsWith(Home, StringComparison.OrdinalIgnoreCase); } }

    public static string InstallLauncher()
    {
        Directory.CreateDirectory(Home);
        string exe = Path.Combine(Home, "Isaac-launcher.exe");
        try { File.WriteAllBytes(exe, File.ReadAllBytes(Updater.Exe)); }
        catch (IOException) { throw new Refusal(Say.T("Лаунчер уже установлен и открыт. Закройте его и повторите.", "The launcher is already installed and open. Close it and try again.")); }
        MakeShortcut(Environment.SpecialFolder.DesktopDirectory, exe);
        MakeShortcut(Environment.SpecialFolder.Programs, exe);
        return exe;
    }

    public static void MakeShortcut(Environment.SpecialFolder where, string exe)
    {
        object shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        string file = Path.Combine(Environment.GetFolderPath(where), Say.T("Сборка Айзека.lnk", "Isaac Launcher.lnk"));
        object link = shell.GetType().InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { file });
        SetProperty(link, "TargetPath", exe);
        SetProperty(link, "WorkingDirectory", Path.GetDirectoryName(exe));
        SetProperty(link, "Description", Say.T("Играть в Айзека вдвоём", "Play Isaac together"));
        link.GetType().InvokeMember("Save", BindingFlags.InvokeMethod, null, link, null);
    }

    static void SetProperty(object o, string name, object value) { o.GetType().InvokeMember(name, BindingFlags.SetProperty, null, o, new[] { value }); }
}
