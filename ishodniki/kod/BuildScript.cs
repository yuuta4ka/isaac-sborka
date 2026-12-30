// Запуск sborka.ps1 без чёрного окна. Скрипт делает всю работу с игрой, лаунчер только читает его строки:
//   [OK] ... [!!] ... [i] ...   сообщения для человека
//   #number|561EF4A7            номер сборки
//   #mod|<номер>|ok|<green, yellow, red>|<почему>     мод стоит, оценка для онлайна
//   #mod|<номер>|skipped        мод пропущен: не скачался или обновился
//   #download|<сколько>|<всего>, #newgame (игра обновилась, сборка под неё ещё не сделана)
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

class ModState { public bool Skipped; public string Risk = "green", Why = ""; }

class ScriptResult
{
    public bool Ok, NewGame;
    public string Number = "";
    public readonly Dictionary<string, ModState> Mods = new Dictionary<string, ModState>();
}

class BuildScript
{
    const int SilenceLimitMinutes = 12;   // столько молчания значит, что скрипт завис
    readonly Launcher launcher;
    public string GameDir, WorkshopDir;   // только для проверок

    public BuildScript(Launcher owner) { launcher = owner; }

    string ScriptPath { get { return Path.Combine(launcher.BuildFolder, "sborka.ps1"); } }

    // keys: "" - поставить, "-CheckOnly" - проверить, "-Restore" - вернуть игру как была
    public ScriptResult Run(string keys)
    {
        string script = Files.ReadOrNull(ScriptPath);
        if (script == null) throw new Refusal(Say.T("Сборки ещё нет: она не скачалась. Проверьте интернет и попробуйте снова.", "There is no build yet: it was not downloaded. Check your connection and try again."));
        if (script.Contains("$Choice")) keys += " -Choice " + Quote(launcher.SaveChoiceForScript());
        if (GameDir != null) keys += " -GameDir " + Quote(GameDir) + " -WorkshopDir " + Quote(WorkshopDir);

        ScriptResult result = new ScriptResult();
        int total = Math.Max(1, launcher.EnabledModsCount);
        int code = RunPowerShell(ScriptPath, keys, delegate(string line) { ReadLine(line.Trim(), result, total); });
        result.Ok = code == 0;
        return result;
    }

    void ReadLine(string line, ScriptResult result, int total)
    {
        if (line.Length == 0) return;
        if (line[0] == '#')
        {
            string[] p = line.Substring(1).Split('|');
            if (p[0] == "number" && p.Length > 1) result.Number = p[1];
            else if (p[0] == "newgame") result.NewGame = true;
            else if (p[0] == "download" && p.Length > 2) launcher.Progress(18, Say.T("Steam проверяет моды: ", "Steam is checking mods: ") + p[1] + Say.T(" из ", " of ") + p[2]);
            else if (p[0] == "mod" && p.Length > 2)
            {
                ModState m = new ModState();
                m.Skipped = p[2] == "skipped";
                if (p.Length > 4) { m.Risk = p[3]; m.Why = p[4]; }
                result.Mods[p[1]] = m;
                launcher.Progress(20 + Math.Min(70, result.Mods.Count * 70 / total), Say.T("Моды: ", "Mods: ") + Math.Min(total, result.Mods.Count) + Say.T(" из ", " of ") + total);
            }
            return;
        }
        // Суммы отдельных модов и подсказки про .cmd людям в окне не нужны.
        if (Regex.IsMatch(line, "^(Отпечаток модов|Build number):")) return;
        line = Regex.Replace(line, @"^(\[OK\]|\[!!\]) \[[0-9A-F]{8}\] ", "$1 ").Replace(" Запустите 1-USTANOVIT.", "");
        launcher.Log(KindOf(line), Regex.Replace(line, @"^\[(OK|!!|i)\]\s*", ""));
    }

    public static string KindOf(string line)
    {
        if (line.StartsWith("[OK]")) return "ok";
        if (line.StartsWith("[!!]") || line.StartsWith("Осталось") || line.StartsWith("Left to fix")) return "bad";
        if (line.StartsWith("[i]")) return "note";
        if (line.StartsWith("ВЕРСИЯ") || line.StartsWith("BUILD VERSION")) return "kod";
        return "";
    }

    static string Quote(string s) { return "'" + s.Replace("'", "''") + "'"; }

    public int RunPowerShell(string script, string keys, Action<string> onLine)
    {
        string command = "[Console]::OutputEncoding=New-Object Text.UTF8Encoding $false; try { & " + Quote(script) + " " + keys +
            "; if (-not $?) { exit 1 }; exit 0 } catch { Write-Host ('[!!] ' + $_.Exception.Message); exit 1 }";
        ProcessStartInfo i = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe"),
            "-NoProfile -NonInteractive -ExecutionPolicy Bypass -EncodedCommand " + Convert.ToBase64String(Encoding.Unicode.GetBytes(command)));
        i.UseShellExecute = false;
        i.CreateNoWindow = true;
        i.RedirectStandardOutput = true;
        i.RedirectStandardError = true;
        i.StandardOutputEncoding = new UTF8Encoding(false);
        i.WorkingDirectory = Path.GetDirectoryName(script);
        launcher.Journal.Write("script", Path.GetFileName(script) + " " + keys);
        DateTime lastLine = DateTime.Now;
        using (Process p = new Process())
        {
            p.StartInfo = i;
            p.OutputDataReceived += delegate(object s, DataReceivedEventArgs e) { if (e.Data != null) { lastLine = DateTime.Now; onLine(e.Data); } };
            p.ErrorDataReceived += delegate(object s, DataReceivedEventArgs e) { if (!string.IsNullOrEmpty(e.Data)) launcher.Journal.Write("stderr", e.Data); };
            p.Start();
            p.BeginOutputReadLine();
            p.BeginErrorReadLine();
            while (!p.WaitForExit(1000))
                if ((DateTime.Now - lastLine).TotalMinutes > SilenceLimitMinutes)
                {
                    p.Kill();
                    throw new Refusal(Say.T("Установка зависла, я её остановил. Попробуйте ещё раз.", "The installation got stuck, so it was stopped. Try again."));
                }
            p.WaitForExit();   // дочитать последние строки
            launcher.Journal.Write("script", "код " + p.ExitCode);
            return p.ExitCode;
        }
    }
}
