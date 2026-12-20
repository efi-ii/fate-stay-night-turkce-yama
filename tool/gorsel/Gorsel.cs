// gorsel.exe — Çevrilmiş oyun görsellerini tüm HD çözünürlüklerde tam kalitede üretir.
//
//  onizle <girdi.png|webp-degil> <cikti.png>          Saydam görseli koyu zemin üzerinde gösterir
//  baslik <kaynak1920.png> <cikti_master.png> <metin> <fontPx1920> [font] [hizalama:sol|orta]
//         Başlık yazısını (ör. Extra Menu) MASTER ölçekte (1920 x 5/3 = 3200 düzeyi) vektörel çizer
//  uret <ekler-klasoru> <master-olcek> <png>...      Master PNG'den 5 çözünürlüğe yüksek kaliteli
//         küçültme/büyütme yapar ve ffmpeg ile WebP (saydamsa kayıpsız, değilse q96) kaydeder.
//         master-olcek: master PNG'nin 1920 düzeyine göre oranı (1920 master için 1, 3200 master için 1.6667)
//
// Derleme: csc /r:System.Drawing.dll /out:tool\bin\gorsel.exe tool\gorsel\Gorsel.cs
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Linq;

static class Gorsel
{
    // klasör -> 1920 düzeyine göre ölçek
    static readonly KeyValuePair<string, double>[] Res = {
        new KeyValuePair<string, double>("images-hd", 2.0 / 3.0),
        new KeyValuePair<string, double>("images-hd_1600", 5.0 / 6.0),
        new KeyValuePair<string, double>("images-hd_1920", 1.0),
        new KeyValuePair<string, double>("images-hd_2400", 1.25),
        new KeyValuePair<string, double>("images-hd_3200", 5.0 / 3.0),
    };

    static string RefRoot;
    static int Main(string[] a)
    {
        try
        {
            switch (a.Length > 0 ? a[0] : "")
            {
                case "onizle": Preview(a[1], a[2]); return 0;
                case "baslik": Title(a[1], a[2], a[3], float.Parse(a[4], System.Globalization.CultureInfo.InvariantCulture),
                                     a.Length > 5 ? a[5] : "Segoe UI Light", a.Length > 6 ? a[6] : "sol"); return 0;
                case "baslik-otf":
                {
                    // baslik-otf <kaynak1920.png> <cikti_master.png> <metin> <font.otf> [hizalama]
                    int rc = 0; var th = new System.Threading.Thread(() =>
                    {
                        try { TitleOtf(a[1], a[2], a[3], a[4], a.Length > 5 ? a[5] : "sol"); }
                        catch (Exception ex) { Console.Error.WriteLine("HATA: " + ex); rc = 2; }
                    });
                    th.SetApartmentState(System.Threading.ApartmentState.STA); th.Start(); th.Join();
                    return rc;
                }
                case "glif":
                {
                    var gt = new System.Windows.Media.GlyphTypeface(new Uri(Path.GetFullPath(a[1])));
                    foreach (char ch in a[2]) Console.WriteLine(ch + " U+" + ((int)ch).ToString("X4") + " " + (gt.CharacterToGlyphMap.ContainsKey(ch) ? "var" : "YOK"));
                    return 0;
                }
                case "elips":
                {
                    // elips <orijinal1920.png> <cikti_master.png> <metin> <font.otf>
                    // Yarı saydam yumuşak elips + yazı (ör. load_nodata "NO DATA"): elipsi yazısız yeniden kurar, yeni yazıyı aynı renk/saydamlıkta çizer
                    int rc = 0; var th = new System.Threading.Thread(() =>
                    {
                        try { ElipsYazi(a[1], a[2], a[3], a[4]); }
                        catch (Exception ex) { Console.Error.WriteLine("HATA: " + ex); rc = 2; }
                    });
                    th.SetApartmentState(System.Threading.ApartmentState.STA); th.Start(); th.Join();
                    return rc;
                }
                case "imza":
                {
                    // imza <orijinal.png> <cikti.png> <metin> <font.otf> <kucultme> [ayrac]
                    // Tek satırlık yazı görselini (ör. t_since "© TYPE-MOON ...") aynı tuvalde küçültüp yanına ek yazı koyar
                    int rc = 0; var th = new System.Threading.Thread(() =>
                    {
                        try { Imza(a[1], a[2], a[3], a[4], double.Parse(a[5], System.Globalization.CultureInfo.InvariantCulture)); }
                        catch (Exception ex) { Console.Error.WriteLine("HATA: " + ex); rc = 2; }
                    });
                    th.SetApartmentState(System.Threading.ApartmentState.STA); th.Start(); th.Join();
                    return rc;
                }
                case "uret":
                    // GORSEL_REF ortam değişkeni: <kök>\<çözünürlük>\<ad>.webp varsa çıktı boyutu ondan alınır
                    RefRoot = Environment.GetEnvironmentVariable("GORSEL_REF");
                    double ms = double.Parse(a[2], System.Globalization.CultureInfo.InvariantCulture);
                    for (int i = 3; i < a.Length; i++) Produce(a[1], ms, a[i]);
                    return 0;
                default:
                    Console.WriteLine("kullanim: onizle | baslik | uret (kaynak dosyanin basina bakin)");
                    return 1;
            }
        }
        catch (Exception ex) { Console.Error.WriteLine("HATA: " + ex.Message); return 2; }
    }

