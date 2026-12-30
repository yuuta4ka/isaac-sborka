// Картинки и шрифт спокойной темы: бумага, кнопка, стена с каракулями. Всё из меню самой игры, достаётся при запуске в папку страницы.
// Пока их нет (или игра не найдена), тема рисует простые листы: см. начало tema-pokoj.css.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;

// Картинка как список точек ARGB
class Pixels
{
    public readonly int Width, Height;
    public readonly int[] Dots;

    public Pixels(int width, int height) { Width = width; Height = height; Dots = new int[width * height]; }

    public static Pixels FromPng(byte[] png)
    {
        using (Bitmap b = new Bitmap(new MemoryStream(png)))
        {
            Pixels p = new Pixels(b.Width, b.Height);
            BitmapData d = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            Marshal.Copy(d.Scan0, p.Dots, 0, p.Dots.Length);
            b.UnlockBits(d);
            return p;
        }
    }

    public int this[int x, int y] { get { return Dots[y * Width + x]; } set { Dots[y * Width + x] = value; } }
    public static bool IsSolid(int dot) { return (uint)dot >> 24 == 255; }

    public Pixels Crop(int x, int y, int width, int height)
    {
        Pixels p = new Pixels(width, height);
        for (int j = 0; j < height; j++) Array.Copy(Dots, (y + j) * Width + x, p.Dots, j * width, width);
        return p;
    }

    // Без пустых краёв
    public Pixels Trim()
    {
        int left = Width, right = -1, top = Height, bottom = -1;
        for (int y = 0; y < Height; y++) for (int x = 0; x < Width; x++) if ((uint)this[x, y] >> 24 != 0) { left = Math.Min(left, x); right = Math.Max(right, x); top = Math.Min(top, y); bottom = Math.Max(bottom, y); }
        return Crop(left, top, right - left + 1, bottom - top + 1);
    }

    public int CommonColor()
    {
        Dictionary<int, int> count = new Dictionary<int, int>();
        int best = 0, most = 0;
        foreach (int dot in Dots)
        {
            if (!IsSolid(dot)) continue;
            int n;
            count.TryGetValue(dot, out n);
            count[dot] = ++n;
            if (n > most) { most = n; best = dot; }
        }
        return best;
    }

    // Вдвое крупнее, точки остаются ровными
    public void SaveDoubled(string file)
    {
        Pixels big = new Pixels(Width * 2, Height * 2);
        for (int y = 0; y < big.Height; y++) for (int x = 0; x < big.Width; x++) big[x, y] = this[x / 2, y / 2];
        using (Bitmap b = new Bitmap(big.Width, big.Height, PixelFormat.Format32bppArgb))
        {
            BitmapData d = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
            Marshal.Copy(big.Dots, 0, d.Scan0, big.Dots.Length);
            b.UnlockBits(d);
            b.Save(file, ImageFormat.Png);
        }
    }
}

static class CalmPictures
{
    const string Paper = "gfx/ui/pausescreen.png", Pin = "gfx/ui/completion_widget.png", Wall = "gfx/ui/main menu/titlemenu.png", Wall2 = "gfx/ui/main menu/emptyscreen.png",
        BoldFont = "font/teammeatfont20bold.fnt", ThinFont = "font/teammeatex/teammeatex16.fnt";
    const int Edge = 14, Blend = 30;    // ширина рваного края листа; на каком отрезке он подгоняется к углу
    static Pixels sheet;

    // Кладёт в папку knopka.png, stena.png, igra.ttf и igra-zhirnyj.ttf. false - чего-то в игре не нашлось.
    public static bool Extract(string gameFolder, string folder)
    {
        Dictionary<string, byte[]> files = GameArchive.ReadAll(gameFolder, new[] { Paper, Pin, Wall, Wall2, BoldFont, ThinFont });
        if (files.Count < 6) return false;
        PinHead(Pixels.FromPng(files[Pin])).SaveDoubled(Path.Combine(folder, "knopka.png"));
        DarkWall(Pixels.FromPng(files[Wall]), Pixels.FromPng(files[Wall2])).SaveDoubled(Path.Combine(folder, "stena.png"));
        GameFont bold = Font(gameFolder, BoldFont, files[BoldFont]), thin = Font(gameFolder, ThinFont, files[ThinFont]);
        if (bold == null || thin == null) return false;
        File.WriteAllBytes(Path.Combine(folder, "igra.ttf"), thin.ToTrueType("Igra", null));
        File.WriteAllBytes(Path.Combine(folder, "igra-zhirnyj.ttf"), bold.ToTrueType("Igra Zhirnyj", thin));
        sheet = CleanSheet(Pixels.FromPng(files[Paper]));
        return true;
    }

    static GameFont Font(string gameFolder, string name, byte[] fnt)
    {
        string[] pages = Array.ConvertAll<string, string>(GameFont.PageNames(fnt), delegate(string p) { return name.Substring(0, name.LastIndexOf('/') + 1) + p; });
        Dictionary<string, byte[]> files = GameArchive.ReadAll(gameFolder, pages);
        return files.Count < pages.Length ? null : new GameFont(fnt, Array.ConvertAll<string, Pixels>(pages, delegate(string p) { return Pixels.FromPng(files[p]); }));
    }

