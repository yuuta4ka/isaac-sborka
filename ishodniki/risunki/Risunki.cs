// Рисует картинки для окна лаунчера. Всё нарисовано кодом, чужих картинок и картинок игры здесь нет.
// Запускает sobrat.ps1: Risunki.exe <папка>. Кадры анимаций ложатся как имя_00.png, в GIF их собирает ffmpeg.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;

static partial class Risunki
{
    static string dir;
    // Картинки с надписями рисуются дважды: Risunki.exe <папка> и Risunki.exe <папка> en. К английским именам добавляется -en (список в sobrat.ps1).
    static bool english;
    static string L(string ru, string en) { return english ? en : ru; }
    static readonly Color Skin = C(0xF2C6B0), Shade = C(0xD79A86), Tear = C(0x6EC6FF), TearLight = C(0xD8F2FF);

    static Color C(int rgb) { return Color.FromArgb(255, (rgb >> 16) & 255, (rgb >> 8) & 255, rgb & 255); }
    static Bitmap New(int w, int h) { return new Bitmap(w, h, PixelFormat.Format32bppArgb); }
    static Graphics G(Bitmap b) { Graphics g = Graphics.FromImage(b); g.SmoothingMode = SmoothingMode.None; g.PixelOffsetMode = PixelOffsetMode.Half; return g; }
    static void El(Graphics g, Color c, float x, float y, float w, float h) { using (Brush b = new SolidBrush(c)) g.FillEllipse(b, x, y, w, h); }
    static void Re(Graphics g, Color c, float x, float y, float w, float h) { using (Brush b = new SolidBrush(c)) g.FillRectangle(b, x, y, w, h); }
    static Bitmap Big(Bitmap s, int k)
    {
        Bitmap b = New(s.Width * k, s.Height * k);
        using (Graphics g = Graphics.FromImage(b)) { g.InterpolationMode = InterpolationMode.NearestNeighbor; g.PixelOffsetMode = PixelOffsetMode.Half; g.DrawImage(s, 0, 0, b.Width, b.Height); }
        return b;
    }
    static void Save(Bitmap b, string name) { b.Save(Path.Combine(dir, (english ? System.Text.RegularExpressions.Regex.Replace(name, @"(_\d\d)?$", "-en$1", System.Text.RegularExpressions.RegexOptions.RightToLeft) : name) + ".png"), ImageFormat.Png); b.Dispose(); }
    static void Frame(Bitmap b, string name, int i) { Save(b, name + "_" + i.ToString("00")); }
    static Color Hue(double h)
    {
        h = (h % 1 + 1) % 1 * 6; int i = (int)h; int f = (int)((h - i) * 255);
        switch (i) { case 0: return Color.FromArgb(255, f, 0); case 1: return Color.FromArgb(255 - f, 255, 0); case 2: return Color.FromArgb(0, 255, f); case 3: return Color.FromArgb(0, 255 - f, 255); case 4: return Color.FromArgb(f, 0, 255); default: return Color.FromArgb(255, 0, 255 - f); }
    }

    // Плачущая голова, 34x34. t = 0..7: где сейчас слёзы.
    static Bitmap Head(int t)
    {
        Bitmap b = New(34, 34);
        using (Graphics g = G(b))
        {
            El(g, Color.Black, 1, 1, 32, 28); El(g, Skin, 2, 2, 30, 26);
            using (GraphicsPath p = new GraphicsPath()) { p.AddEllipse(2, 2, 30, 26); g.SetClip(p); El(g, Shade, 2, 21, 30, 12); El(g, Skin, 1, 0, 32, 26); g.ResetClip(); }
            El(g, C(0xFFE6DA), 7, 4, 7, 4);
            foreach (int x in new[] { 6, 19 }) { El(g, Color.Black, x, 10, 9, 10); El(g, Color.White, x + 2, 12, 3, 3); Re(g, Color.White, x + 5, 16, 1, 1); }
            Re(g, C(0x5A1E1E), 14, 23, 6, 1); Re(g, C(0x5A1E1E), 13, 24, 1, 1); Re(g, C(0x5A1E1E), 20, 24, 1, 1);
            foreach (int x in new[] { 8, 23 })
            {
                Re(g, Tear, x, 19, 3, 7); Re(g, TearLight, x + 1, 19, 1, 7);
                int y = 25 + t;
                El(g, C(0x2A6FA8), x - 1, y, 5, 6); El(g, Tear, x, y + 1, 3, 4); Re(g, Color.White, x + 1, y + 1, 1, 1);
            }
        }
        return b;
    }

