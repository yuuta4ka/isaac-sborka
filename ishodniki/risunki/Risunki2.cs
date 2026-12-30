// Картинки для тем «Windows 95» и «Космос 90-х», иконка лаунчера и картинки своих модов. Всё нарисовано кодом.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;

static partial class Risunki
{
    // Изометрия: a - вправо вниз, b - вправо вверх, h - высота
    static PointF Q(float ox, float oy, float a, float b, float h) { return new PointF(ox + a + b, oy + a / 2f - b / 2f - h); }
    static void Po(Graphics g, Color c, params PointF[] p) { using (Brush b = new SolidBrush(c)) g.FillPolygon(b, p); }
    static void Li(Graphics g, Color c, PointF a, PointF b) { using (Pen p = new Pen(c, 1)) g.DrawLine(p, a, b); }
    static void Bx(Graphics g, float x, float y, float a0, float a1, float b0, float b1, float h0, float h1, Color front, Color side, Color top)
    {
        PointF fl = Q(x, y, a0, b0, h0), fr = Q(x, y, a1, b0, h0), br = Q(x, y, a1, b1, h0), tl = Q(x, y, a0, b0, h1), tr = Q(x, y, a1, b0, h1), tb = Q(x, y, a1, b1, h1), tk = Q(x, y, a0, b1, h1);
        Po(g, front, fl, fr, tr, tl); Po(g, side, fr, br, tb, tr); Po(g, top, tl, tr, tb, tk);
        Li(g, Color.White, tl, tk); Li(g, Color.White, tk, tb); Li(g, Color.White, tl, fl); Li(g, Color.White, tl, tr);
        Li(g, Color.Black, fl, fr); Li(g, Color.Black, fr, br); Li(g, Color.Black, br, tb);
    }
    static readonly Color Gr = C(0xC0C0C0), Dk = C(0x808080), Teal = C(0x008080), Navy = C(0x0000A8);

    // Компьютер, 84x86. На экране грустное лицо, t - кадр слёз.
    static void Pk(Graphics g, float x, float y, int t)
    {
        Bx(g, x, y, 0, 42, 0, 34, 0, 14, Gr, Dk, Gr);
        for (int i = 0; i < 2; i++) { Li(g, i == 0 ? Dk : Color.White, Q(x, y, 25, 0, 9 - i), Q(x, y, 37, 0, 9 - i)); }
        Bx(g, x, y, 10, 34, 6, 26, 14, 17, C(0x606060), C(0x404040), C(0x606060));
        Bx(g, x, y, 9, 35, 14, 33, 20, 46, Gr, Dk, Gr);
        Bx(g, x, y, 5, 39, 4, 14, 17, 50, Gr, Dk, Gr);
        Po(g, Color.Black, Q(x, y, 9, 4, 22), Q(x, y, 35, 4, 22), Q(x, y, 35, 4, 46), Q(x, y, 9, 4, 46));
        Po(g, Navy, Q(x, y, 10, 4, 23), Q(x, y, 34, 4, 23), Q(x, y, 34, 4, 45), Q(x, y, 10, 4, 45));
        string[] face = { "..WWWW....WWWW..", ".WWWWWW..WWWWWW.", ".WWKKWW..WWKKWW.", ".WWKKWW..WWKKWW.", ".WWWWWW..WWWWWW.", "..WWWW....WWWW..", "................", "......WWWW......", ".....W....W....." };
        for (int v = 0; v < face.Length; v++) for (int u = 0; u < 16; u++) if (face[v][u] != '.') Tochka(g, x, y, 14 + u, 42 - v, face[v][u] == 'W' ? Color.White : Navy);
        foreach (int u in new[] { 3, 12 }) for (int k = 0; k < 3; k++) { int v = 6 + (k * 4 + t) % 12; Tochka(g, x, y, 14 + u, 42 - v, C(0x60D0FF)); Tochka(g, x, y, 14 + u, 41 - v, C(0x60D0FF)); }
        PointF l = Q(x, y, 33, 4, 19.5f); Re(g, C(0x00D000), (int)l.X, (int)l.Y, 2, 2); l = Q(x, y, 4, 0, 10); Re(g, C(0x00D000), (int)l.X, (int)l.Y, 2, 2);
    }
    static void Tochka(Graphics g, float x, float y, float a, float h, Color c) { PointF p = Q(x, y, a, 4, h); Re(g, c, (float)Math.Floor(p.X), (float)Math.Floor(p.Y), 1, 1); }

