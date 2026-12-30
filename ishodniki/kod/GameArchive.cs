// Архивы игры resources\packed\*.a: достаём из них картинки для страницы «Цели». Своих копий чужих рисунков у нас нет.
// Какой спрайт у какой цели, написано в src\dannye\risunki.txt, из чего собраны подарки - в podarki.txt.
// Устройство архива: ARCH000, вид (0 просто зашифрован, 2 ещё и сжат), где таблица (4 байта), сколько файлов (2 байта).
// Запись таблицы, 5 чисел: два хеша имени, где лежит, размер, сумма. То же самое умеет perevod.ps1 в папке сборки.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Text;

static class GoalPictures
{
    // Кладёт в папку cel-<номер>.png (значок вещи, которую откроет цель) и podarok-<имя>.png (кадры подарка в ряд).
    // Возвращает, сколько вышло: без них страница тоже работает.
    public static int Extract(string gameFolder, string folder, Predicate<int> needed)
    {
        string packed = Path.Combine(gameFolder, @"resources\packed");
        if (!Directory.Exists(packed)) return 0;
        Dictionary<string, List<string[]>> icons = IconList(needed);   // спрайт -> строки risunki.txt, которым он нужен
        Dictionary<string, Bitmap> parts = new Dictionary<string, Bitmap>();  // спрайты для подарков
        foreach (GiftPicture gift in GiftPicture.All) foreach (string name in gift.Sprites) parts[name] = null;
        int done = 0;
        foreach (string[] place in GameArchive.Places)
        {
            string file = Path.Combine(packed, place[0]);
            if (!File.Exists(file)) continue;
            using (GameArchive a = new GameArchive(file))
            {
                foreach (string name in new List<string>(icons.Keys))
                {
                    byte[] png = a.Read(place[1] + name);
                    if (png == null) continue;
                    using (Bitmap sprite = new Bitmap(new MemoryStream(png)))
                        foreach (string[] line in icons[name])
                            if (SaveIcon(sprite, line.Length > 2 ? line[2] : "", Path.Combine(folder, "cel-" + line[0] + ".png"))) done++;
                    icons.Remove(name);
                }
                foreach (string name in new List<string>(parts.Keys))
                {
                    byte[] png = parts[name] == null ? a.Read(place[1] + name) : null;
                    if (png != null) parts[name] = new Bitmap(new MemoryStream(png));
                }
            }
        }
        foreach (GiftPicture gift in GiftPicture.All) if (gift.Save(parts, Path.Combine(folder, "podarok-" + gift.Name + ".png"))) done++;
        foreach (Bitmap b in parts.Values) if (b != null) b.Dispose();
        return done;
    }

    static Dictionary<string, List<string[]>> IconList(Predicate<int> needed)
    {
        Dictionary<string, List<string[]>> list = new Dictionary<string, List<string[]>>();
        foreach (string line in Encoding.UTF8.GetString(Updater.Resource("risunki.txt")).Replace("\r", "").Split('\n'))
        {
            string[] p = line.Split('|');
            if (line.StartsWith("#") || p.Length < 2 || !needed(int.Parse(p[0]))) continue;
            if (!list.ContainsKey(p[1])) list[p[1]] = new List<string[]>();
            list[p[1]].Add(p);
        }
        return list;
    }

    // Вырезает из спрайта нужный кусок без пустых краёв и увеличивает в целое число раз, чтобы пиксели остались ровными.
    // В списке значок показан вдвое мельче, 64 на 64, на празднике целиком. where - "x,y,ширина,высота" или пусто.
    static bool SaveIcon(Bitmap sprite, string where, string file)
    {
        const int Side = 128;
        Rectangle r = new Rectangle(0, 0, sprite.Width, sprite.Height);
        if (where.Length > 0) { int[] n = Array.ConvertAll<string, int>(where.Split(','), int.Parse); r.Intersect(new Rectangle(n[0], n[1], n[2], n[3])); }
        r = Trim(sprite, r);
        if (r.Width == 0) return false;
        int longest = Math.Max(r.Width, r.Height);
        float k = longest <= Side / 4 ? 4 : longest <= Side / 2 ? 2 : (float)Side / longest;
        using (Bitmap icon = new Bitmap(Side, Side, PixelFormat.Format32bppArgb))
        {
            using (Graphics g = Graphics.FromImage(icon))
            {
                g.InterpolationMode = longest <= Side / 2 ? InterpolationMode.NearestNeighbor : InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                int w = (int)(r.Width * k), h = (int)(r.Height * k);
                g.DrawImage(sprite, new Rectangle((Side - w) / 4 * 2, (Side - h) / 4 * 2, w, h), r, GraphicsUnit.Pixel);
            }
            icon.Save(file, ImageFormat.Png);
        }
        return true;
    }