    static Bitmap Heart(bool big)
    {
        string[] a = { ".KK...KK.", "KRRK.KRRK", "KRWRKRRRK", "KRRRRRRRK", ".KRRRRRK.", "..KRRRK..", "...KRK...", "....K...." };
        Bitmap s = Sprite(a, 9, 8), b = New(22, 20);
        using (Graphics g = Graphics.FromImage(b)) { g.InterpolationMode = InterpolationMode.NearestNeighbor; g.PixelOffsetMode = PixelOffsetMode.Half; if (big) g.DrawImage(s, 0, 1, 22, 19); else g.DrawImage(s, 2, 2, 18, 16); }
        s.Dispose(); return b;
    }

    static Bitmap Sprite(string[] rows, int w, int h)
    {
        Bitmap b = New(w, h);
        for (int y = 0; y < rows.Length; y++) for (int x = 0; x < rows[y].Length; x++)
            {
                Color c;
                switch (rows[y][x]) { case 'K': c = Color.Black; break; case 'R': c = C(0xE01828); break; case 'W': c = Color.White; break; case 'Y': c = C(0xFFD21C); break; case 'O': c = C(0xB87800); break; case 'G': c = C(0x4A4A58); break; case 'g': c = C(0x8C8CA0); break; case 'F': c = C(0xFF8A00); break; default: continue; }
                b.SetPixel(x, y, c);
            }
        return b;
    }

    static void Fire()
    {
        const int W = 100, H = 20, N = 16, M = 6; Random r = new Random(7);
        List<double[,]> sim = new List<double[,]>(); double[,] a = new double[W, H + 1];
        for (int step = 0; step < 40 + N + M; step++)
        {
            for (int x = 0; x < W; x++) if (r.Next(3) == 0) a[x, H] = r.NextDouble() < 0.62 ? 1 : 0.15;
            double[,] n = new double[W, H + 1];
            for (int x = 0; x < W; x++) { n[x, H] = a[x, H]; for (int y = 0; y < H; y++) n[x, y] = Math.Max(0, (a[(x + W - 1) % W, y + 1] + a[x, y + 1] * 2 + a[(x + 1) % W, y + 1]) / 4 - 0.022 - r.NextDouble() * 0.03); }
            a = n; if (step >= 40) sim.Add(a);
        }
        for (int i = 0; i < N; i++)
        {
            Bitmap b = New(W, H);
            for (int x = 0; x < W; x++) for (int y = 0; y < H; y++)
                {
                    double v = sim[i][x, y]; if (i < M) { double k = i / (double)M; v = sim[N + i][x, y] * (1 - k) + v * k; }
                    if (v < 0.09) continue;
                    b.SetPixel(x, y, v < 0.2 ? C(0x7A0A00) : v < 0.32 ? C(0xC81E00) : v < 0.46 ? C(0xFF5A00) : v < 0.62 ? C(0xFFA000) : v < 0.78 ? C(0xFFE040) : C(0xFFFFC0));
                }
            Frame(Big(b, 2), "ogon", i); b.Dispose();
        }
    }

    static void Text(Graphics g, string s, string font, float px, FontStyle st, Color c, RectangleF r)
    {
        g.TextRenderingHint = TextRenderingHint.SingleBitPerPixelGridFit;
        using (Font f = new Font(font, px, st, GraphicsUnit.Pixel)) using (Brush b = new SolidBrush(c)) using (StringFormat sf = new StringFormat(StringFormatFlags.NoWrap)) { sf.Alignment = StringAlignment.Center; sf.LineAlignment = StringAlignment.Center; g.DrawString(s, f, b, r, sf); }
    }
    static Bitmap Knopka(string a, string b2, Color c1, Color c2, Color t1, Color t2)
    {
        Bitmap b = New(88, 31);
        using (Graphics g = G(b))
        {
            using (Brush br = new LinearGradientBrush(new Rectangle(0, 0, 88, 31), c1, c2, 0f)) g.FillRectangle(br, 0, 0, 88, 31);
            Re(g, Color.White, 0, 0, 88, 1); Re(g, Color.White, 0, 0, 1, 31); Re(g, Color.Black, 0, 30, 88, 1); Re(g, Color.Black, 87, 0, 1, 31);
            Text(g, a, "Tahoma", 10, FontStyle.Regular, t1, new RectangleF(1, 2, 86, 13)); Text(g, b2, "Tahoma", 13, FontStyle.Bold, t2, new RectangleF(1, 13, 86, 16));
        }
        return b;
    }