    static void Cd(Graphics g, float x, float y)
    {
        El(g, Color.Black, x + 1, y + 1, 36, 23); El(g, Gr, x, y, 36, 23);
        int[] an = { 200, 212, 221, 233, 252, 268, 290 }; Color[] cl = { C(0x00FF00), C(0x00FFFF), C(0x00FF00), C(0x00FFFF), C(0xFFFF00), Color.White, Color.White }; int[] ln = { 11, 7, 11, 8, 15, 5, 9 };
        for (int i = 0; i < an.Length; i++) using (Brush b = new SolidBrush(cl[i])) { g.FillPie(b, x + 1, y + 1, 34, 21, an[i], ln[i]); g.FillPie(b, x + 1, y + 1, 34, 21, an[i] - 180, ln[i]); }
        for (int i = 0; i < 34; i++) for (int j = 0; j < 21; j++) { double dx = (i - 17) / 17.0, dy = (j - 10.5) / 10.5, r = dx * dx + dy * dy, u = Math.Atan2(dy, dx) * 180 / Math.PI; if (r < 0.92 && (i + j) % 2 == 0 && ((u > 118 && u < 165) || (u < -15 && u > -62))) Re(g, Dk, x + 1 + i, y + 1 + j, 1, 1); }
        El(g, Color.White, x + 13, y + 8, 10, 7); El(g, Color.Black, x + 14, y + 9, 8, 5); El(g, Teal, x + 15.5f, y + 10, 5, 3);
    }
    static void Disketa(Graphics g, float x, float y)
    {
        Bx(g, x, y + 9, 0, 17, 0, 17, 0, 2, Gr, Dk, C(0xF0F0F0)); y += 9;
        Po(g, C(0xA0A0A0), Q(x, y, 3, 1, 2), Q(x, y, 13, 1, 2), Q(x, y, 13, 6, 2), Q(x, y, 3, 6, 2)); Po(g, C(0x404040), Q(x, y, 9, 2, 2), Q(x, y, 11, 2, 2), Q(x, y, 11, 5, 2), Q(x, y, 9, 5, 2));
        Li(g, C(0xFF0000), Q(x, y, 3, 15, 2), Q(x, y, 14, 15, 2)); Li(g, C(0xFF0000), Q(x, y, 3, 14, 2), Q(x, y, 14, 14, 2));
    }
    static void Korobka(Graphics g, float x, float y)
    {
        Bx(g, x, y, 0, 40, 0, 34, 0, 13, C(0xE0E0E0), Gr, Color.White);
        Po(g, C(0xFF00FF), Q(x, y, 27, 0, 13), Q(x, y, 32, 0, 13), Q(x, y, 32, 34, 13), Q(x, y, 27, 34, 13)); Po(g, C(0x800080), Q(x, y, 27, 0, 0), Q(x, y, 32, 0, 0), Q(x, y, 32, 0, 13), Q(x, y, 27, 0, 13));
        string[] s = { ".RR.RR.", "RRRRRRR", "RRRRRRR", ".RRRRR.", "..RRR..", "...R..." }; for (int v = 0; v < 6; v++) for (int u = 0; u < 7; u++) if (s[v][u] == 'R') { PointF p = Q(x, y, 8 + u, 0, 10 - v); Re(g, C(0xE00020), (int)p.X, (int)p.Y, 1, 1); }
    }
    static void Listok(Graphics g, float x, float y)
    {
        Po(g, C(0x800000), Q(x, y + 1, 0, 0, 0), Q(x, y + 1, 20, 0, 0), Q(x, y + 1, 20, 24, 0), Q(x, y + 1, 0, 24, 0)); Po(g, Color.White, Q(x, y, 0, 0, 0), Q(x, y, 20, 0, 0), Q(x, y, 20, 24, 0), Q(x, y, 0, 24, 0));
        for (int i = 0; i < 4; i++) for (int k = 0; k < 14 - i * 2; k++) if ((k * 7 + i * 3) % 5 != 0) { PointF p = Q(x, y, 5 + i * 3, 4 + k, 0); Re(g, C(0x0000E0), (int)p.X, (int)p.Y, 1, 1); }
        for (int i = 0; i < 22; i++) { float px = x + 18 + i, py = y - 22 + i * 0.62f; Color c = i < 2 ? C(0xE00000) : i < 4 ? C(0x000080) : i > 19 ? Color.Black : C(0xFFFF00); Re(g, Color.Black, px, py, 1, 4); Re(g, c, px, py + 1, 1, 2); }
    }
    static Bitmap Sprajt(int w, int h, Action<Graphics> f) { Bitmap b = New(w, h); using (Graphics g = G(b)) f(g); return b; }
    static void SaveBig(Bitmap s, int k, string n) { Save(Big(s, k), n); s.Dispose(); }

