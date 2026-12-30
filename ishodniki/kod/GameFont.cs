// Рукописный шрифт самой игры для спокойной темы. В архивах игры он лежит картинкой, а странице нужен файл шрифта,
// поэтому обводим каждую букву и складываем обычный TTF. Делается при запуске, в папку страницы: своей копии шрифта у нас нет.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;

class GameFont
{
    const int Unit = 64;             // сколько единиц шрифта в одной точке картинки
    const double CapShare = 0.72;    // какую часть размера шрифта занимает заглавная буква, как у обычных шрифтов
    const int Edge = 110;            // точка плотнее этого уже принадлежит букве

    class Letter { public int X, Y, W, H, Dx, Dy, Advance, Page; }

    readonly Dictionary<int, Letter> letters = new Dictionary<int, Letter>();
    readonly Pixels[] pages;
    readonly int capHeight, baseLine;

    // Имена картинок, на которых лежат буквы
    public static string[] PageNames(byte[] fnt)
    {
        for (int p = 4; p + 5 <= fnt.Length; p += 5 + BitConverter.ToInt32(fnt, p + 1))
            if (fnt[p] == 3) return Encoding.ASCII.GetString(fnt, p + 5, BitConverter.ToInt32(fnt, p + 1)).Split(new[] { '\0' }, StringSplitOptions.RemoveEmptyEntries);
        return new string[0];
    }

    // Файл .fnt (BMFont): куски "вид, размер, данные", в куске 4 по 20 байт на букву
    public GameFont(byte[] fnt, Pixels[] pictures)
    {
        pages = pictures;
        for (int p = 4; p + 5 <= fnt.Length; )
        {
            int kind = fnt[p], size = BitConverter.ToInt32(fnt, p + 1);
            p += 5;
            if (kind == 4)
                for (int i = p; i + 20 <= p + size; i += 20)
                {
                    int code = BitConverter.ToInt32(fnt, i);
                    if (IsNeeded(code) && !letters.ContainsKey(code))
                        letters[code] = new Letter { X = BitConverter.ToUInt16(fnt, i + 4), Y = BitConverter.ToUInt16(fnt, i + 6), W = BitConverter.ToUInt16(fnt, i + 8), H = BitConverter.ToUInt16(fnt, i + 10), Dx = BitConverter.ToInt16(fnt, i + 12), Dy = BitConverter.ToInt16(fnt, i + 14), Advance = BitConverter.ToInt16(fnt, i + 16), Page = fnt[i + 18] };
                }
            p += size;
        }
        // Строка стоит на нижнем крае буквы «Н»
        Letter h = letters['Н'];
        int top = h.H, bottom = 0;
        for (int y = 0; y < h.H; y++) for (int x = 0; x < h.W; x++) if (Alpha(h, x, y) > Edge) { top = Math.Min(top, y); bottom = Math.Max(bottom, y); }
        capHeight = bottom - top + 1;
        baseLine = h.Dy + bottom + 1;
        letters[' '].Advance = Math.Max(letters[' '].Advance, capHeight * 13 / 20);    // в игре пробел такой узкий, что «У друга» слипается
    }

    static bool IsNeeded(int code) { return (code >= 32 && code < 127) || (code >= 0xA0 && code <= 0xFF) || (code >= 0x401 && code <= 0x451) || (code >= 0x2010 && code <= 0x2026) || code == 0x2116; }

    int Alpha(Letter b, int x, int y) { return x < 0 || y < 0 || x >= b.W || y >= b.H ? 0 : (int)((uint)pages[b.Page].Dots[(b.Y + y) * pages[b.Page].Width + b.X + x] >> 24); }

    // --- Обводка: линия идёт там, где плотность точек переходит через Edge. Буква всегда справа от линии ---
    List<List<PointF>> Outline(Letter b)
    {
        Dictionary<int, int> next = new Dictionary<int, int>();        // сторона клетки -> следующая сторона
        Dictionary<int, PointF> at = new Dictionary<int, PointF>();
        int row = b.W + 2;
        for (int y = -1; y < b.H; y++)
            for (int x = -1; x < b.W; x++)
            {
                int[] v = { Alpha(b, x, y), Alpha(b, x + 1, y), Alpha(b, x + 1, y + 1), Alpha(b, x, y + 1) };   // углы по часовой стрелке
                int cell = ((y + 1) * row + x + 1) * 2;
                int[] side = { cell, cell + 3, cell + row * 2, cell + 1 };   // верх, право, низ, лево
                for (int i = 0; i < 4; i++)
                {
                    int a = v[i], c = v[(i + 1) & 3];
                    if (a <= Edge || c > Edge) continue;                    // отсюда линия начинается: был внутри, стал снаружи
                    int j = i;
                    do j = (j + 3) & 3; while (v[j] > Edge);                 // назад по внутренним углам до входа
                    next[side[i]] = side[j];
                    float k = (a - Edge - 0.5f) / (a - c);
                    float px = x + 0.5f, py = y + 0.5f;
                    at[side[i]] = i == 0 ? new PointF(px + k, py) : i == 1 ? new PointF(px + 1, py + k) : i == 2 ? new PointF(px + 1 - k, py + 1) : new PointF(px, py + 1 - k);
                }
            }
        List<List<PointF>> result = new List<List<PointF>>();
        while (next.Count > 0)
        {
            int first = 0;
            foreach (int k in next.Keys) { first = k; break; }
            List<PointF> line = new List<PointF>();
            for (int s = first, n; next.TryGetValue(s, out n); s = n) { line.Add(at[s]); next.Remove(s); }
            if (line.Count > 2) result.Add(line);
        }
        return result;
    }