    static Rectangle Trim(Bitmap b, Rectangle r)
    {
        int left = r.Right, right = r.Left - 1, top = r.Bottom, bottom = r.Top - 1;
        BitmapData bits = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        int[] row = new int[b.Width];
        for (int y = r.Top; y < r.Bottom; y++)
        {
            Marshal.Copy(new IntPtr(bits.Scan0.ToInt64() + (long)y * bits.Stride), row, 0, row.Length);
            for (int x = r.Left; x < r.Right; x++)
            {
                if ((row[x] >> 24 & 255) == 0) continue;
                if (x < left) left = x;
                if (x > right) right = x;
                if (y < top) top = y;
                bottom = y;
            }
        }
        b.UnlockBits(bits);
        return right < left ? Rectangle.Empty : Rectangle.FromLTRB(left, top, right + 1, bottom + 1);
    }
}

// Подарок за цель: спрайты игры, сложенные в кадры. Строка podarki.txt, как она устроена, написано там же.
class GiftPicture
{
    public string Name;
    public int Width, Height;     // размер кадра
    public int[] Play;            // в каком порядке показывать кадры
    public string[] Sprites, Frames;
    int zoom;

    public static readonly List<GiftPicture> All = ReadAll(Encoding.UTF8.GetString(Updater.Resource("podarki.txt")));

    static List<GiftPicture> ReadAll(string text)
    {
        List<GiftPicture> list = new List<GiftPicture>();
        foreach (string line in text.Replace("\r", "").Split('\n'))
        {
            if (line.Length == 0 || line[0] == '#') continue;
            string[] p = line.Split('|');
            int[] size = Numbers(p[2]);
            list.Add(new GiftPicture { Name = p[0], zoom = int.Parse(p[1]), Width = size[0], Height = size[1], Play = Numbers(p[3]), Sprites = p[4].Split(';'), Frames = new List<string>(p).GetRange(5, p.Length - 5).ToArray() });
        }
        return list;
    }

    static int[] Numbers(string text) { return Array.ConvertAll<string, int>(text.Split(','), int.Parse); }

    // Рисует все кадры в ряд. false - в игре нет нужного спрайта.
    public bool Save(Dictionary<string, Bitmap> parts, string file)
    {
        foreach (string name in Sprites) if (parts[name] == null) return false;
        using (Bitmap row = new Bitmap(Width * Frames.Length, Height, PixelFormat.Format32bppArgb))
        using (Bitmap big = new Bitmap(row.Width * zoom, Height * zoom, PixelFormat.Format32bppArgb))
        {
            using (Graphics g = PixelGraphics(row))
                for (int i = 0; i < Frames.Length; i++)
                {
                    g.SetClip(new Rectangle(i * Width, 0, Width, Height));
                    foreach (string piece in Frames[i].Split(';'))
                    {
                        int[] n = Numbers(piece);
                        using (ImageAttributes look = new ImageAttributes())
                        {
                            look.SetColorMatrix(new ColorMatrix { Matrix33 = n[9] / 255f });
                            g.DrawImage(parts[Sprites[n[0]]], new Rectangle(i * Width + n[5], n[6], n[7], n[8]), n[1], n[2], n[3], n[4], GraphicsUnit.Pixel, look);
                        }
                    }
                }
            using (Graphics g = PixelGraphics(big)) g.DrawImage(row, new Rectangle(0, 0, big.Width, big.Height), 0, 0, row.Width, row.Height, GraphicsUnit.Pixel);
            big.Save(file, ImageFormat.Png);
            using (Bitmap shade = Shade(row)) shade.Save(file.Replace(".png", "-ten.png"), ImageFormat.Png);
        }
        return true;
    }