    static Bitmap Load(string p)
    {
        using (var b = new Bitmap(p)) return new Bitmap(b); // dosyayı kilitleme
    }

    static void Preview(string inp, string outp)
    {
        using (var src = Load(inp))
        using (var bmp = new Bitmap(src.Width, src.Height, PixelFormat.Format32bppArgb))
        using (var g = Graphics.FromImage(bmp))
        {
            g.Clear(Color.FromArgb(28, 52, 98));
            g.DrawImage(src, 0, 0, src.Width, src.Height);
            bmp.Save(outp, ImageFormat.Png);
        }
    }

    // Orijinal görseldeki yazının yüksekliğini (alfa > 40 olan satırlar) bulur
    static Rectangle InkBounds(Bitmap b)
    {
        int x0 = b.Width, y0 = b.Height, x1 = -1, y1 = -1;
        for (int y = 0; y < b.Height; y++)
            for (int x = 0; x < b.Width; x++)
                if (b.GetPixel(x, y).A > 40) { if (x < x0) x0 = x; if (y < y0) y0 = y; if (x > x1) x1 = x; if (y > y1) y1 = y; }
        if (x1 < 0) return new Rectangle(0, 0, b.Width, b.Height);
        return Rectangle.FromLTRB(x0, y0, x1 + 1, y1 + 1);
    }