    // --- Файл TTF ---
    // extra - шрифт, из которого взять буквы, которых здесь нет (кавычки, тире)
    public byte[] ToTrueType(string family, GameFont extra)
    {
        SortedDictionary<int, KeyValuePair<GameFont, Letter>> all = new SortedDictionary<int, KeyValuePair<GameFont, Letter>>();
        foreach (GameFont f in new[] { extra, this }) if (f != null) foreach (KeyValuePair<int, Letter> l in f.letters) all[l.Key] = new KeyValuePair<GameFont, Letter>(f, l.Value);

        Table glyphs = new Table(), places = new Table(), widths = new Table();
        int maxPoints = 0, maxContours = 0, maxWidth = 0, em = (int)(capHeight * Unit / CapShare), up = em, down = em * 3 / 10;
        List<int> codes = new List<int>();
        places.U32(0); widths.U16(em / 2).U16(0);    // буква 0 - «нет такой буквы», пустая
        places.U32(0);
        foreach (KeyValuePair<int, KeyValuePair<GameFont, Letter>> l in all)
        {
            GameFont f = l.Value.Key;
            double unit = Unit * (double)capHeight / f.capHeight;
            List<List<PointF>> lines = f.Outline(l.Value.Value);
            int left = AddGlyph(glyphs, lines, l.Value.Value, f.baseLine, unit, ref maxPoints, ref maxContours);
            int width = Math.Max(0, (int)Math.Round(l.Value.Value.Advance * unit));
            maxWidth = Math.Max(maxWidth, width);
            widths.U16(width).U16(left);
            places.U32(glyphs.Length);
            codes.Add(l.Key);
        }
        int count = codes.Count + 1;

        SortedDictionary<string, Table> tables = new SortedDictionary<string, Table>(StringComparer.Ordinal);
        tables["glyf"] = glyphs; tables["loca"] = places; tables["hmtx"] = widths;
        tables["cmap"] = CodeTable(codes);
        tables["head"] = new Table().U32(0x10000).U32(0x10000).U32(0).U32(0x5F0F3CF5).U16(3).U16(em).U32(0).U32(0).U32(0).U32(0).U16(-em / 2).U16(-down).U16(em * 2).U16(up).U16(0).U16(8).U16(2).U16(1).U16(0);
        tables["hhea"] = new Table().U32(0x10000).U16(up).U16(-down).U16(0).U16(maxWidth).U16(0).U16(0).U16(maxWidth).U16(1).U16(0).U16(0).U32(0).U32(0).U16(0).U16(count);
        tables["maxp"] = new Table().U32(0x10000).U16(count).U16(maxPoints).U16(maxContours).U16(0).U16(0).U16(2).U16(0).U16(0).U16(0).U16(0).U16(0).U16(0).U16(0).U16(0);
        tables["post"] = new Table().U32(0x30000).U32(0).U16(-em / 10).U16(em / 20).U32(0).U32(0).U32(0).U32(0).U32(0);
        tables["name"] = NameTable(family);
        // Третье число - разрешение вставлять шрифт в страницу: 0, иначе движок его не возьмёт
        Table os = new Table().U16(3).U16(em / 2).U16(400).U16(5).U16(0).U16(em / 2).U16(em / 2).U16(0).U16(0).U16(em / 2).U16(em / 2).U16(0).U16(em / 2).U16(em / 20).U16(em / 4).U16(0);
        for (int i = 0; i < 10; i++) os.U8(0);
        tables["OS/2"] = os.U32(0x203).U32(0).U32(0).U32(0).U32(0x49534143).U16(0x40).U16(codes[0]).U16(codes[codes.Count - 1]).U16(up).U16(-down).U16(0).U16(up).U16(down).U32(5).U32(0).U16(em / 2).U16(capHeight * Unit).U16(0).U16(32).U16(1);
        return Join(tables);
    }