    // Иконка: старый монитор, с экрана плачет Айзек
    static Bitmap Znachok32()
    {
        return Sprajt(32, 32, delegate(Graphics g)
        {
            Re(g, Color.Black, 1, 0, 30, 25); Re(g, Gr, 2, 1, 28, 23); Re(g, Color.White, 2, 1, 27, 1); Re(g, Color.White, 2, 1, 1, 22); Re(g, Dk, 29, 2, 1, 22); Re(g, Dk, 3, 23, 27, 1);
            Re(g, C(0x404040), 4, 3, 24, 18); Re(g, Teal, 5, 4, 22, 16);
            El(g, Color.Black, 6, 4, 20, 19); El(g, Skin, 7, 5, 18, 17); Re(g, Gr, 4, 21, 24, 2); Re(g, C(0x404040), 4, 20, 24, 1);
            foreach (int x in new[] { 9, 18 }) { El(g, Color.Black, x, 8, 6, 7); Re(g, Color.White, x + 1, 9, 2, 2); Re(g, C(0x40B0FF), x + 1, 14, 3, 6); Re(g, Color.White, x + 2, 14, 1, 6); }
            Re(g, C(0x5A1E1E), 14, 17, 4, 1); Re(g, C(0x5A1E1E), 13, 18, 1, 1); Re(g, C(0x5A1E1E), 18, 18, 1, 1);
            Re(g, C(0x00E000), 26, 22, 2, 1); Re(g, C(0x505050), 11, 25, 10, 2);
            Re(g, Color.Black, 2, 26, 28, 6); Re(g, Gr, 3, 27, 26, 4); Re(g, Color.White, 3, 27, 26, 1); Re(g, Dk, 17, 29, 9, 1); Re(g, C(0x00E000), 5, 29, 2, 1);
        });
    }
    static Bitmap Znachok16()
    {
        return Sprajt(16, 16, delegate(Graphics g)
        {
            Re(g, Color.Black, 0, 0, 16, 13); Re(g, Gr, 1, 1, 14, 11); Re(g, Color.White, 1, 1, 14, 1); Re(g, Color.White, 1, 1, 1, 11); Re(g, Skin, 3, 3, 10, 7);
            foreach (int x in new[] { 4, 9 }) { Re(g, Color.Black, x, 4, 3, 3); Re(g, Color.White, x, 4, 1, 1); Re(g, C(0x2090FF), x + 1, 7, 1, 3); }
            Re(g, C(0x00C000), 12, 11, 2, 1); Re(g, Color.Black, 1, 13, 14, 3); Re(g, Gr, 2, 14, 12, 1);
        });
    }
    static void Ikonka()
    {
        int[] sizes = { 16, 32, 48, 64, 128, 256 }; List<byte[]> data = new List<byte[]>();
        foreach (int s in sizes) using (Bitmap a = s == 16 || s == 48 ? Znachok16() : Znachok32()) using (Bitmap b = Big(a, s / a.Width)) using (MemoryStream m = new MemoryStream()) { b.Save(m, ImageFormat.Png); data.Add(m.ToArray()); }
        using (BinaryWriter w = new BinaryWriter(File.Create(Path.Combine(dir, "ikonka.ico"))))
        {
            w.Write((short)0); w.Write((short)1); w.Write((short)sizes.Length); int off = 6 + 16 * sizes.Length;
            for (int i = 0; i < sizes.Length; i++) { w.Write((byte)(sizes[i] & 255)); w.Write((byte)(sizes[i] & 255)); w.Write((short)0); w.Write((short)1); w.Write((short)32); w.Write(data[i].Length); w.Write(off); off += data[i].Length; }
            foreach (byte[] d in data) w.Write(d);
        }
        SaveBig(Znachok32(), 1, "i-pk"); SaveBig(Znachok32(), 3, "pk-lico");
    }