    // Первый показанный кадр без цвета, чёрным: таким виден подарок, который ещё не получен. Тёмные места плотнее, светлые прозрачнее
    Bitmap Shade(Bitmap row)
    {
        Bitmap shade = new Bitmap(Width * zoom, Height * zoom, PixelFormat.Format32bppArgb);
        using (Graphics g = Graphics.FromImage(shade))
            for (int y = 0; y < Height; y++)
                for (int x = 0; x < Width; x++)
                {
                    Color c = row.GetPixel(Play[0] * Width + x, y);
                    if (c.A > 100) using (Brush ink = new SolidBrush(Color.FromArgb(255 - (c.R * 3 + c.G * 6 + c.B) * 17 / 200, 0, 0, 0))) g.FillRectangle(ink, x * zoom, y * zoom, zoom, zoom);
                }
        return shade;
    }

    static Graphics PixelGraphics(Bitmap b)
    {
        Graphics g = Graphics.FromImage(b);
        g.InterpolationMode = InterpolationMode.NearestNeighbor;
        g.PixelOffsetMode = PixelOffsetMode.Half;
        return g;
    }
}

class GameArchive : IDisposable
{
    readonly BinaryReader file;
    readonly bool packed;
    readonly byte[] table;
    readonly Dictionary<ulong, int> index = new Dictionary<ulong, int>();