    // Все точки обводки, кроме первой, управляющие: линия между ними выходит плавной, как от кисти
    static int AddGlyph(Table t, List<List<PointF>> lines, Letter b, int baseLine, double unit, ref int maxPoints, ref int maxContours)
    {
        if (lines.Count == 0) return 0;
        List<Point> points = new List<Point>();
        List<int> ends = new List<int>(), starts = new List<int>();
        foreach (List<PointF> line in lines)
        {
            starts.Add(points.Count);
            PointF a = line[0], z = line[line.Count - 1];
            points.Add(Place(new PointF((a.X + z.X) / 2, (a.Y + z.Y) / 2), b, baseLine, unit));
            foreach (PointF p in line) points.Add(Place(p, b, baseLine, unit));
            ends.Add(points.Count - 1);
        }
        int left = int.MaxValue, right = int.MinValue, low = int.MaxValue, high = int.MinValue;
        foreach (Point p in points) { left = Math.Min(left, p.X); right = Math.Max(right, p.X); low = Math.Min(low, p.Y); high = Math.Max(high, p.Y); }
        t.U16(lines.Count).U16(left).U16(low).U16(right).U16(high);
        foreach (int e in ends) t.U16(e);
        t.U16(0);
        for (int i = 0; i < points.Count; i++) t.U8(starts.Contains(i) ? 1 : 0);
        for (int i = 0; i < points.Count; i++) t.U16(points[i].X - (i == 0 ? 0 : points[i - 1].X));
        for (int i = 0; i < points.Count; i++) t.U16(points[i].Y - (i == 0 ? 0 : points[i - 1].Y));
        while (t.Length % 4 != 0) t.U8(0);
        maxPoints = Math.Max(maxPoints, points.Count);
        maxContours = Math.Max(maxContours, lines.Count);
        return left;
    }

    static Point Place(PointF p, Letter b, int baseLine, double unit) { return new Point((int)Math.Round((b.Dx + p.X) * unit), (int)Math.Round((baseLine - b.Dy - p.Y) * unit)); }

    // Код буквы -> номер рисунка, вид 4: отрезками подряд идущих кодов
    static Table CodeTable(List<int> codes)
    {
        List<int[]> runs = new List<int[]>();   // первый код, последний, номер первого рисунка
        for (int i = 0; i < codes.Count; i++)
            if (i > 0 && codes[i] == codes[i - 1] + 1) runs[runs.Count - 1][1]++;
            else runs.Add(new[] { codes[i], codes[i], i + 1 });
        runs.Add(new[] { 0xFFFF, 0xFFFF, 0 });
        int n = runs.Count, power = 1, log = 0;
        while (power * 2 <= n) { power *= 2; log++; }
        Table t = new Table().U16(0).U16(1).U16(3).U16(1).U32(12);
        t.U16(4).U16(16 + n * 8).U16(0).U16(n * 2).U16(power * 2).U16(log).U16((n - power) * 2);
        foreach (int[] r in runs) t.U16(r[1]);
        t.U16(0);
        foreach (int[] r in runs) t.U16(r[0]);
        foreach (int[] r in runs) t.U16(r[0] == 0xFFFF ? 1 : r[2] - r[0]);
        foreach (int[] r in runs) t.U16(0);
        return t;
    }

    static Table NameTable(string family)
    {
        string[] values = { family, "Regular", family + " 1", family, "Version 1.0", family };
        Table t = new Table().U16(0).U16(values.Length).U16(6 + values.Length * 12);
        int at = 0;
        for (int i = 0; i < values.Length; i++) { t.U16(3).U16(1).U16(0x409).U16(i + 1).U16(values[i].Length * 2).U16(at); at += values[i].Length * 2; }
        foreach (string v in values) foreach (char c in v) t.U16(c);
        return t;
    }

    static byte[] Join(SortedDictionary<string, Table> tables)
    {
        int n = tables.Count, power = 1, log = 0, at = 12 + n * 16, head = 0;
        while (power * 2 <= n) { power *= 2; log++; }
        Table file = new Table().U32(0x10000).U16(n).U16(power * 16).U16(log).U16((n - power) * 16);
        foreach (KeyValuePair<string, Table> t in tables)
        {
            if (t.Key == "head") head = at;
            byte[] body = t.Value.Fill(4).Bytes;
            foreach (char c in t.Key) file.U8(c);
            file.U32(Sum(body)).U32(at).U32(t.Value.RealLength);
            at += body.Length;
        }
        foreach (Table t in tables.Values) foreach (byte b in t.Bytes) file.U8(b);
        byte[] result = file.Bytes, sum = new Table().U32(unchecked(0xB1B0AFBA - Sum(result))).Bytes;
        sum.CopyTo(result, head + 8);
        return result;
    }

    static long Sum(byte[] d)
    {
        uint s = 0;
        for (int i = 0; i + 4 <= d.Length; i += 4) s = unchecked(s + ((uint)d[i] << 24 | (uint)d[i + 1] << 16 | (uint)d[i + 2] << 8 | d[i + 3]));
        return s;
    }

    // Числа в TTF пишутся старшим байтом вперёд
    class Table
    {
        readonly MemoryStream s = new MemoryStream();
        public int RealLength;    // без добитых нулей
        public int Length { get { return (int)s.Length; } }
        public byte[] Bytes { get { return s.ToArray(); } }
        public Table U8(int v) { s.WriteByte((byte)v); RealLength = Length; return this; }
        public Table U16(int v) { U8(v >> 8); return U8(v); }
        public Table U32(long v) { U16((int)(v >> 16)); return U16((int)v); }
        public Table Fill(int step) { while (s.Length % step != 0) s.WriteByte(0); return this; }
    }
}