    static void Raduga2(string s, string font, float px, FontStyle st, int w, int h, string name, bool raduga)
    {
        Bitmap b = New(w, h);
        using (Graphics g = Graphics.FromImage(b)) using (GraphicsPath p = new GraphicsPath())
        {
            g.SmoothingMode = SmoothingMode.AntiAlias; p.AddString(s, new FontFamily(font), (int)st, px, new PointF(0, 0), StringFormat.GenericTypographic); RectangleF r = p.GetBounds();
            using (Matrix m = new Matrix()) { m.Translate((w - r.Width) / 2 - r.X, (h - r.Height) / 2 - r.Y); p.Transform(m); }
            if (raduga) using (LinearGradientBrush br = new LinearGradientBrush(new Rectangle(0, 0, w, h), Color.Red, Color.Blue, 0f))
                { ColorBlend cb = new ColorBlend(); cb.Colors = new[] { C(0x0080FF), C(0x00FFFF), C(0x00FF40), C(0xFFFF00), C(0xFF2000), C(0xFF00FF), C(0x4000FF), C(0x40C0FF) }; cb.Positions = new[] { 0f, 0.13f, 0.28f, 0.42f, 0.56f, 0.72f, 0.88f, 1f }; br.InterpolationColors = cb; g.FillPath(br, p); }
            else using (Brush br = new SolidBrush(C(0xFFE040))) g.FillPath(br, p);
        }
        Save(b, name);
    }