    static void Logo()
    {
        Bitmap b = New(560, 92);
        using (Graphics g = Graphics.FromImage(b))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath p = new GraphicsPath())
            {
                using (StringFormat sf = new StringFormat(StringFormatFlags.NoWrap)) p.AddString(L("СБОРКА АЙЗЕКА", "ISAAC LAUNCHER"), new FontFamily("Impact"), 0, 72, new PointF(0, 0), sf);
                RectangleF r = p.GetBounds();
                // Волна, как в WordArt: точки контура сдвигаются по синусу.
                PointF[] pts = p.PathPoints; byte[] ty = p.PathTypes;
                for (int i = 0; i < pts.Length; i++) { float x = (pts[i].X - r.X) / r.Width, y = (pts[i].Y - r.Y) / r.Height; pts[i] = new PointF(14 + x * 526, 14 + y * 52 + (float)Math.Sin(x * Math.PI * 2) * 7); }
                using (GraphicsPath w = new GraphicsPath(pts, ty))
                {
                    for (int d = 8; d > 0; d--) using (Matrix m = new Matrix()) { m.Translate(d, d); using (GraphicsPath q = (GraphicsPath)w.Clone()) { q.Transform(m); using (Brush br = new SolidBrush(d == 8 ? Color.Black : C(0x5A0A6E))) g.FillPath(br, q); } }
                    using (Pen pen = new Pen(Color.Black, 5)) { pen.LineJoin = LineJoin.Round; g.DrawPath(pen, w); }
                    using (LinearGradientBrush br = new LinearGradientBrush(new Rectangle(0, 5, 560, 72), Color.Yellow, Color.Red, 90f))
                    {
                        ColorBlend cb = new ColorBlend(); cb.Colors = new[] { C(0xFFFFFF), C(0xFFF000), C(0xFF7800), C(0xE00000), C(0xFFB000) }; cb.Positions = new[] { 0f, 0.25f, 0.55f, 0.8f, 1f }; br.InterpolationColors = cb;
                        g.FillPath(br, w);
                    }
                    using (Pen pen = new Pen(C(0xFFFFB0), 1)) g.DrawPath(pen, w);
                }
            }
        }
        Save(b, "logo");
    }

    static void Main(string[] args)
    {
        dir = args[0]; Directory.CreateDirectory(dir); english = args.Length > 1 && args[1] == "en";

        for (int i = 0; i < 8; i++) using (Bitmap h = Head(i)) Frame(Big(h, 3), "ajzek", i);
        Fire(); Logo(); Dop();

        // Звёздный фон, плитка 160x160, три кадра мерцания
        for (int f = 0; f < 3; f++)
        {
            Bitmap b = New(160, 160); Random r = new Random(11);
            using (Graphics g = G(b))
            {
                g.Clear(C(0x05052A));
                for (int i = 0; i < 70; i++) { int x = r.Next(160), y = r.Next(160), k = r.Next(5); Color c = k == 0 ? C(0xFFFFFF) : k == 1 ? C(0x8080FF) : k == 2 ? C(0xFFFF90) : C(0x5050A0); if (i % 3 == f && k < 3) c = C(0x303070); b.SetPixel(x, y, c); }
                for (int i = 0; i < 4; i++) { int x = 12 + r.Next(134), y = 12 + r.Next(134), l = (i + f) % 3 + 1; Re(g, C(0xC8C8FF), x - l, y, l * 2 + 1, 1); Re(g, C(0xC8C8FF), x, y - l, 1, l * 2 + 1); b.SetPixel(x, y, Color.White); }
            }
            Frame(b, "fon", f);
        }
        // Радужная полоска
        for (int f = 0; f < 10; f++) { Bitmap b = New(200, 5); for (int x = 0; x < 200; x++) for (int y = 0; y < 5; y++) b.SetPixel(x, y, Hue(x / 200.0 - f / 10.0)); Frame(b, "raduga", f); }
        // Лента «идёт стройка»
        for (int f = 0; f < 8; f++) { Bitmap b = New(32, 16); for (int x = 0; x < 32; x++) for (int y = 0; y < 16; y++) b.SetPixel(x, y, ((x + y - f * 4 + 64) % 32) < 16 ? C(0xFFD800) : C(0x101010)); Frame(b, "strojka", f); }
        // NEW!
        for (int f = 0; f < 2; f++)
        {
            Bitmap b = New(44, 26);
            using (Graphics g = G(b))
            {
                PointF[] p = new PointF[28]; for (int i = 0; i < 28; i++) { double a = i * Math.PI / 14, k = i % 2 == 0 ? 1 : 0.76; p[i] = new PointF((float)(22 + Math.Cos(a) * 21 * k), (float)(13 + Math.Sin(a) * 12.5 * k)); }
                using (Brush br = new SolidBrush(f == 0 ? C(0xFFEE00) : C(0xFF1010))) g.FillPolygon(br, p);
                Text(g, "NEW!", "Tahoma", 11, FontStyle.Bold, f == 0 ? C(0xE00000) : Color.White, new RectangleF(0, 0, 45, 27));
            }
            Frame(b, "new", f);
        }
        // Гирлянда, плитка 120x26
        Color[] lamp = { C(0xFF2020), C(0xFFE000), C(0x20E040), C(0x30A0FF) };
        for (int f = 0; f < 4; f++)
        {
            Bitmap b = New(120, 26);
            using (Graphics g = G(b))
            {
                for (int x = 0; x < 120; x++) { int y = 3 + (int)Math.Round(5 * Math.Sin(x % 60 * Math.PI / 60)); Re(g, C(0x0A6A1E), x, y, 1, 2); }
                for (int i = 0; i < 8; i++)
                {
                    int x = 7 + i * 15, y = 5 + (int)Math.Round(5 * Math.Sin(x % 60 * Math.PI / 60)); bool on = (i + f) % 4 < 2; Color c = lamp[i % 4];
                    if (on) El(g, Color.FromArgb(255, (c.R + 255) / 3, (c.G + 255) / 3, (c.B + 255) / 3), x - 5, y, 11, 14);
                    Re(g, C(0x303030), x - 1, y, 3, 3); El(g, on ? c : Color.FromArgb(255, c.R / 3, c.G / 3, c.B / 3), x - 3, y + 2, 7, 10); if (on) Re(g, Color.White, x - 1, y + 4, 2, 2);
                }
            }
            Frame(b, "girlyanda", f);
        }
        // Монетка крутится
        float[] wd = { 16, 13, 8, 3, 8, 13 };
        for (int f = 0; f < 6; f++) { Bitmap b = New(20, 20); using (Graphics g = G(b)) { float w = wd[f]; El(g, Color.Black, 10 - w / 2 - 1, 1, w + 2, 18); El(g, C(0xFFD21C), 10 - w / 2, 2, w, 16); if (w > 7) { Re(g, C(0xB87800), 9, 6, 2, 8); Re(g, Color.White, 10 - w / 4, 5, 1, 4); } } Frame(b, "moneta", f); }
        for (int f = 0; f < 2; f++) Frame(Heart(f == 1), "serdce", f);
        Save(Big(Sprite(new[] { ".......F..", "......KY..", ".....K....", "..KKKK....", ".KGGGGK...", "KGggGGGK..", "KGgGGGGK..", "KGGGGGGK..", ".KGGGGK...", "..KKKK...." }, 10, 10), 2), "bomba");
        Save(Big(Sprite(new[] { "..KKKK....", ".KYYYYK...", ".KYKKYK...", ".KYYYYK...", "..KYYK....", "..KYOK....", "..KYYYK...", "..KYOK....", "..KYYYK...", "..KKKK...." }, 10, 10), 2), "klyuch");

        Save(Knopka(L("Лучше всего в", "Best viewed in"), "IE 6.0", C(0x0A3A9A), C(0x4A9AF0), Color.White, C(0xFFE040)), "k-ie");
        Save(Knopka(L("Разрешение", "Resolution"), "800 x 600", C(0x202020), C(0x707070), C(0x80FF80), Color.White), "k-800");
        Save(Knopka(L("Сделано в", "Made with"), L("БЛОКНОТЕ", "NOTEPAD"), C(0xFFFFFF), C(0xC0E0FF), Color.Black, C(0x0000C0)), "k-bloknot");
        Save(Knopka(L("Модем 56k", "56k modem"), L("ТЯНЕТ!", "READY!"), C(0x006000), C(0x00B000), Color.White, C(0xFFFF60)), "k-modem");
        for (int f = 0; f < 2; f++) Frame(Knopka("The Binding of", "ISAAC", f == 0 ? C(0x3A0000) : C(0x900000), f == 0 ? C(0x900000) : C(0x3A0000), C(0xF2C6B0), f == 0 ? Color.White : C(0xFFE040)), "k-isaac", f);
    }
}