    static void Title(string src1920, string outMaster, string text, float fontPx1920, string font, string align)
    {
        const double M = 5.0 / 3.0; // master ölçeği
        using (var src = Load(src1920))
        {
            var ink = InkBounds(src);
            // orijinal yazı rengi: en opak piksellerin ortalaması
            long r = 0, gg = 0, bb = 0, n = 0;
            for (int y = 0; y < src.Height; y++)
                for (int x = 0; x < src.Width; x++)
                { var c = src.GetPixel(x, y); if (c.A > 200) { r += c.R; gg += c.G; bb += c.B; n++; } }
            Color fill = n > 0 ? Color.FromArgb(255, (int)(r / n), (int)(gg / n), (int)(bb / n)) : Color.White;

            int W = (int)Math.Round(src.Width * M), H = (int)Math.Round(src.Height * M);
            using (var bmp = new Bitmap(W, H, PixelFormat.Format32bppPArgb))
            using (var g = Graphics.FromImage(bmp))
            using (var ff = new FontFamily(font))
            {
                g.Clear(Color.Transparent);
                g.SmoothingMode = SmoothingMode.HighQuality;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.TextRenderingHint = TextRenderingHint.AntiAlias;
                float px = (float)(fontPx1920 * M);
                float left = (float)(ink.Left * M);
                float maxW = W - left - 4;
                using (var path = new GraphicsPath())
                {
                    var sf = new StringFormat(StringFormat.GenericTypographic) { FormatFlags = StringFormatFlags.NoWrap };
                    // sığmazsa küçült
                    while (true)
                    {
                        path.Reset();
                        path.AddString(text, ff, (int)FontStyle.Regular, px, new PointF(0, 0), sf);
                        var bnd = path.GetBounds();
                        if (bnd.Width <= maxW || px < 8) break;
                        px *= 0.96f;
                    }
                    var b2 = path.GetBounds();
                    // dikey: orijinal mürekkep kutusunun ortasına hizala
                    float cy = (float)((ink.Top + ink.Bottom) / 2.0 * M);
                    float dx = align == "orta" ? (W - b2.Width) / 2f - b2.Left : left - b2.Left;
                    float dy = cy - (b2.Top + b2.Height / 2f);
                    using (var m = new Matrix()) { m.Translate(dx, dy); path.Transform(m); }
                    // hafif gölge (orijinal stile yakın)
                    using (var sp = (GraphicsPath)path.Clone())
                    {
                        using (var m = new Matrix()) { m.Translate((float)(1.5 * M), (float)(1.5 * M)); sp.Transform(m); }
                        using (var br = new SolidBrush(Color.FromArgb(110, 10, 20, 45))) g.FillPath(br, sp);
                    }
                    using (var br = new SolidBrush(fill)) g.FillPath(br, path);
                }
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outMaster)));
                bmp.Save(outMaster, ImageFormat.Png);
            }
        }
    }

    // ---------------------------------------------------------------- WPF ile OTF (CFF) başlık
    static System.Windows.Media.Geometry GlyphGeo(System.Windows.Media.GlyphTypeface gt, char ch, double em, double x)
    {
        ushort gi;
        if (!gt.CharacterToGlyphMap.TryGetValue(ch, out gi)) return null;
        var geo = gt.GetGlyphOutline(gi, em, em).Clone();
        geo.Transform = new System.Windows.Media.TranslateTransform(x, gt.Baseline * em);
        return geo;
    }

    // Fontta olmayan Türkçe harfleri mevcut gliflerden birleştirir
    static System.Windows.Media.Geometry CharGeo(System.Windows.Media.GlyphTypeface gt, char ch, double em, double x, out double adv)
    {
        var map = gt.CharacterToGlyphMap;
        ushort gi;
        if (map.TryGetValue(ch, out gi)) { adv = gt.AdvanceWidths[gi] * em; return GlyphGeo(gt, ch, em, x); }
        var M = System.Windows.Media.Geometry.Empty;
        if (ch == 'ı' || ch == 'İ')
        {
            char baseCh = ch == 'ı' ? 'i' : 'I';
            adv = gt.AdvanceWidths[map[baseCh]] * em;
            var g = GlyphGeo(gt, baseCh, em, x);
            if (ch == 'ı')
            {
                // noktayı kes: x-yüksekliğinin biraz üstünü kırp
                double top = (gt.Baseline - gt.XHeight) * em - em * 0.02;
                var clip = new System.Windows.Media.RectangleGeometry(new System.Windows.Rect(x - em, top, em * 3, em * 3));
                return System.Windows.Media.Geometry.Combine(g, clip, System.Windows.Media.GeometryCombineMode.Intersect, null);
            }
            // İ: I + nokta (i'nin noktası)
            var dot = Accent(gt, 'i', em, x, adv, true);
            var grp = new System.Windows.Media.GeometryGroup(); grp.Children.Add(g); if (dot != null) grp.Children.Add(dot); return grp;
        }
        var comp = new Dictionary<char, Tuple<char, char>> {
            { 'ü', Tuple.Create('u', '¨') }, { 'Ü', Tuple.Create('U', '¨') },
            { 'ö', Tuple.Create('o', '¨') }, { 'Ö', Tuple.Create('O', '¨') },
            { 'ç', Tuple.Create('c', '¸') }, { 'Ç', Tuple.Create('C', '¸') },
            { 'ş', Tuple.Create('s', '¸') }, { 'Ş', Tuple.Create('S', '¸') },
            { 'ğ', Tuple.Create('g', '˘') }, { 'Ğ', Tuple.Create('G', '˘') },
        };
        Tuple<char, char> t;
        if (comp.TryGetValue(ch, out t) && map.ContainsKey(t.Item1))
        {
            adv = gt.AdvanceWidths[map[t.Item1]] * em;
            var grp = new System.Windows.Media.GeometryGroup();
            grp.Children.Add(GlyphGeo(gt, t.Item1, em, x));
            var ac = AccentGlyph(gt, t.Item2, em, x, adv, char.IsUpper(ch), t.Item2 == '¸');
            if (ac != null) grp.Children.Add(ac);
            return grp;
        }
        throw new Exception("fontta yok ve birlestirilemiyor: " + ch);
    }

    // i'nin noktasını alır (İ için)
    static System.Windows.Media.Geometry Accent(System.Windows.Media.GlyphTypeface gt, char src, double em, double x, double baseAdv, bool upper)
    {
        var g = GlyphGeo(gt, src, em, 0);
        double top = (gt.Baseline - gt.XHeight) * em - em * 0.02;
        var dot = System.Windows.Media.Geometry.Combine(g, new System.Windows.Media.RectangleGeometry(new System.Windows.Rect(-em, -em, em * 3, top + em)), System.Windows.Media.GeometryCombineMode.Intersect, null);
        var b = dot.Bounds; if (b.IsEmpty) return null;
        double lift = (gt.CapsHeight - gt.XHeight) * em;
        dot.Transform = new System.Windows.Media.TranslateTransform(x + baseAdv / 2 - (b.Left + b.Width / 2), -lift);
        return dot;
    }

    static System.Windows.Media.Geometry AccentGlyph(System.Windows.Media.GlyphTypeface gt, char acc, double em, double x, double baseAdv, bool upper, bool below)
    {
        if (!gt.CharacterToGlyphMap.ContainsKey(acc)) return null;
        var g = GlyphGeo(gt, acc, em, 0).GetFlattenedPathGeometry();
        var b = g.Bounds;
        double dy = 0;
        if (!below && upper) dy = -(gt.CapsHeight - gt.XHeight) * em;
        var tg = new System.Windows.Media.TransformGroup();
        tg.Children.Add(new System.Windows.Media.TranslateTransform(x + baseAdv / 2 - (b.Left + b.Width / 2), dy));
        g.Transform = tg;
        return g;
    }

    static void TitleOtf(string src1920, string outMaster, string text, string otf, string align)
    {
        const double M = 5.0 / 3.0;
        Rectangle ink; Color fill; int W, H;
        using (var src = Load(src1920))
        {
            ink = InkBounds(src);
            long r = 0, gg = 0, bb = 0, n = 0;
            for (int y = 0; y < src.Height; y++)
                for (int x = 0; x < src.Width; x++)
                { var c = src.GetPixel(x, y); if (c.A > 200) { r += c.R; gg += c.G; bb += c.B; n++; } }
            fill = n > 0 ? Color.FromArgb(255, (int)(r / n), (int)(gg / n), (int)(bb / n)) : Color.White;
            W = (int)Math.Round(src.Width * M); H = (int)Math.Round(src.Height * M);
        }
        var gt = new System.Windows.Media.GlyphTypeface(new Uri(Path.GetFullPath(otf)));
        // Orijinaldeki büyük harf yüksekliğine göre em boyutu: mürekkep kutusu ≈ cap height (+ inen harfler)
        double capPx = ink.Height * M;
        bool hasDesc = text.IndexOfAny("gjpqyçşğ".ToCharArray()) >= 0;
        double em = capPx / (gt.CapsHeight + (hasDesc ? 0.22 : 0.0));
        Func<double, System.Windows.Media.GeometryGroup> build = e =>
        {
            var grp = new System.Windows.Media.GeometryGroup();
            double x = 0;
            foreach (char ch in text)
            {
                double adv;
                if (ch == ' ') { adv = gt.AdvanceWidths[gt.CharacterToGlyphMap[' ']] * e; x += adv; continue; }
                var geo = CharGeo(gt, ch, e, x, out adv);
                if (geo != null) grp.Children.Add(geo);
                x += adv;
            }
            return grp;
        };
        double left = ink.Left * M, maxW = W - left - 6;
        var path = build(em);
        while (path.Bounds.Width > maxW) { em *= 0.97; path = build(em); }
        var bnd = path.Bounds;
        double dx = align == "orta" ? (W - bnd.Width) / 2 - bnd.Left : left - bnd.Left;
        // taban çizgisini orijinal yazının büyük harf üstüne hizala
        double dy = ink.Top * M - (gt.Baseline - gt.CapsHeight) * em;
        path.Transform = new System.Windows.Media.TranslateTransform(dx, dy);

        var dv = new System.Windows.Media.DrawingVisual();
        using (var dc = dv.RenderOpen())
        {
            var shadow = path.Clone();
            var tg = new System.Windows.Media.TransformGroup();
            tg.Children.Add(path.Transform); tg.Children.Add(new System.Windows.Media.TranslateTransform(1.2 * M, 1.2 * M));
            shadow.Transform = tg;
            dc.DrawGeometry(new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromArgb(90, 10, 20, 45)), null, shadow);
            dc.DrawGeometry(new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromArgb(255, fill.R, fill.G, fill.B)), null, path);
        }
        var rtb = new System.Windows.Media.Imaging.RenderTargetBitmap(W, H, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
        rtb.Render(dv);
        var enc = new System.Windows.Media.Imaging.PngBitmapEncoder();
        enc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(rtb));
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outMaster)));
        using (var fs = File.Create(outMaster)) enc.Save(fs);
    }

    // ---- elips: yumuşak elips üstündeki yazıyı değiştirme ----
    static float[] ReadPremul(string p, out int w, out int h)
    {
        using (var b = Load(p))
        {
            w = b.Width; h = b.Height;
            var d = b.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            var buf = new byte[d.Stride * h];
            System.Runtime.InteropServices.Marshal.Copy(d.Scan0, buf, 0, buf.Length);
            b.UnlockBits(d);
            var P = new float[w * h * 4];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int s = y * d.Stride + x * 4, o = (y * w + x) * 4;
                    float A = buf[s + 3] / 255f;
                    P[o] = buf[s + 2] / 255f * A; P[o + 1] = buf[s + 1] / 255f * A; P[o + 2] = buf[s] / 255f * A; P[o + 3] = A;
                }
            return P;
        }
    }

    static void ElipsYazi(string src, string outMaster, string text, string otf)
    {
        const double M = 5.0 / 3.0;
        int w, h; var P = ReadPremul(src, out w, out h);
        // zemin: köşelerin ortalaması
        var bg = new double[4]; int nb = 0;
        foreach (var c in new[] { new[] { 0, 0 }, new[] { w - 4, 0 }, new[] { 0, h - 4 }, new[] { w - 4, h - 4 } })
            for (int y = c[1]; y < c[1] + 4; y++) for (int x = c[0]; x < c[0] + 4; x++) { for (int k = 0; k < 4; k++) bg[k] += P[(y * w + x) * 4 + k]; nb++; }
        for (int k = 0; k < 4; k++) bg[k] /= nb;
        // yazı bandı (uyumda kullanılmaz)
        int by0 = (int)(h * 0.36), by1 = (int)(h * 0.70), bx0 = (int)(w * 0.06), bx1 = (int)(w * 0.96);
        Func<int, int, bool> inBand = (x, y) => y >= by0 && y < by1 && x >= bx0 && x < bx1;
        var ex = new float[w * h];
        for (int i = 0; i < w * h; i++) { double s = 0; for (int k = 0; k < 4; k++) s += P[i * 4 + k] - bg[k]; ex[i] = (float)s; }
        int nBin = (int)Math.Ceiling(Math.Sqrt(w * w + h * h)) + 2;
        Func<double, double, double, double, int, double> cost = (cx, cy, th, q, step) =>
        {
            var s1 = new double[nBin]; var s2 = new double[nBin]; var n = new int[nBin];
            double ct = Math.Cos(th), st = Math.Sin(th);
            for (int y = 0; y < h; y += step)
                for (int x = 0; x < w; x += step)
                {
                    if (inBand(x, y)) continue;
                    double dx = x - cx, dy = y - cy, u = dx * ct + dy * st, v = -dx * st + dy * ct;
                    int bi = (int)Math.Sqrt(u * u + v * v / (q * q)); if (bi >= nBin) continue;
                    double e = ex[y * w + x]; s1[bi] += e; s2[bi] += e * e; n[bi]++;
                }
            double c = 0; for (int i = 0; i < nBin; i++) if (n[i] > 0) c += s2[i] - s1[i] * s1[i] / n[i];
            return c;
        };
        double bcx = w / 2.0, bcy = h / 2.0, bth = -0.6, bq = 0.3, best = double.MaxValue;
        for (double cx = w / 2.0 - 18; cx <= w / 2.0 + 18; cx += 3)
            for (double cy = h / 2.0 - 18; cy <= h / 2.0 + 18; cy += 3)
                for (double thd = -65; thd <= -10; thd += 3)
                    for (double q = 0.12; q <= 0.6; q += 0.04)
                    { double c = cost(cx, cy, thd * Math.PI / 180, q, 2); if (c < best) { best = c; bcx = cx; bcy = cy; bth = thd * Math.PI / 180; bq = q; } }
        // ince ayar
        for (int it = 0; it < 4; it++)
        {
            double scx = 1.0 / (it + 1), sth = 1.0 / (it + 1) * Math.PI / 180, sq = 0.01 / (it + 1);
            double ocx = bcx, ocy = bcy, oth = bth, oq = bq;
            for (int i = -3; i <= 3; i++) for (int j = -3; j <= 3; j++) for (int k = -3; k <= 3; k++) for (int l = -3; l <= 3; l++)
                    { double c = cost(ocx + i * scx, ocy + j * scx, oth + k * sth, oq + l * sq, 1); if (c < best) { best = c; bcx = ocx + i * scx; bcy = ocy + j * scx; bth = oth + k * sth; bq = oq + l * sq; } }
        }
        Console.WriteLine(string.Format("elips: merkez {0:0.0},{1:0.0} aci {2:0.0} oran {3:0.000}", bcx, bcy, bth * 180 / Math.PI, bq));
        // profil: her halkada kanal başına medyan
        double ctb = Math.Cos(bth), stb = Math.Sin(bth);
        Func<double, double, double> R = (x, y) => { double dx = x - bcx, dy = y - bcy, u = dx * ctb + dy * stb, v = -dx * stb + dy * ctb; return Math.Sqrt(u * u + v * v / (bq * bq)); };
        var lists = new List<float>[nBin * 4];
        for (int i = 0; i < lists.Length; i++) lists[i] = new List<float>();
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
            {
                if (inBand(x, y)) continue;
                int bi = (int)R(x, y); if (bi >= nBin) continue;
                for (int k = 0; k < 4; k++) lists[bi * 4 + k].Add(P[(y * w + x) * 4 + k]);
            }
        var prof = new double[nBin * 4]; var have = new bool[nBin];
        for (int i = 0; i < nBin; i++)
        {
            if (lists[i * 4].Count == 0) continue; have[i] = true;
            for (int k = 0; k < 4; k++) { var l = lists[i * 4 + k]; l.Sort(); prof[i * 4 + k] = l[l.Count / 2]; }
        }
        for (int i = 0; i < nBin; i++) if (!have[i])
            {
                int a0 = i - 1; while (a0 >= 0 && !have[a0]) a0--; int a1 = i + 1; while (a1 < nBin && !have[a1]) a1++;
                for (int k = 0; k < 4; k++)
                {
                    double v0 = a0 >= 0 ? prof[a0 * 4 + k] : (a1 < nBin ? prof[a1 * 4 + k] : bg[k]);
                    double v1 = a1 < nBin ? prof[a1 * 4 + k] : bg[k];
                    prof[i * 4 + k] = a0 >= 0 && a1 < nBin ? v0 + (v1 - v0) * (i - a0) / (double)(a1 - a0) : (a0 >= 0 ? v0 : v1);
                }
            }
        // hafif yumuşatma
        var sm = new double[nBin * 4];
        for (int i = 0; i < nBin; i++) for (int k = 0; k < 4; k++)
            { double s = 0; int n = 0; for (int j = Math.Max(0, i - 1); j <= Math.Min(nBin - 1, i + 1); j++) { s += prof[j * 4 + k]; n++; } sm[i * 4 + k] = s / n; }
        prof = sm;
        Func<double, int, double> F = (r, k) =>
        {
            double t = r - 0.5; if (t <= 0) return prof[k]; int i = (int)t; if (i >= nBin - 1) return prof[(nBin - 1) * 4 + k];
            double f = t - i; return prof[i * 4 + k] * (1 - f) + prof[(i + 1) * 4 + k] * f;
        };
        // model ile kalan fark (bant dışı)
        double rs = 0; int rn = 0; float dmax = 0;
        var delta = new float[w * h];
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
            {
                double r = R(x, y), d = 0; for (int k = 0; k < 4; k++) d += P[(y * w + x) * 4 + k] - F(r, k);
                if (!inBand(x, y)) { rs += d * d; rn++; } else { delta[y * w + x] = (float)d; if (d > dmax) dmax = (float)d; }
            }
        Console.WriteLine(string.Format("bant disi RMS fark: {0:0.0000}  yazi max fark: {1:0.000}", Math.Sqrt(rs / rn), dmax));
        // yazı mürekkep kutusu ve rengi
        int ix0 = w, iy0 = h, ix1 = -1, iy1 = -1; var ats = new List<double>(); double cr = 0, cg = 0, cb = 0; int cn = 0;
        for (int y = by0; y < by1; y++) for (int x = bx0; x < bx1; x++)
            {
                float d = delta[y * w + x];
                if (d > dmax * 0.3) { if (x < ix0) ix0 = x; if (x > ix1) ix1 = x; if (y < iy0) iy0 = y; if (y > iy1) iy1 = y; }
                if (d > dmax * 0.75)
                {
                    double r = R(x, y); int o = (y * w + x) * 4; double am = F(r, 3);
                    double at = (P[o + 3] - am) / Math.Max(1e-4, 1 - am); if (at < 0.02) continue; ats.Add(at);
                    cr += (P[o] - F(r, 0) * (1 - at)) / at; cg += (P[o + 1] - F(r, 1) * (1 - at)) / at; cb += (P[o + 2] - F(r, 2) * (1 - at)) / at; cn++;
                }
            }
        ats.Sort(); double aT = ats[ats.Count / 2]; cr /= cn; cg /= cn; cb /= cn;
        Func<double, byte> B8 = v => (byte)Math.Max(0, Math.Min(255, Math.Round(v * 255)));
        Console.WriteLine(string.Format("yazi kutusu {0},{1}-{2},{3}  renk {4},{5},{6} alfa {7:0.00}", ix0, iy0, ix1, iy1, B8(cr), B8(cg), B8(cb), aT));
        // master: yazısız elips
        int W = (int)Math.Round(w * M), H = (int)Math.Round(h * M);
        var O = new double[W * H * 4];
        for (int Y = 0; Y < H; Y++) for (int X = 0; X < W; X++)
            {
                double r = R((X + 0.5) / M - 0.5, (Y + 0.5) / M - 0.5);
                for (int k = 0; k < 4; k++) O[(Y * W + X) * 4 + k] = F(r, k);
            }
        // yeni yazı
        var gt = new System.Windows.Media.GlyphTypeface(new Uri(Path.GetFullPath(otf)));
        double capPx = (iy1 - iy0 + 1) * M, em = capPx / gt.CapsHeight;
        Func<double, System.Windows.Media.GeometryGroup> build = e =>
        {
            var grp = new System.Windows.Media.GeometryGroup(); double x = 0;
            foreach (char ch in text)
            {
                double adv;
                if (ch == ' ') { x += gt.AdvanceWidths[gt.CharacterToGlyphMap[' ']] * e * 1.4; continue; }
                var geo = CharGeo(gt, ch, e, x, out adv); if (geo != null) grp.Children.Add(geo); x += adv + e * 0.04;
            }
            return grp;
        };
        var path = build(em);
        double maxW = (ix1 - ix0 + 1) * M * 1.12;
        while (path.Bounds.Width > maxW) { em *= 0.98; path = build(em); }
        var bnd = path.Bounds;
        double cxT = (ix0 + ix1 + 1) / 2.0 * M;
        double dxT = cxT - bnd.Width / 2 - bnd.Left;
        double dyT = (iy1 + 1) * M - gt.Baseline * em; // taban çizgisi orijinal yazının altına
        path.Transform = new System.Windows.Media.TranslateTransform(dxT, dyT);
        var dv = new System.Windows.Media.DrawingVisual();
        using (var dc = dv.RenderOpen())
        {
            // orijinal yazı kalın: kenar çizgisiyle kalınlaştır (ELIPS_KALIN ortam değişkeni, em oranı)
            double kal = 0.035; var ks = Environment.GetEnvironmentVariable("ELIPS_KALIN");
            if (!string.IsNullOrEmpty(ks)) kal = double.Parse(ks, System.Globalization.CultureInfo.InvariantCulture);
            var br = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromArgb(255, B8(cr), B8(cg), B8(cb)));
            dc.PushOpacity(aT);
            dc.DrawGeometry(br, kal > 0 ? new System.Windows.Media.Pen(br, em * kal) { LineJoin = System.Windows.Media.PenLineJoin.Round } : null, path);
            dc.Pop();
        }
        var rtb = new System.Windows.Media.Imaging.RenderTargetBitmap(W, H, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
        rtb.Render(dv);
        var tb = new byte[W * H * 4]; rtb.CopyPixels(tb, W * 4, 0);
        using (var outb = new Bitmap(W, H, PixelFormat.Format32bppArgb))
        {
            var d = outb.LockBits(new Rectangle(0, 0, W, H), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
            var ob = new byte[d.Stride * H];
            for (int i = 0; i < W * H; i++)
            {
                double ta = tb[i * 4 + 3] / 255.0;
                double r = tb[i * 4 + 2] / 255.0 + O[i * 4] * (1 - ta), g = tb[i * 4 + 1] / 255.0 + O[i * 4 + 1] * (1 - ta),
                       b = tb[i * 4] / 255.0 + O[i * 4 + 2] * (1 - ta), A = ta + O[i * 4 + 3] * (1 - ta);
                int s = (i / W) * d.Stride + (i % W) * 4;
                if (A < 1e-5) { ob[s] = ob[s + 1] = ob[s + 2] = ob[s + 3] = 0; continue; }
                ob[s + 2] = B8(r / A); ob[s + 1] = B8(g / A); ob[s] = B8(b / A); ob[s + 3] = B8(A);
            }
            System.Runtime.InteropServices.Marshal.Copy(ob, 0, d.Scan0, ob.Length);
            outb.UnlockBits(d);
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outMaster)));
            outb.Save(outMaster, ImageFormat.Png);
        }
    }

    static void Imza(string src, string outp, string text, string otf, double k)
    {
        int w, h; var P = ReadPremul(src, out w, out h);
        // mürekkep kutusu ve rengi
        int x0 = w, y0 = h, x1 = -1, y1 = -1; double r = 0, g = 0, b = 0, n = 0; float amax = 0;
        double kr = 0, kg = 0, kb = 0, kn = 0;
        for (int i = 0; i < w * h; i++) amax = Math.Max(amax, P[i * 4 + 3]);
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
            {
                int o = (y * w + x) * 4; float A = P[o + 3];
                if (A > amax * 0.3f) { if (x < x0) x0 = x; if (x > x1) x1 = x; if (y < y0) y0 = y; if (y > y1) y1 = y; }
                if (A > amax * 0.8f) { r += P[o] / A; g += P[o + 1] / A; b += P[o + 2] / A; n++; }
                if (A > amax * 0.15f && A < amax * 0.55f) { kr += P[o] / A; kg += P[o + 1] / A; kb += P[o + 2] / A; kn++; }
            }
        r /= n; g /= n; b /= n;
        if (kn > 0) { kr /= kn; kg /= kn; kb /= kn; } else { kr = r * 0.6; kg = g * 0.6; kb = b * 0.6; }
        Console.WriteLine(string.Format("kenar rengi {0:0},{1:0},{2:0}", kr * 255, kg * 255, kb * 255));
        Console.WriteLine("en yuksek alfa: " + amax);
        Console.WriteLine(string.Format("yazi kutusu {0},{1}-{2},{3} renk {4:0},{5:0},{6:0}", x0, y0, x1, y1, r * 255, g * 255, b * 255));
        // orijinal yazıyı küçült (yüksek kaliteli), dikey ortasını koru
        Bitmap small;
        using (var orig = Load(src))
        {
            int sw = (int)Math.Round(w * k), sh = (int)Math.Round(h * k);
            small = new Bitmap(sw, sh, PixelFormat.Format32bppPArgb);
            using (var gg = Graphics.FromImage(small))
            {
                gg.Clear(Color.Transparent); gg.CompositingMode = CompositingMode.SourceCopy;
                gg.InterpolationMode = InterpolationMode.HighQualityBicubic; gg.PixelOffsetMode = PixelOffsetMode.HighQuality;
                gg.DrawImage(orig, new Rectangle(0, 0, sw, sh), 0, 0, w, h, GraphicsUnit.Pixel);
            }
        }
        // ek yazı: aynı büyük harf yüksekliği ve harf aralığı (orijinal geniş aralıklı)
        var gt = new System.Windows.Media.GlyphTypeface(new Uri(Path.GetFullPath(otf)));
        double capPx = (y1 - y0 + 1) * k * 0.70; // © işareti ve harfler; büyük harf ≈ kutunun %80'i
        double em = capPx / gt.CapsHeight, track = em * 0.22;
        var grp = new System.Windows.Media.GeometryGroup(); double cx = 0;
        foreach (char ch in text)
        {
            double adv;
            if (ch == ' ') { cx += gt.AdvanceWidths[gt.CharacterToGlyphMap[' ']] * em + track; continue; }
            var geo = CharGeo(gt, ch, em, cx, out adv); if (geo != null) grp.Children.Add(geo); cx += adv + track;
        }
        var tb = grp.Bounds;
        double gap = em * 1.6;
        double smallInkW = (x1 - x0 + 1) * k, total = smallInkW + gap + tb.Width;
        if (total > w - 4) throw new Exception("sigmiyor: " + total + " > " + w);
        double startX = (w - total) / 2.0;                 // tüm satır ortada
        double smallX = startX - x0 * k;                   // küçültülmüş görselin sol kenarı
        double smallY = (y0 + y1 + 1) / 2.0 * (1 - k);    // yazının dikey merkezi aynı kalsın
        double textX = startX + smallInkW + gap - tb.Left;
        double baseY = ((y0 + y1 + 1) / 2.0) + capPx / 2.0;   // büyük harfler orijinal yazının dikey ortasına
        double textY = baseY - gt.Baseline * em;
        grp.Transform = new System.Windows.Media.TranslateTransform(textX, textY);
        // ayraç noktası
        var dot = new System.Windows.Media.EllipseGeometry(new System.Windows.Point(startX + smallInkW + gap / 2, baseY - capPx / 2), em * 0.06, em * 0.06);
        var dv = new System.Windows.Media.DrawingVisual();
        using (var dc = dv.RenderOpen())
        {
            var br = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb((byte)Math.Round(r * 255), (byte)Math.Round(g * 255), (byte)Math.Round(b * 255)));
            dc.PushOpacity(amax);
            var kbr = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb((byte)Math.Round(kr * 255), (byte)Math.Round(kg * 255), (byte)Math.Round(kb * 255)));
            double kw = Environment.GetEnvironmentVariable("IMZA_KONTUR") != null ? double.Parse(Environment.GetEnvironmentVariable("IMZA_KONTUR"), System.Globalization.CultureInfo.InvariantCulture) : 0;
            if (kw > 0)
            {
                double ko = Environment.GetEnvironmentVariable("IMZA_KONTUR_OPAK") != null ? double.Parse(Environment.GetEnvironmentVariable("IMZA_KONTUR_OPAK"), System.Globalization.CultureInfo.InvariantCulture) : 0.5;
                for (int kk = 3; kk >= 1; kk--) { var kp = new System.Windows.Media.Pen(kbr, em * kw * kk / 3) { LineJoin = System.Windows.Media.PenLineJoin.Round }; dc.PushOpacity(ko); dc.DrawGeometry(null, kp, grp); dc.DrawGeometry(null, kp, dot); dc.Pop(); }
            }
            dc.DrawGeometry(br, new System.Windows.Media.Pen(br, em * (Environment.GetEnvironmentVariable("IMZA_KALIN") != null ? double.Parse(Environment.GetEnvironmentVariable("IMZA_KALIN"), System.Globalization.CultureInfo.InvariantCulture) : 0.025)), grp);
            dc.DrawGeometry(br, null, dot);
            dc.Pop();
        }
        var rtb = new System.Windows.Media.Imaging.RenderTargetBitmap(w, h, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
        rtb.Render(dv);
        var txt = new byte[w * h * 4]; rtb.CopyPixels(txt, w * 4, 0);
        using (var outb = new Bitmap(w, h, PixelFormat.Format32bppPArgb))
        {
            using (var gg = Graphics.FromImage(outb))
            {
                gg.Clear(Color.Transparent); gg.InterpolationMode = InterpolationMode.HighQualityBicubic; gg.PixelOffsetMode = PixelOffsetMode.HighQuality;
                gg.DrawImage(small, (float)smallX, (float)smallY, small.Width, small.Height);
            }
            var d = outb.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadWrite, PixelFormat.Format32bppPArgb);
            var ob = new byte[d.Stride * h]; System.Runtime.InteropServices.Marshal.Copy(d.Scan0, ob, 0, ob.Length);
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
                {
                    int s = y * d.Stride + x * 4, t = (y * w + x) * 4; double ta = txt[t + 3] / 255.0;
                    for (int c = 0; c < 4; c++) ob[s + c] = (byte)Math.Min(255, Math.Round(txt[t + c] + ob[s + c] * (1 - ta)));
                }
            System.Runtime.InteropServices.Marshal.Copy(ob, 0, d.Scan0, ob.Length);
            outb.UnlockBits(d);
            using (var fin = new Bitmap(outb)) fin.Save(outp, ImageFormat.Png);
        }
        small.Dispose();
    }

    static bool HasAlpha(Bitmap b)
    {
        var d = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        try
        {
            var buf = new byte[d.Stride * b.Height];
            System.Runtime.InteropServices.Marshal.Copy(d.Scan0, buf, 0, buf.Length);
            for (int y = 0; y < b.Height; y++)
                for (int x = 0; x < b.Width; x++)
                    if (buf[y * d.Stride + x * 4 + 3] < 255) return true;
            return false;
        }
        finally { b.UnlockBits(d); }
    }

    static void Produce(string eklerDir, double masterScale, string masterPng)
    {
        string name = Path.GetFileNameWithoutExtension(masterPng);
        string tmp = Path.Combine(Path.GetTempPath(), "fsn_gorsel");
        Directory.CreateDirectory(tmp);
        using (var master = Load(masterPng))
        {
            bool alpha = HasAlpha(master);
            double w1920 = master.Width / masterScale, h1920 = master.Height / masterScale;
            foreach (var kv in Res)
            {
                int W = (int)Math.Round(w1920 * kv.Value, MidpointRounding.AwayFromZero);
                int H = (int)Math.Round(h1920 * kv.Value, MidpointRounding.AwayFromZero);
                if (!string.IsNullOrEmpty(RefRoot))
                {
                    string rf = Path.Combine(Path.Combine(RefRoot, kv.Key), name + ".webp");
                    if (File.Exists(rf))
                    {
                        var p = new System.Diagnostics.Process();
                        p.StartInfo = new System.Diagnostics.ProcessStartInfo("ffprobe", "-v error -show_entries stream=width,height -of csv=p=0 \"" + rf + "\"") { UseShellExecute = false, RedirectStandardOutput = true, CreateNoWindow = true };
                        p.Start(); string o = p.StandardOutput.ReadToEnd().Trim(); p.WaitForExit();
                        var sp = o.Split(','); if (sp.Length >= 2) { W = int.Parse(sp[0]); H = int.Parse(sp[1].Split('\n')[0].Trim()); }
                    }
                }
                string png = Path.Combine(tmp, kv.Key + "_" + name + ".png");
                using (var dst = new Bitmap(W, H, PixelFormat.Format32bppPArgb))
                {
                    using (var g = Graphics.FromImage(dst))
                    using (var ia = new ImageAttributes())
                    {
                        ia.SetWrapMode(WrapMode.TileFlipXY); // kenarlarda koyu çizgi olmasın
                        g.Clear(Color.Transparent);
                        g.CompositingMode = CompositingMode.SourceCopy;
                        g.CompositingQuality = CompositingQuality.HighQuality;
                        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                        g.SmoothingMode = SmoothingMode.HighQuality;
                        if (W == master.Width && H == master.Height)
                            g.DrawImageUnscaled(master, 0, 0);
                        else
                            g.DrawImage(master, new Rectangle(0, 0, W, H), 0, 0, master.Width, master.Height, GraphicsUnit.Pixel, ia);
                    }
                    using (var outb = new Bitmap(dst)) outb.Save(png, ImageFormat.Png);
                }
                string outDir = Path.Combine(eklerDir, kv.Key);
                Directory.CreateDirectory(outDir);
                string webp = Path.Combine(outDir, name + ".webp");
                // Hepsi kayıpsız: hiçbir sıkıştırma bozulması olmasın.
                // (Not: bu ffmpeg sürümünde "-quality" yok sayılıyor; kayıplı gerekirse "-q:v" kullanılmalı.)
                string codec = "-c:v libwebp -lossless 1 -compression_level 6 -q:v 100 -pix_fmt " + (alpha ? "bgra" : "bgra");
                Run("ffmpeg", "-y -v error -i \"" + png + "\" " + codec + " \"" + webp + "\"");
                File.Delete(png);
                Console.WriteLine(string.Format("{0,-16} {1,5}x{2,-5} {3,9:N0} B  {4}", kv.Key, W, H, new FileInfo(webp).Length, name));
            }
        }
    }

    static void Run(string exe, string args)
    {
        var psi = new ProcessStartInfo(exe, args) { UseShellExecute = false, RedirectStandardError = true, CreateNoWindow = true };
        using (var p = Process.Start(psi))
        {
            string err = p.StandardError.ReadToEnd();
            p.WaitForExit();
            if (p.ExitCode != 0) throw new Exception(exe + " basarisiz: " + err);
        }
    }
}