    static void Dop()
    {
        Ikonka();
        for (int t = 0; t < 4; t++) Frame(Big(Sprajt(84, 86, delegate(Graphics g) { Pk(g, 3, 62, t); }), 2), "pk", t);
        SaveBig(Sprajt(38, 25, delegate(Graphics g) { Cd(g, 0, 0); }), 2, "cd"); SaveBig(Sprajt(38, 25, delegate(Graphics g) { Cd(g, 0, 0); }), 1, "i-cd");
        SaveBig(Sprajt(37, 22, delegate(Graphics g) { Disketa(g, 1, 2); }), 2, "disketa"); SaveBig(Sprajt(80, 54, delegate(Graphics g) { Korobka(g, 2, 32); }), 2, "korobka");
        SaveBig(Sprajt(48, 36, delegate(Graphics g) { Listok(g, 1, 23); }), 2, "listok"); SaveBig(Sprajt(48, 36, delegate(Graphics g) { Listok(g, 1, 23); }), 1, "i-listok");
        SaveBig(Sprajt(34, 32, delegate(Graphics g)   // мишень со стрелой: значок страницы «Цели»
        {
            El(g, Color.Black, 0, 3, 28, 28); El(g, C(0xD02020), 1, 4, 26, 26); El(g, Color.White, 5, 8, 18, 18); El(g, C(0xD02020), 9, 12, 10, 10); El(g, Color.White, 12, 15, 4, 4);
            for (int i = 0; i < 16; i++) { Re(g, Color.Black, 13 + i, 16 - i, 3, 3); Re(g, C(0xC08040), 14 + i, 17 - i, 1, 1); }
            Po(g, C(0x000080), new PointF(25, 5), new PointF(28, 0), new PointF(29, 3), new PointF(33, 4), new PointF(29, 8), new PointF(25, 8));
        }), 2, "cel");
        // Большая картинка для «мастера установки», бирюзовый фон
        for (int t = 0; t < 4; t++) Frame(Big(Sprajt(112, 150, delegate(Graphics g)
        {
            g.Clear(Teal); Cd(g, 1, 24); Cd(g, 4, 4); Cd(g, 74, 6); Disketa(g, 2, 48); Pk(g, 18, 66, t); Cd(g, 73, 70); Disketa(g, 72, 88); Korobka(g, 4, 115); Listok(g, 66, 128); Cd(g, 3, 124); Disketa(g, 42, 124);
        }), 2), "master", t);

        // Космос
        for (int f = 0; f < 2; f++)
        {
            Bitmap b = New(240, 240); Random r = new Random(5);
            using (Graphics g = G(b))
            {
                g.Clear(C(0x001040)); for (int i = 0; i < 60; i++) { int x = r.Next(240), y = r.Next(240), k = r.Next(3); b.SetPixel(x, y, k == 0 ? C(0xC0D0FF) : k == 1 ? C(0x5070C0) : C(0x3050A0)); }
                for (int i = 0; i < 13; i++) { int x = 10 + r.Next(220), y = 10 + r.Next(220), l = 2 + r.Next(5) - ((i + f) % 2 == 0 ? 1 : 0); for (int d = l; d > 0; d--) { Color c = d > l / 2 ? C(0x3060C0) : C(0x90C0FF); Re(g, c, x - d, y, d * 2 + 1, 1); Re(g, c, x, y - d, 1, d * 2 + 1); } Re(g, Color.White, x, y, 1, 1); if (l > 4) Re(g, C(0xA0C8FF), x - 1, y - 1, 3, 3); Re(g, Color.White, x, y, 1, 1); }
            }
            Frame(b, "kosmos", f);
        }
        for (int f = 0; f < 3; f++) // ракета
        {
            int len = new[] { 12, 17, 9 }[f];
            Frame(Big(Sprajt(66, 34, delegate(Graphics g)
            {
                foreach (int y in new[] { 7, 25 }) { El(g, C(0x2060FF), 17 - len, y - 2, len + 2, 5); El(g, C(0x80E0FF), 17 - len * 0.6f, y - 1, len * 0.6f + 2, 3); Re(g, Color.White, 14, y, 3, 1); }
                Po(g, C(0x505868), new PointF(20, 16), new PointF(16, 3), new PointF(26, 3), new PointF(42, 16)); Po(g, C(0x384050), new PointF(20, 17), new PointF(16, 31), new PointF(26, 31), new PointF(42, 17));
                foreach (int y in new[] { 4, 22 }) { Re(g, C(0x303848), 16, y, 14, 6); Re(g, C(0x8890A0), 17, y + 1, 12, 2); }
                Po(g, C(0x707888), new PointF(18, 12), new PointF(46, 12), new PointF(64, 17), new PointF(46, 21), new PointF(18, 21)); Re(g, C(0xB0B8C8), 19, 13, 27, 2); El(g, Color.Black, 43, 12, 11, 7); El(g, C(0x60D0FF), 44, 13, 9, 5); Re(g, Color.White, 46, 14, 3, 1); Re(g, C(0xE02020), 24, 16, 14, 2);
            }), 2), "raketa", f);
        }
        for (int f = 0; f < 4; f++) // тарелка
            Frame(Big(Sprajt(60, 32, delegate(Graphics g)
            {
                El(g, Color.Black, 17, 1, 26, 20); El(g, C(0x40C0A0), 18, 2, 24, 18); El(g, C(0xC0FFF0), 22, 4, 8, 5); El(g, Skin, 24, 6, 12, 11); Re(g, Color.Black, 26, 9, 3, 4); Re(g, Color.Black, 32, 9, 3, 4); Re(g, Tear, 27, 13, 1, 3); Re(g, Tear, 33, 13, 1, 3);
                El(g, Color.Black, 0, 12, 60, 16); El(g, C(0x4A5A58), 1, 13, 58, 14); El(g, C(0x8AA09C), 5, 13, 50, 7); El(g, C(0x2A3634), 18, 21, 24, 7);
                for (int i = 0; i < 6; i++) El(g, (i + f) % 4 < 2 ? (i % 2 == 0 ? C(0xFFFF40) : C(0xFF4040)) : C(0x402020), 6 + i * 9, 18 + (i == 0 || i == 5 ? -1 : 1), 4, 4);
            }), 2), "tarelka", f);
        for (int f = 0; f < 8; f++) // золотая звезда вертится
        {
            Bitmap b = New(74, 74); double w = Math.Max(0.1, Math.Abs(Math.Cos(f * Math.PI / 8)));
            using (Graphics g = Graphics.FromImage(b))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                for (int pass = 0; pass < 2; pass++) for (int i = 0; i < 4; i++)
                    {
                        double a = i * Math.PI / 2 + (pass == 0 ? Math.PI / 4 : 0), R = pass == 0 ? 21 : 36; Func<double, double, PointF> P = delegate(double an, double rr) { return new PointF((float)(37 + Math.Cos(an) * rr * w), (float)(37 + Math.Sin(an) * rr)); };
                        Po(g, C(0xFFF080), new PointF(37, 37), P(a - Math.PI / 4, 9), P(a, R)); Po(g, C(0xC08000), new PointF(37, 37), P(a, R), P(a + Math.PI / 4, 9));
                    }
                El(g, C(0xFFFFD0), 37 - (float)(4 * w), 33, (float)(8 * w), 8);
            }
            Frame(b, "zvezda", f);
        }
        for (int f = 0; f < 3; f++) { int l = new[] { 11, 7, 3 }[f]; Frame(Sprajt(24, 24, delegate(Graphics g) { Re(g, Color.White, 12 - l, 12, l * 2 + 1, 1); Re(g, Color.White, 12, 12 - l, 1, l * 2 + 1); int d = l / 2; for (int i = -d; i <= d; i++) { Re(g, C(0xC0E0FF), 12 + i, 12 + i, 1, 1); Re(g, C(0xC0E0FF), 12 + i, 12 - i, 1, 1); } Re(g, Color.White, 11, 11, 3, 3); }), "blesk", f); }
        Save(Sprajt(86, 42, delegate(Graphics g)
        {
            Re(g, C(0xFF9840), 0, 0, 86, 42); using (Pen p = new Pen(C(0xA04800), 1)) { g.DrawRectangle(p, 5, 4, 75, 33); p.DashStyle = DashStyle.Dash; g.DrawLine(p, 17, 5, 17, 36); g.DrawLine(p, 68, 5, 68, 36); }
            Text(g, L("БИЛЕТ", "TICKET"), "Impact", 15, FontStyle.Regular, C(0x502000), new RectangleF(16, 4, 54, 18)); Text(g, L("НА ДВОИХ", "FOR TWO"), "Tahoma", 9, FontStyle.Bold, C(0x502000), new RectangleF(15, 21, 56, 14));
            g.CompositingMode = CompositingMode.SourceCopy; using (Brush t = new SolidBrush(Color.Transparent)) foreach (int x in new[] { -5, 81 }) for (int y = 3; y < 42; y += 9) g.FillEllipse(t, x + (x < 0 ? 2 : 1), y, 6, 6);
        }), "bilet");
        for (int f = 0; f < 2; f++) // баннер 468x60
            Frame(Sprajt(468, 60, delegate(Graphics g)
            {
                Re(g, C(0x6020A0), 0, 0, 468, 60); Re(g, f == 0 ? C(0xFF6A00) : C(0xE00060), 2, 2, 464, 34); Re(g, Color.Black, 2, 36, 464, 22);
                for (int i = 0; i < 464; i += 4) for (int j = 0; j < 34; j += 4) if ((i + j) % 8 == 0) Re(g, f == 0 ? C(0xFF8A20) : C(0xFF2080), 2 + i, 2 + j, 2, 2);
                Re(g, C(0x40B0FF), 8, 2, 62, 56); using (Bitmap h = Head(f * 4)) { g.InterpolationMode = InterpolationMode.NearestNeighbor; g.DrawImage(h, 11, 3, 56, 56); }
                Text(g, L("КАЖДОМУ ПО ПРЕДМЕТУ!", "ONE ITEM EACH!"), "Impact", 31, FontStyle.Regular, Color.Black, new RectangleF(74, 3, 394, 36)); Text(g, L("КАЖДОМУ ПО ПРЕДМЕТУ!", "ONE ITEM EACH!"), "Impact", 31, FontStyle.Regular, Color.White, new RectangleF(72, 1, 394, 36));
                Text(g, L("В КАЖДОЙ ЗОЛОТОЙ С ВЫБОРОМ!", "IN EVERY ROOM WITH A CHOICE!"), "Arial", 16, FontStyle.Bold, C(0xFFFF00), new RectangleF(72, 37, 394, 22));
            }), "banner", f);
        double[] sh = { 1, 0.75, 0.35, 0.08, 0.35, 0.75 };
        for (int f = 0; f < 6; f++) { Bitmap b = New(44, 40); using (Graphics g = Graphics.FromImage(b)) { g.SmoothingMode = SmoothingMode.AntiAlias; float w = (float)(38 * sh[f]); using (LinearGradientBrush br = new LinearGradientBrush(new Rectangle(0, 0, 44, 40), C(0xC0F0FF), C(0x0060A0), 45f)) g.FillEllipse(br, 22 - w / 2, 1, w, 38); if (w > 8) { g.TranslateTransform(22, 20); g.ScaleTransform((float)sh[f], 1); using (Font fo = new Font("Arial", 27, FontStyle.Bold, GraphicsUnit.Pixel)) using (StringFormat sf = new StringFormat()) { sf.Alignment = StringAlignment.Center; sf.LineAlignment = StringAlignment.Center; g.DrawString("@", fo, Brushes.White, 0, 0, sf); } } } Frame(b, "pochta", f); }
        Raduga2(L("СБОРКА АЙЗЕКА!", "ISAAC LAUNCHER!"), "Comic Sans MS", 50, FontStyle.Bold, 480, 58, "logo-kosmos", true); Raduga2(L("ВДВОЁМ.  ДАЛЬШЕ.  БЕЗ РАССИНХРОНА.", "TOGETHER.  FURTHER.  NO DESYNC."), "Times New Roman", 20, FontStyle.Italic, 400, 22, "deviz", false);
        int[] seg = { 0x3F, 0x06, 0x5B, 0x4F, 0x66, 0x6D, 0x7D, 0x07, 0x7F, 0x6F };
        for (int d = 0; d < 10; d++) Save(Sprajt(17, 26, delegate(Graphics g)
        {
            g.Clear(Color.Black); int[][] s = { new[] { 4, 2, 9, 3 }, new[] { 12, 4, 3, 8 }, new[] { 12, 14, 3, 8 }, new[] { 4, 21, 9, 3 }, new[] { 2, 14, 3, 8 }, new[] { 2, 4, 3, 8 }, new[] { 4, 12, 9, 2 } };
            for (int i = 0; i < 7; i++) Re(g, (seg[d] >> i & 1) == 1 ? C(0x50FF30) : C(0x0C3008), s[i][0], s[i][1], s[i][2], s[i][3]);
        }), "d" + d);