    public GameArchive(string path)
    {
        file = new BinaryReader(new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite));
        if (Encoding.ASCII.GetString(file.ReadBytes(7)) != "ARCH000") throw new InvalidDataException("это не архив игры: " + path);
        int kind = file.ReadByte();
        if (kind != 0 && kind != 2) throw new InvalidDataException("незнакомый вид архива " + kind + ": " + path);
        packed = kind == 2;
        uint tableAt = file.ReadUInt32();
        int count = file.ReadUInt16();
        file.BaseStream.Position = tableAt;
        table = file.ReadBytes(count * 20);
        for (int i = 0; i < count; i++) index[Key(BitConverter.ToUInt32(table, i * 20), BitConverter.ToUInt32(table, i * 20 + 4))] = i * 20;
    }

    public void Dispose() { file.Close(); }

    // В каком архиве искать и как там начинаются имена. Более новые дополнения идут первыми.
    public static readonly string[][] Places = {
        new[] { "repentance.a", "resources-dlc3/" }, new[] { "afterbirthp.a", "resources/" }, new[] { "afterbirth.a", "resources/" }, new[] { "graphics.a", "resources/" } };

    // Файлы по именам из всех архивов игры. Чего в игре нет, того нет и в ответе.
    public static Dictionary<string, byte[]> ReadAll(string gameFolder, string[] names)
    {
        Dictionary<string, byte[]> found = new Dictionary<string, byte[]>();
        foreach (string[] place in Places)
        {
            string path = Path.Combine(gameFolder, @"resources\packed", place[0]);
            if (found.Count == names.Length || !File.Exists(path)) continue;
            using (GameArchive a = new GameArchive(path))
                foreach (string name in names)
                {
                    byte[] data = found.ContainsKey(name) ? null : a.Read(place[1] + name);
                    if (data != null) found[name] = data;
                }
        }
        return found;
    }

    // null - такого файла в архиве нет
    public byte[] Read(string name)
    {
        uint a = 5381, b = 0x5BB2220E;
        foreach (char c in name.ToLowerInvariant()) { a = a * 33 + c; b = (b ^ c) * 0x1000193; }
        int at;
        if (!index.TryGetValue(Key(a, b), out at)) return null;
        file.BaseStream.Position = BitConverter.ToUInt32(table, at + 8);
        int size = (int)BitConverter.ToUInt32(table, at + 12);
        byte[] data = packed ? Unpack(size, b) : Decode(file.ReadBytes((size + 3) & ~3), b);
        Array.Resize(ref data, size);
        return data;
    }

    static ulong Key(uint a, uint b) { return ((ulong)a << 32) | b; }

    static byte[] Decode(byte[] d, uint seed)
    {
        byte[] o = new byte[d.Length];
        uint key = (seed ^ 0xF9524287) | 1;
        for (int i = 0; i + 4 <= d.Length; i += 4)
        {
            uint v = BitConverter.ToUInt32(d, i) ^ key;
            switch (key & 15)
            {
                case 2: v = (v << 24) | ((v & 0xFF00) << 8) | ((v >> 8) & 0xFF00) | (v >> 24); break;
                case 9: v = ((v & 0x00FF00FF) << 8) | ((v >> 8) & 0x00FF00FF); break;
                case 13: v = (v << 16) | (v >> 16); break;
            }
            o[i] = (byte)v; o[i + 1] = (byte)(v >> 8); o[i + 2] = (byte)(v >> 16); o[i + 3] = (byte)(v >> 24);
            uint e = (key << 8) ^ key;
            e ^= e >> 9;
            key = e ^ (e << 23);
        }
        return o;
    }

    // Файл лежит кусками по 1024 байта: сначала сжатые, а с куска ровно в 1024 байта простые, но зашифрованные.
    byte[] Unpack(int size, uint seed)
    {
        MemoryStream squeezed = new MemoryStream(), plain = new MemoryStream();
        IsaacCipher cipher = new IsaacCipher(seed);
        bool isPlain = false;
        int unpacked = 0;
        for (int left = size; left > 0; )
        {
            uint header = file.ReadUInt32();
            int n = (int)(header & 0x7FFFFFFF);
            bool last = header >> 31 != 0;
            if (n >= 2048) throw new InvalidDataException("архив повреждён");
            byte[] part = file.ReadBytes(n);
            if (!last && n == 1024) isPlain = true;
            if (isPlain) { cipher.Apply(part); plain.Write(part, 0, n); left -= n; }
            else { squeezed.Write(part, 0, n); unpacked += Math.Min(left, 1024); left -= 1024; }
            if (last) break;
        }
        byte[] result = new byte[unpacked + plain.Length];
        plain.ToArray().CopyTo(result, unpacked);
        squeezed.Position = 0;
        using (DeflateStream s = new DeflateStream(squeezed, CompressionMode.Decompress))
            for (int at = 0, n; at < unpacked && (n = s.Read(result, at, unpacked - at)) > 0; at += n) { }
        return result;
    }

    // Генератор случайных чисел ISAAC (совпадение имён), начальное состояние заполняет PCG32
    class IsaacCipher
    {
        readonly uint[] m = new uint[256], numbers = new uint[256];
        uint a, b, c;
        int at;

        public IsaacCipher(uint seed)
        {
            ulong state = ((ulong)seed << 32) | ((((seed << 15) ^ seed) << 8) ^ (seed >> 9) ^ seed);
            for (int i = 0; i < 256; i++)
            {
                uint x = (uint)(state >> 27) ^ (uint)(state >> 45);
                int turn = (int)(state >> 59);
                numbers[i] = (x >> turn) | (x << ((32 - turn) & 31));
                state = unchecked(state * 6364136223846793005UL + 127);
            }
            uint[] q = { 0x1367df5a, 0x95d90059, 0xc3163e4b, 0x0f421ad8, 0xd92a4a78, 0xa51a3c49, 0xc4efea1b, 0x30609119 };
            for (int round = 0; round < 2; round++)
                for (int i = 0; i < 256; i += 8)
                {
                    for (int j = 0; j < 8; j++) q[j] += round == 0 ? numbers[i + j] : m[i + j];
                    q[0] ^= q[1] << 11; q[3] += q[0]; q[1] += q[2];
                    q[1] ^= q[2] >> 2; q[4] += q[1]; q[2] += q[3];
                    q[2] ^= q[3] << 8; q[5] += q[2]; q[3] += q[4];
                    q[3] ^= q[4] >> 16; q[6] += q[3]; q[4] += q[5];
                    q[4] ^= q[5] << 10; q[7] += q[4]; q[5] += q[6];
                    q[5] ^= q[6] >> 4; q[0] += q[5]; q[6] += q[7];
                    q[6] ^= q[7] << 8; q[1] += q[6]; q[7] += q[0];
                    q[7] ^= q[0] >> 9; q[2] += q[7]; q[0] += q[1];
                    for (int j = 0; j < 8; j++) m[i + j] = q[j];
                }
            More();
        }

        void More()
        {
            c++;
            b += c;
            for (int i = 0; i < 256; i++)
            {
                uint x = m[i];
                switch (i & 3) { case 0: a ^= a << 13; break; case 1: a ^= a >> 6; break; case 2: a ^= a << 2; break; default: a ^= a >> 16; break; }
                a += m[(i + 128) & 255];
                uint y = m[(x >> 2) & 255] + a + b;
                m[i] = y;
                b = m[(y >> 10) & 255] + x;
                numbers[i] = b;
            }
            at = 0;
        }

        public void Apply(byte[] d)
        {
            uint v = 0;
            for (int i = 0; i < d.Length; i++)
            {
                if ((i & 3) == 0) { v = numbers[at++]; if (at == 256) More(); } else v >>= 8;
                d[i] ^= (byte)v;
            }
        }
    }
}