    // Лист из меню паузы без надписей
    static Pixels CleanSheet(Pixels picture)
    {
        Pixels p = picture.Crop(0, 0, 232, 204).Trim();   // ниже на картинке лежит полоска с надписью «MENU!»
        int paper = p.CommonColor();
        // Всё тёмное, что не связано с краем листа, это буквы и рисунки
        bool[] border = new bool[p.Dots.Length];
        Stack<Point> todo = new Stack<Point>();
        for (int x = 0; x < p.Width; x++) { todo.Push(new Point(x, 0)); todo.Push(new Point(x, p.Height - 1)); }
        for (int y = 0; y < p.Height; y++) { todo.Push(new Point(0, y)); todo.Push(new Point(p.Width - 1, y)); }
        while (todo.Count > 0)
        {
            Point t = todo.Pop();
            if (t.X < 0 || t.Y < 0 || t.X >= p.Width || t.Y >= p.Height || border[t.Y * p.Width + t.X] || p[t.X, t.Y] == paper) continue;
            border[t.Y * p.Width + t.X] = true;
            todo.Push(new Point(t.X + 1, t.Y)); todo.Push(new Point(t.X - 1, t.Y)); todo.Push(new Point(t.X, t.Y + 1)); todo.Push(new Point(t.X, t.Y - 1));
        }
        for (int i = 0; i < p.Dots.Length; i++) if (!border[i]) p.Dots[i] = paper;
        return p;
    }

    // --- Лист любого размера ---
    // Середина закрашена бумагой, углы взяты как есть. Рваная сторона идёт от одного угла, если длинная - повторяется отражением,
    // а у другого угла плавно сдвигается к его краю: стыков не видно. Размер в точках рисунка, на экране он вдвое больше.
    public static string MakeSheet(string folder, int width, int height)
    {
        if (sheet == null) return "";
        width = Math.Max(4 * Edge, Math.Min(2000, width));
        height = Math.Max(4 * Edge, Math.Min(2000, height));
        string name = "list-" + width + "x" + height + ".png", file = Path.Combine(folder, name);
        if (File.Exists(file)) return name;
        Pixels p = new Pixels(width, height);
        int paper = sheet.CommonColor();
        for (int i = 0; i < p.Dots.Length; i++) p.Dots[i] = paper;
        for (int side = 0; side < 4; side++)
        {
            bool across = side < 2;     // верх и низ; потом левая и правая стороны
            int length = across ? width : height, whole = across ? sheet.Width : sheet.Height, middle = whole - 2 * Edge, last = length - Edge;
            int difference = Depth(side, whole - Edge) - Depth(side, From(last - 1, middle));
            for (int at = 0; at < length; at++)
            {
                int from = at < last ? From(at, middle) : at - length + whole;
                int shift = at < last ? difference * Math.Max(0, at - (last - Blend)) / Blend : 0;
                for (int d = 0; d < Edge; d++)
                {
                    int dot = d - shift >= Edge ? paper : d < shift ? 0 : Dot(sheet, side, from, d - shift);
                    if (across || (at >= Edge && at < last)) SetDot(p, side, at, d, dot);
                }
            }
        }
        p.SaveDoubled(file);
        return name;
    }

    static int From(int at, int middle)
    {
        if (at < Edge) return at;
        int n = (at - Edge) % (2 * middle);
        return Edge + (n < middle ? n : 2 * middle - 1 - n);
    }

    // Точка у стороны: at - вдоль неё, d - вглубь листа
    static int Dot(Pixels p, int side, int at, int d) { return side == 0 ? p[at, d] : side == 1 ? p[at, p.Height - 1 - d] : side == 2 ? p[d, at] : p[p.Width - 1 - d, at]; }
    static void SetDot(Pixels p, int side, int at, int d, int dot)
    {
        if (side == 0) p[at, d] = dot;
        else if (side == 1) p[at, p.Height - 1 - d] = dot;
        else if (side == 2) p[d, at] = dot;
        else p[p.Width - 1 - d, at] = dot;
    }

    // На какой глубине начинается сам лист (тень вокруг него полупрозрачная)
    static int Depth(int side, int at)
    {
        for (int d = 0; d < Edge; d++) if (Pixels.IsSolid(Dot(sheet, side, at, d))) return d;
        return Edge;
    }

    // Шляпка кнопки, которой приколот листок с отметками
    static Pixels PinHead(Pixels picture)
    {
        Pixels p = picture.Crop(44, 2, 16, 16);
        for (int i = 0; i < p.Dots.Length; i++)
        {
            Color c = Color.FromArgb(p.Dots[i]);
            if (c.G > 165) p.Dots[i] = 0;   // сам листок
        }
        return p.Trim();
    }

    // Две стены меню одна под другой, перекрашенные в тёмное. Лист, нарисованный на первой, закрашен.
    static Pixels DarkWall(Pixels first, Pixels second)
    {
        Pixels wall = new Pixels(second.Width, second.Height * 2);
        int[] walls = { first[4, 4], second[240, 100] };
        for (int y = 0; y < wall.Height; y++)
            for (int x = 0; x < wall.Width; x++)
            {
                int n = y / second.Height;
                bool sheet = n == 0 && x >= 140 && x < 342 && y >= 36 && y < 252;
                Color c = Color.FromArgb(n == 0 ? first[x, y] : second[x, y - second.Height]);
                double line = sheet ? 0 : Math.Min(1, 1.9 * Math.Abs(1 - Bright(c) / Bright(Color.FromArgb(walls[n]))));   // насколько точка отличается от чистой стены
                wall[x, y] = Color.FromArgb((int)(46 + 46 * line), (int)(37 + 39 * line), (int)(38 + 36 * line)).ToArgb();
            }
        return wall;
    }

    static double Bright(Color c) { return c.R + c.G + c.B; }
}