        // Картинки своих модов
        SaveBig(Sprajt(120, 90, delegate(Graphics g)
        {
            Random r = new Random(3); g.Clear(C(0x5A4418)); for (int i = 0; i < 260; i++) Re(g, r.Next(2) == 0 ? C(0x6A5222) : C(0x4A3610), r.Next(120), r.Next(90), 3, 1); Re(g, C(0xC89A20), 0, 0, 120, 16); for (int x = 0; x < 120; x += 12) Re(g, C(0x906A10), x, 0, 1, 16); Re(g, Color.Black, 0, 16, 120, 1);
            foreach (int x in new[] { 22, 74 }) { El(g, C(0x382808), x - 2, 60, 28, 10); Re(g, Color.Black, x, 44, 24, 21); Re(g, C(0xA0A0A8), x + 1, 45, 22, 19); Re(g, C(0xD0D0D8), x + 1, 45, 22, 5); Re(g, C(0x70707A), x + 4, 53, 16, 8); }
            using (Bitmap h = Heart(true)) g.DrawImage(h, 23, 20, 22, 20); El(g, Color.Black, 76, 20, 20, 20); El(g, C(0xFFD21C), 77, 21, 18, 18); Re(g, C(0xB87800), 85, 25, 2, 10);
            Text(g, L("ТЕБЕ", "YOU"), "Tahoma", 11, FontStyle.Bold, Color.White, new RectangleF(10, 70, 48, 16)); Text(g, L("ДРУГУ", "FRIEND"), "Tahoma", 11, FontStyle.Bold, Color.White, new RectangleF(54, 70, 64, 16));
        }), 2, "mod-predmet");
        SaveBig(Sprajt(160, 104, delegate(Graphics g) { g.Clear(Teal); Pk(g, 0, 62, 1); Pk(g, 77, 62, 3); Text(g, "1.0.0  =  1.0.0", "Courier New", 14, FontStyle.Bold, C(0xFFFF00), new RectangleF(0, 84, 160, 18)); }), 2, "mod-proverka");
    }
}
