// Сохранение игры: где лежит и что в нём. Лаунчер его только читает, никогда не пишет.
//
// Файл rep+persistentgamedata<ячейка>.dat: 16 букв заголовка, 4 байта, потом разделы, в конце сумма.
// Раздел: вид, длина, сколько записей (по 4 байта), потом сами записи. Виды перечислены в Parse.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Microsoft.Win32;

class SaveFile
{
    public byte[] Unlocked, Items, Sins, Bosses, Challenges;   // открыто, видел предмет, победил грех, победил босса, прошёл испытание
    public uint[] Counters, Floors;                            // счётчики (номера: repentogon.com, EventCounter) и сколько раз пройден этаж

    public bool Has(int achievement) { return achievement == 0 || (achievement < Unlocked.Length && Unlocked[achievement] != 0); }
    public int Counter(int n) { return n < Counters.Length ? (int)Math.Min(Counters[n], int.MaxValue) : 0; }
    public int UnlockedCount { get { int n = 0; for (int i = 1; i < Unlocked.Length; i++) if (Unlocked[i] != 0) n++; return n; } }
    public int Total { get { return Unlocked.Length - 1; } }

    // null - файл недописан, испорчен или от незнакомой версии игры
    public static SaveFile Parse(byte[] d)
    {
        if (d.Length < 64 || Encoding.ASCII.GetString(d, 0, 11) != "ISAACNGSAVE" || Checksum(d, 16, d.Length - 4) != BitConverter.ToUInt32(d, d.Length - 4)) return null;
        SaveFile s = new SaveFile();
        for (int at = 20; at + 12 <= d.Length; )
        {
            uint kind = BitConverter.ToUInt32(d, at);
            long count = BitConverter.ToUInt32(d, at + 8);
            int size = kind == 2 || kind == 3 || kind == 8 || kind == 9 ? 4 : 1;
            at += 12;
            if (kind < 1 || kind > 10) break;   // 11 - бестиарий, дальше ничего нужного нет
            if (at + count * size > d.Length) return null;
            byte[] bytes = new byte[count * size];
            Buffer.BlockCopy(d, at, bytes, 0, bytes.Length);
            at += bytes.Length;
            if (kind == 1) s.Unlocked = bytes;
            else if (kind == 2) s.Counters = Numbers(bytes);
            else if (kind == 3) s.Floors = Numbers(bytes);
            else if (kind == 4) s.Items = bytes;
            else if (kind == 5) s.Sins = bytes;
            else if (kind == 6) s.Bosses = bytes;
            else if (kind == 7) s.Challenges = bytes;
        }
        return s.Unlocked == null || s.Unlocked.Length < 2 || s.Counters == null || s.Floors == null || s.Items == null || s.Sins == null || s.Bosses == null || s.Challenges == null ? null : s;
    }

    static uint[] Numbers(byte[] bytes)
    {
        uint[] n = new uint[bytes.Length / 4];
        Buffer.BlockCopy(bytes, 0, n, 0, n.Length * 4);
        return n;
    }

    // Как CRC32, но таблица построена со знаковым сдвигом: так считает сама игра.
    static uint Checksum(byte[] d, int from, int to)
    {
        uint[] table = new uint[256];
        for (int i = 0; i < 256; i++)
        {
            int x = i;
            for (int k = 0; k < 8; k++) x = (x & 1) != 0 ? (x >> 1) ^ unchecked((int)0xEDB88320) : x >> 1;
            table[i] = unchecked((uint)x);
        }
        uint sum = ~0xFEDCBA76;
        for (int i = from; i < to; i++) sum = table[(sum & 255) ^ d[i]] ^ (sum >> 8);
        return ~sum;
    }
}

// Ищет сохранения. С облаком Steam игра держит их в папке Steam, без облака в «Документах»: берём то, что новее.
class SaveFinder
{
    public string TestFolder;   // только для проверок

    static string SteamFolder { get { return Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string; } }

    IEnumerable<string> Folders()
    {
        if (TestFolder != null) { yield return TestFolder; yield break; }
        yield return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), @"My Games\Binding of Isaac Repentance+");
        string users = SteamFolder == null ? null : Path.Combine(SteamFolder, "userdata");
        if (users == null || !Directory.Exists(users)) yield break;
        // Вошедший в Steam сейчас. Если Steam закрыт, смотрим всех.
        object user = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam\ActiveProcess", "ActiveUser", 0);
        string mine = user is int && (int)user != 0 ? Path.Combine(users, unchecked((uint)(int)user) + @"\250900\remote") : null;
        if (mine != null && Directory.Exists(mine)) { yield return mine; yield break; }
        foreach (string one in Directory.GetDirectories(users)) yield return Path.Combine(one, @"250900\remote");
    }

    // Ячейка (1, 2, 3) -> самый новый файл
    public SortedDictionary<int, FileInfo> Find()
    {
        SortedDictionary<int, FileInfo> found = new SortedDictionary<int, FileInfo>();
        try
        {
            foreach (string folder in Folders())
                for (int slot = 1; slot <= 3; slot++)
                    foreach (string name in new[] { "rep+persistentgamedata", "persistentgamedata" })
                    {
                        FileInfo f = new FileInfo(Path.Combine(folder, name + slot + ".dat"));
                        if (f.Exists && (!found.ContainsKey(slot) || f.LastWriteTimeUtc > found[slot].LastWriteTimeUtc)) found[slot] = f;
                    }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        return found;
    }

    // Игра может писать файл прямо сейчас, поэтому не мешаем ей и не ждём.
    public static SaveFile Read(FileInfo file)
    {
        try
        {
            using (FileStream f = new FileStream(file.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                if (f.Length > 4 * 1024 * 1024) return null;
                byte[] d = new byte[f.Length];
                int n = 0, k;
                while (n < d.Length && (k = f.Read(d, n, d.Length - n)) > 0) n += k;
                return n == d.Length ? SaveFile.Parse(d) : null;
            }
        }
        catch (IOException) { return null; }
        catch (UnauthorizedAccessException) { return null; }
    }
}
