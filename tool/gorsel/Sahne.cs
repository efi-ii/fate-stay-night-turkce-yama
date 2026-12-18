// sahne.exe — Sahne içi görsellerdeki İngilizce yazıyı silip Türkçesini çizer (tarif dosyasıyla).
//
//  sahne kutu <görsel> x y w h <kosul> <esik> [bosluk]   Yazı kümelerinin kutularını 1920 biriminde yazar
//  sahne uygula <tarif.txt> <kaynakKlasoru> <cikisKlasoru> [yalniz-ad]
//  sahne onizle <görsel> <cikti.png> [x y w h]           Saydamı lacivert zeminle gösterir (1920 birimi)
//
// Tarif dosyası: "== ad" ile görsel başlar (kaynak: <kaynakKlasoru>\ad.webp|png).
// Koordinatlar her zaman 1920x1440 düzeyindedir; kaynak 3200 ise otomatik ölçeklenir.
//  dolgu x y w h #rrggbb[aa]
//  dikey x y w h               Her sütunu üst/alt komşudan doğrusal doldurur
//  yatay x y w h               Her satırı sol/sağ komşudan doğrusal doldurur
//  maske x y w h kosul esik genis      kosul: parlak|koyu|renk:#rrggbb|fark|opak|kirmizi
//                                      (genis: maskeyi büyütme, 1920 px). Maske difüzyonla doldurulur.
//  seffaf x y w h              Alfa = 0
//  rgbsifir x y w h            RGB = 0 (alfa korunur)
//  kopyala sx sy w h dx dy
//  cizgi x1 y1 x2 y2 kalinlik #rrggbb[aa]
//  yaz x y w h | metin | anahtar=deger ...
//     font=Garamond boyut=40 renk=#ffffff renk2=#.. (dikey degrade) hiz=sol|orta|sag dsatir=orta|ust|alt
//     dikey=0|1 (90° saat yönü) aci=derece kalin=0|1 egik=0|1 kontur=#rgb:kalinlik parilti=#rgb:yaricap:alfa
//     golge=#rgb[aa]:dx:dy satir=1.15 (çok satır için "\n") harf=0 (harf aralığı, em oranı)
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;

class Img
{
    public int W, H; public float[] R, G, B, A; // premultiplied 0..1
    public Img(int w, int h) { W = w; H = h; R = new float[w * h]; G = new float[w * h]; B = new float[w * h]; A = new float[w * h]; }
    public static Img FromBitmap(Bitmap b)
    {
        var im = new Img(b.Width, b.Height);
        var d = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        var buf = new byte[d.Stride * b.Height]; Marshal.Copy(d.Scan0, buf, 0, buf.Length); b.UnlockBits(d);
        for (int y = 0; y < b.Height; y++) for (int x = 0; x < b.Width; x++)
            {
                int o = y * d.Stride + x * 4, i = y * b.Width + x; float a = buf[o + 3] / 255f;
                im.A[i] = a; im.B[i] = buf[o] / 255f * a; im.G[i] = buf[o + 1] / 255f * a; im.R[i] = buf[o + 2] / 255f * a;
            }
        return im;
    }
    public Bitmap ToBitmap()
    {
        var b = new Bitmap(W, H, PixelFormat.Format32bppArgb);
        var d = b.LockBits(new Rectangle(0, 0, W, H), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
        var buf = new byte[d.Stride * H];
        for (int y = 0; y < H; y++) for (int x = 0; x < W; x++)
            {
                int o = y * d.Stride + x * 4, i = y * W + x; float a = A[i];
                buf[o + 3] = C(a);
                if (a > 1e-4f) { buf[o + 2] = C(R[i] / a); buf[o + 1] = C(G[i] / a); buf[o] = C(B[i] / a); }
            }
        Marshal.Copy(buf, 0, d.Scan0, buf.Length); b.UnlockBits(d); return b;
    }
    static byte C(float v) { return (byte)Math.Max(0, Math.Min(255, (int)Math.Round(v * 255))); }
    // straight (unpremultiplied) color at i
    public void Get(int i, out float r, out float g, out float bb, out float a)
    { a = A[i]; if (a > 1e-4f) { r = R[i] / a; g = G[i] / a; bb = B[i] / a; } else { r = g = bb = 0; } }
}

static class Sahne
{
    static CultureInfo IC = CultureInfo.InvariantCulture;

    static int Main(string[] a)
    {
        try
        {
            switch (a.Length > 0 ? a[0] : "")
            {
                case "kutu": Kutu(a); return 0;
                case "uygula": Uygula(a[1], a[2], a[3], a.Length > 4 ? a[4] : null); return 0;
                case "onizle": Onizle(a); return 0;
                default: Console.WriteLine("sahne kutu | uygula | onizle"); return 1;
            }
        }
        catch (Exception ex) { Console.Error.WriteLine("HATA: " + ex); return 2; }
    }

    static Bitmap LoadAny(string p)
    {
        if (p.EndsWith(".webp", StringComparison.OrdinalIgnoreCase))
        {
            string tmp = Path.Combine(Path.GetTempPath(), "sahne_" + Guid.NewGuid().ToString("N") + ".png");
            var psi = new System.Diagnostics.ProcessStartInfo("ffmpeg", "-v error -y -i \"" + p + "\" -pix_fmt rgba \"" + tmp + "\"") { UseShellExecute = false, CreateNoWindow = true };
            using (var pr = System.Diagnostics.Process.Start(psi)) pr.WaitForExit();
            Bitmap c;
            using (var b = new Bitmap(tmp)) c = new Bitmap(b);
            try { File.Delete(tmp); } catch { }
            return c;
        }
        using (var b = new Bitmap(p)) return new Bitmap(b);
    }

    // ölçek: kaynağın 1920 düzeyine oranı (genişlik oranından; dar görsellerde genişlik bilinmediği için çağıran verir)
    static double Olcek(int w, int h, string name, string srcDir)
    {
        // Aynı adın 1920 sürümü yanında varsa ondan hesapla
        string p1920 = Path.Combine(Path.GetDirectoryName(srcDir.TrimEnd('\\')), "images-hd_1920", name + ".webp");
        if (srcDir.TrimEnd('\\').EndsWith("images-hd_3200") && File.Exists(p1920))
        {
            var sz = ProbeSize(p1920);
            return (double)w / sz.Width;
        }
        return 1.0;
    }

    static Size ProbeSize(string p)
    {
        var psi = new System.Diagnostics.ProcessStartInfo("ffprobe", "-v error -select_streams v -show_entries stream=width,height -of csv=p=0 \"" + p + "\"") { UseShellExecute = false, RedirectStandardOutput = true, CreateNoWindow = true };
        using (var pr = System.Diagnostics.Process.Start(psi))
        {
            var s = pr.StandardOutput.ReadToEnd().Trim().Split(',');
            pr.WaitForExit();
            return new Size(int.Parse(s[0]), int.Parse(s[1]));
        }
    }

    // ------------------------------------------------------------------ kutu
    static void Kutu(string[] a)
    {
        string path = a[1];
        var bmp = LoadAny(path); var im = Img.FromBitmap(bmp);
        double s = 1;
        if (a.Length > 9) s = double.Parse(a[9], IC);
        int x = (int)(F(a[2]) * s), y = (int)(F(a[3]) * s), w = (int)(F(a[4]) * s), h = (int)(F(a[5]) * s);
        string kosul = a[6]; float esik = F(a[7]); int gap = (int)((a.Length > 8 ? F(a[8]) : 12) * s);
        var mask = Mask(im, x, y, w, h, kosul, esik);
        // satır/küme: maskeyi gap kadar genişletip bağlı bileşenler
        var dil = Dilate(mask, im.W, im.H, gap);
        var lab = new int[im.W * im.H]; int n = 0;
        var boxes = new List<int[]>();
        for (int i = 0; i < lab.Length; i++)
        {
            if (!dil[i] || lab[i] != 0) continue;
            n++; int x0 = int.MaxValue, y0 = int.MaxValue, x1 = -1, y1 = -1, cnt = 0;
            var st = new Stack<int>(); st.Push(i); lab[i] = n;
            while (st.Count > 0)
            {
                int k = st.Pop(); int kx = k % im.W, ky = k / im.W;
                if (mask[k]) { cnt++; if (kx < x0) x0 = kx; if (ky < y0) y0 = ky; if (kx > x1) x1 = kx; if (ky > y1) y1 = ky; }
                foreach (int nb in new[] { k - 1, k + 1, k - im.W, k + im.W })
                {
                    if (nb < 0 || nb >= lab.Length) continue;
                    if (Math.Abs(nb % im.W - kx) > 1) continue;
                    if (dil[nb] && lab[nb] == 0) { lab[nb] = n; st.Push(nb); }
                }
            }
            if (cnt > 0) boxes.Add(new[] { x0, y0, x1 + 1, y1 + 1, cnt });
        }
        foreach (var b in boxes.OrderBy(b => b[1]).ThenBy(b => b[0]))
            Console.WriteLine(string.Format(IC, "{0,7:0.0} {1,7:0.0} {2,7:0.0} {3,7:0.0}   ({4} px)", b[0] / s, b[1] / s, (b[2] - b[0]) / s, (b[3] - b[1]) / s, b[4]));
    }

    static bool[] sonMaske;
    static float F(string s) { return float.Parse(s, IC); }

    static bool[] Mask(Img im, int x, int y, int w, int h, string kosul, float esik)
    {
        var m = new bool[im.W * im.H];
        Color rc = Color.Empty;
        if (kosul.StartsWith("renk:")) rc = Hex(kosul.Substring(5));
        float[] estR = null, estG = null, estB = null;
        if (kosul == "fark")
        {
            // dikey doğrusal tahmin ile fark
            estR = new float[w * h]; estG = new float[w * h]; estB = new float[w * h];
            for (int xx = 0; xx < w; xx++)
            {
                int cx = Cl(x + xx, im.W);
                int it = Cl(y - 1, im.H) * im.W + cx, ib = Cl(y + h, im.H) * im.W + cx;
                for (int yy = 0; yy < h; yy++)
                {
                    float t = (yy + 1f) / (h + 1f);
                    estR[yy * w + xx] = im.R[it] * (1 - t) + im.R[ib] * t;
                    estG[yy * w + xx] = im.G[it] * (1 - t) + im.G[ib] * t;
                    estB[yy * w + xx] = im.B[it] * (1 - t) + im.B[ib] * t;
                }
            }
        }
        for (int yy = 0; yy < h; yy++)
            for (int xx = 0; xx < w; xx++)
            {
                int px = x + xx, py = y + yy; if (px < 0 || py < 0 || px >= im.W || py >= im.H) continue;
                int i = py * im.W + px; float r, g, b, al; im.Get(i, out r, out g, out b, out al);
                float lum = (0.299f * r + 0.587f * g + 0.114f * b) * 255f;
                bool on = false;
                switch (kosul)
                {
                    case "parlak": on = al > 0.05f && lum > esik; break;
                    case "koyu": on = al > 0.05f && lum < esik; break;
                    case "opak": on = al * 255 > esik; break;
                    case "kirmizi": on = al > 0.05f && (r - Math.Max(g, b)) * 255 > esik; break;
                    case "fark":
                        {
                            int k = yy * w + xx;
                            float d = Math.Abs(im.R[i] - estR[k]) + Math.Abs(im.G[i] - estG[k]) + Math.Abs(im.B[i] - estB[k]);
                            on = d * 255 > esik; break;
                        }
                    default:
                        if (kosul.StartsWith("renk:"))
                        {
                            float d = Math.Abs(r * 255 - rc.R) + Math.Abs(g * 255 - rc.G) + Math.Abs(b * 255 - rc.B);
                            on = al > 0.05f && d < esik;
                        }
                        else throw new Exception("bilinmeyen kosul " + kosul);
                        break;
                }
                m[i] = on;
            }
        return m;
    }

    static int Cl(int v, int n) { return Math.Max(0, Math.Min(n - 1, v)); }

    static bool[] Dilate(bool[] m, int W, int H, int r)
    {
        if (r <= 0) return (bool[])m.Clone();
        // ayrık: önce yatay sonra dikey (kare çekirdek)
        var t = new bool[m.Length]; var o = new bool[m.Length];
        for (int y = 0; y < H; y++)
        {
            int last = -100000;
            for (int x = 0; x < W; x++) { if (m[y * W + x]) last = x; if (x - last <= r) t[y * W + x] = true; }
            last = 100000;
            for (int x = W - 1; x >= 0; x--) { if (m[y * W + x]) last = x; if (last - x <= r) t[y * W + x] = true; }
        }
        for (int x = 0; x < W; x++)
        {
            int last = -100000;
            for (int y = 0; y < H; y++) { if (t[y * W + x]) last = y; if (y - last <= r) o[y * W + x] = true; }
            last = 100000;
            for (int y = H - 1; y >= 0; y--) { if (t[y * W + x]) last = y; if (last - y <= r) o[y * W + x] = true; }
        }
        return o;
    }

    static Color Hex(string s)
    {
        s = s.TrimStart('#');
        int r = Convert.ToInt32(s.Substring(0, 2), 16), g = Convert.ToInt32(s.Substring(2, 2), 16), b = Convert.ToInt32(s.Substring(4, 2), 16);
        int al = s.Length >= 8 ? Convert.ToInt32(s.Substring(6, 2), 16) : 255;
        return Color.FromArgb(al, r, g, b);
    }

    // ------------------------------------------------------------------ doldurma
    static void Fill(Img im, bool[] m, int iters)
    {
        int x0 = im.W, y0 = im.H, x1 = -1, y1 = -1;
        for (int i = 0; i < m.Length; i++) if (m[i]) { int x = i % im.W, y = i / im.W; if (x < x0) x0 = x; if (y < y0) y0 = y; if (x > x1) x1 = x; if (y > y1) y1 = y; }
        if (x1 < 0) return;
        // başlangıç: dikey doğrusal (sütunda en yakın maskesiz üst/alt)
        for (int x = x0; x <= x1; x++)
        {
            int y = y0;
            while (y <= y1)
            {
                if (!m[y * im.W + x]) { y++; continue; }
                int ys = y; while (y <= y1 && m[y * im.W + x]) y++;
                int ye = y - 1;
                int it = ys - 1 >= 0 ? (ys - 1) * im.W + x : -1, ib = ye + 1 < im.H ? (ye + 1) * im.W + x : -1;
                if (it < 0) it = ib; if (ib < 0) ib = it; if (it < 0) continue;
                for (int yy = ys; yy <= ye; yy++)
                {
                    float t = (yy - ys + 1f) / (ye - ys + 2f); int i = yy * im.W + x;
                    im.R[i] = im.R[it] * (1 - t) + im.R[ib] * t; im.G[i] = im.G[it] * (1 - t) + im.G[ib] * t;
                    im.B[i] = im.B[it] * (1 - t) + im.B[ib] * t; im.A[i] = im.A[it] * (1 - t) + im.A[ib] * t;
                }
            }
        }
        var idx = new List<int>();
        for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) if (m[y * im.W + x]) idx.Add(y * im.W + x);
        for (int k = 0; k < iters; k++)
        {
            foreach (int i in idx)
            {
                int x = i % im.W, y = i / im.W; float r = 0, g = 0, b = 0, al = 0; int n = 0;
                if (x > 0) { Add(im, i - 1, ref r, ref g, ref b, ref al); n++; }
                if (x < im.W - 1) { Add(im, i + 1, ref r, ref g, ref b, ref al); n++; }
                if (y > 0) { Add(im, i - im.W, ref r, ref g, ref b, ref al); n++; }
                if (y < im.H - 1) { Add(im, i + im.W, ref r, ref g, ref b, ref al); n++; }
                im.R[i] = r / n; im.G[i] = g / n; im.B[i] = b / n; im.A[i] = al / n;
            }
        }
    }
    static void Add(Img im, int j, ref float r, ref float g, ref float b, ref float a) { r += im.R[j]; g += im.G[j]; b += im.B[j]; a += im.A[j]; }

    // ------------------------------------------------------------------ uygula
    static void Uygula(string tarif, string srcDir, string outDir, string only)
    {
        Directory.CreateDirectory(outDir);
        var lines = File.ReadAllLines(tarif, System.Text.Encoding.UTF8);
        Img im = null; string name = null; double S = 1; Bitmap work = null;
        Action flush = () =>
        {
            if (im == null) return;
            using (var b = im.ToBitmap()) b.Save(Path.Combine(outDir, name + ".png"), ImageFormat.Png);
            Console.WriteLine("yazildi: " + name + string.Format(IC, "  ({0}x{1}, olcek {2:0.###})", im.W, im.H, S));
            im = null;
        };
        foreach (var raw in lines)
        {
            string ln = raw.Trim();
            if (ln.Length == 0 || ln.StartsWith("#")) continue;
            if (ln.StartsWith("=="))
            {
                flush(); sonMaske = null;
                name = ln.Substring(2).Trim();
                if (only != null && only != name) { name = null; continue; }
                string p = Path.Combine(srcDir, name + ".webp"); if (!File.Exists(p)) p = Path.Combine(srcDir, name + ".png");
                using (var b = LoadAny(p)) { im = Img.FromBitmap(b); S = Olcek(b.Width, b.Height, name, srcDir); }
                continue;
            }
            if (im == null) continue;
            string cmd = ln.Split(' ')[0];
            if (cmd == "yaz") { Yaz(im, ln, S); continue; }
            var t = ln.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            Func<int, int> P = k => (int)Math.Round(F(t[k]) * S);
            switch (cmd)
            {
                case "dolgu":
                    {
                        var c = Hex(t[5]); float al = c.A / 255f;
                        Rect(im, P(1), P(2), P(3), P(4), i => { im.A[i] = al; im.R[i] = c.R / 255f * al; im.G[i] = c.G / 255f * al; im.B[i] = c.B / 255f * al; });
                        break;
                    }
                case "tuval":
                    {
                        // tuval w h : tuvali (sol-üst sabit) yeniden boyutlandır; yeni alan saydam
                        int nw = (int)Math.Round(F(t[1]) * S), nh = (int)Math.Round(F(t[2]) * S);
                        var ni = new Img(nw, nh);
                        for (int yy = 0; yy < Math.Min(nh, im.H); yy++)
                            for (int xx = 0; xx < Math.Min(nw, im.W); xx++)
                            { int a0 = yy * im.W + xx, b0 = yy * nw + xx; ni.R[b0] = im.R[a0]; ni.G[b0] = im.G[a0]; ni.B[b0] = im.B[a0]; ni.A[b0] = im.A[a0]; }
                        im = ni;
                    }
                    break;
                case "seffaf": Rect(im, P(1), P(2), P(3), P(4), i => { im.A[i] = im.R[i] = im.G[i] = im.B[i] = 0; }); break;
                case "rgbsifir": Rect(im, P(1), P(2), P(3), P(4), i => { im.R[i] = im.G[i] = im.B[i] = 0; }); break;
                case "dikey":
                case "yatay":
                    {
                        int x = P(1), y = P(2), w = P(3), h = P(4);
                        var m = new bool[im.W * im.H];
                        Rect(im, x, y, w, h, i => m[i] = true);
                        if (cmd == "dikey") Fill(im, m, 0);
                        else
                        {
                            for (int yy = Math.Max(0, y); yy < Math.Min(im.H, y + h); yy++)
                            {
                                int il = yy * im.W + Cl(x - 1, im.W), ir = yy * im.W + Cl(x + w, im.W);
                                for (int xx = Math.Max(0, x); xx < Math.Min(im.W, x + w); xx++)
                                {
                                    float tt = (xx - x + 1f) / (w + 1f); int i = yy * im.W + xx;
                                    im.R[i] = im.R[il] * (1 - tt) + im.R[ir] * tt; im.G[i] = im.G[il] * (1 - tt) + im.G[ir] * tt;
                                    im.B[i] = im.B[il] * (1 - tt) + im.B[ir] * tt; im.A[i] = im.A[il] * (1 - tt) + im.A[ir] * tt;
                                }
                            }
                        }
                        break;
                    }
                case "maske":
                    {
                        var m = Mask(im, P(1), P(2), P(3), P(4), t[5], F(t[6]));
                        int g = t.Length > 7 ? (int)Math.Round(F(t[7]) * S) : 2;
                        m = Dilate(m, im.W, im.H, g);
                        int iters = t.Length > 8 ? int.Parse(t[8]) : 300;
                        Fill(im, m, iters);
                        sonMaske = m;
                        break;
                    }
                case "doku":
                    {
                        // doku x y w h kx ky kw kh [r]: kaynak bölgenin yüksek frekanslı dokusunu son maskeli piksellere döşer
                        int x = P(1), y = P(2), w = P(3), h = P(4), kx = P(5), ky = P(6), kw = P(7), kh = P(8);
                        int r = t.Length > 9 ? (int)Math.Round(F(t[9]) * S) : (int)Math.Round(4 * S);
                        var hp = new float[3, kw, kh];
                        for (int yy = 0; yy < kh; yy++) for (int xx = 0; xx < kw; xx++)
                            {
                                float sr = 0, sg = 0, sb = 0; int n = 0;
                                for (int dy = -r; dy <= r; dy++) for (int dx = -r; dx <= r; dx++)
                                    {
                                        int j = Cl(ky + yy + dy, im.H) * im.W + Cl(kx + xx + dx, im.W);
                                        sr += im.R[j]; sg += im.G[j]; sb += im.B[j]; n++;
                                    }
                                int i0 = Cl(ky + yy, im.H) * im.W + Cl(kx + xx, im.W);
                                hp[0, xx, yy] = im.R[i0] - sr / n; hp[1, xx, yy] = im.G[i0] - sg / n; hp[2, xx, yy] = im.B[i0] - sb / n;
                            }
                        for (int yy = 0; yy < h; yy++) for (int xx = 0; xx < w; xx++)
                            {
                                int px = x + xx, py = y + yy; if (px < 0 || py < 0 || px >= im.W || py >= im.H) continue;
                                int i = py * im.W + px; if (sonMaske != null && !sonMaske[i]) continue;
                                int u = ((px % kw) + kw) % kw, v = ((py % kh) + kh) % kh; float a = im.A[i];
                                im.R[i] = Math.Max(0, Math.Min(a, im.R[i] + hp[0, u, v] * a));
                                im.G[i] = Math.Max(0, Math.Min(a, im.G[i] + hp[1, u, v] * a));
                                im.B[i] = Math.Max(0, Math.Min(a, im.B[i] + hp[2, u, v] * a));
                            }
                        break;
                    }
                case "taban":
                case "bindir":
                case "ayir":
                case "yama":
                    {
                        Img L;
                        using (var lb = LoadAny(t[1]))
                        using (var rs = new Bitmap(im.W, im.H, PixelFormat.Format32bppArgb))
                        {
                            using (var g = Graphics.FromImage(rs))
                            using (var ia = new ImageAttributes())
                            {
                                ia.SetWrapMode(WrapMode.TileFlipXY);
                                g.Clear(Color.Transparent);
                                g.CompositingMode = CompositingMode.SourceCopy;
                                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                                g.DrawImage(lb, new Rectangle(0, 0, im.W, im.H), 0, 0, lb.Width, lb.Height, GraphicsUnit.Pixel, ia);
                            }
                            L = Img.FromBitmap(rs);
                        }
                        if (cmd == "taban") { im = L; break; }
                        if (cmd == "yama")
                        {
                            int x0 = P(2), y0 = P(3), x1 = x0 + P(4), y1 = y0 + P(5);
                            for (int yy = Math.Max(0, y0); yy < Math.Min(im.H, y1); yy++)
                                for (int xx = Math.Max(0, x0); xx < Math.Min(im.W, x1); xx++)
                                {
                                    int i = yy * im.W + xx; im.R[i] = L.R[i]; im.G[i] = L.G[i]; im.B[i] = L.B[i]; im.A[i] = L.A[i];
                                }
                            break;
                        }
                        if (cmd == "bindir")
                        {
                            for (int i = 0; i < L.A.Length; i++)
                            {
                                float a = L.A[i]; if (a <= 0) continue;
                                im.R[i] = L.R[i] + im.R[i] * (1 - a); im.G[i] = L.G[i] + im.G[i] * (1 - a);
                                im.B[i] = L.B[i] + im.B[i] * (1 - a); im.A[i] = a + im.A[i] * (1 - a);
                            }
                            break;
                        }
                        // ayir: katmanı geri çıkar; alfa >= esik olan yerler difüzyonla doldurulur
                        float es = t.Length > 2 ? F(t[2]) : 0.85f;
                        int gen = t.Length > 3 ? (int)Math.Round(F(t[3]) * S) : 2;
                        var m = new bool[im.W * im.H];
                        for (int i = 0; i < L.A.Length; i++)
                        {
                            float a = L.A[i]; if (a <= 0.004f) continue;
                            if (a >= es) { m[i] = true; continue; }
                            float k = 1 - a;
                            im.R[i] = Math.Max(0, (im.R[i] - L.R[i]) / k); im.G[i] = Math.Max(0, (im.G[i] - L.G[i]) / k);
                            im.B[i] = Math.Max(0, (im.B[i] - L.B[i]) / k); im.A[i] = Math.Min(1, Math.Max(0, (im.A[i] - a) / k));
                            im.R[i] = Math.Min(im.R[i], im.A[i]); im.G[i] = Math.Min(im.G[i], im.A[i]); im.B[i] = Math.Min(im.B[i], im.A[i]);
                        }
                        m = Dilate(m, im.W, im.H, gen);
                        Fill(im, m, t.Length > 4 ? int.Parse(t[4]) : 400);
                        break;
                    }
                case "kopyala":
                    {
                        int sx = P(1), sy = P(2), w = P(3), h = P(4), dx = P(5), dy = P(6);
                        var cp = new float[4, w, h];
                        for (int yy = 0; yy < h; yy++) for (int xx = 0; xx < w; xx++)
                            {
                                int i = Cl(sy + yy, im.H) * im.W + Cl(sx + xx, im.W);
                                cp[0, xx, yy] = im.R[i]; cp[1, xx, yy] = im.G[i]; cp[2, xx, yy] = im.B[i]; cp[3, xx, yy] = im.A[i];
                            }
                        for (int yy = 0; yy < h; yy++) for (int xx = 0; xx < w; xx++)
                            {
                                int px = dx + xx, py = dy + yy; if (px < 0 || py < 0 || px >= im.W || py >= im.H) continue;
                                int i = py * im.W + px; im.R[i] = cp[0, xx, yy]; im.G[i] = cp[1, xx, yy]; im.B[i] = cp[2, xx, yy]; im.A[i] = cp[3, xx, yy];
                            }
                        break;
                    }
                case "cizgi":
                    {
                        var c = Hex(t[6]);
                        Draw(im, g =>
                        {
                            using (var pen = new Pen(c, (float)(F(t[5]) * S)) { StartCap = LineCap.Flat, EndCap = LineCap.Flat })
                                g.DrawLine(pen, (float)(F(t[1]) * S), (float)(F(t[2]) * S), (float)(F(t[3]) * S), (float)(F(t[4]) * S));
                        });
                        break;
                    }
                default: throw new Exception("bilinmeyen komut: " + ln);
            }
        }
        flush();
    }

    static void Rect(Img im, int x, int y, int w, int h, Action<int> f)
    {
        for (int yy = Math.Max(0, y); yy < Math.Min(im.H, y + h); yy++)
            for (int xx = Math.Max(0, x); xx < Math.Min(im.W, x + w); xx++) f(yy * im.W + xx);
    }

    // GDI+ ile çizilen katmanı (premultiplied) mevcut görüntünün üstüne bindirir
    static void Draw(Img im, Action<Graphics> paint)
    {
        using (var layer = new Bitmap(im.W, im.H, PixelFormat.Format32bppArgb))
        {
            using (var g = Graphics.FromImage(layer))
            {
                g.Clear(Color.Transparent);
                g.SmoothingMode = SmoothingMode.HighQuality; g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.CompositingQuality = CompositingQuality.HighQuality;
                paint(g);
            }
            var L = Img.FromBitmap(layer);
            for (int i = 0; i < L.A.Length; i++)
            {
                float a = L.A[i]; if (a <= 0) continue;
                im.R[i] = L.R[i] + im.R[i] * (1 - a); im.G[i] = L.G[i] + im.G[i] * (1 - a);
                im.B[i] = L.B[i] + im.B[i] * (1 - a); im.A[i] = a + im.A[i] * (1 - a);
            }
        }
    }

    static void Yaz(Img im, string ln, double S)
    {
        var parts = ln.Split('|');
        var geo = parts[0].Trim().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        float x = (float)(F(geo[1]) * S), y = (float)(F(geo[2]) * S), w = (float)(F(geo[3]) * S), h = (float)(F(geo[4]) * S);
        string text = parts[1].Trim().Replace("\\n", "\n");
        var o = new Dictionary<string, string>();
        if (parts.Length > 2)
            foreach (var kv in parts[2].Trim().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
            { int e = kv.IndexOf('='); o[kv.Substring(0, e)] = kv.Substring(e + 1).Replace('_', ' '); }
        Func<string, string, string> O = (k, d) => o.ContainsKey(k) ? o[k] : d;
        string font = O("font", "Garamond");
        float size = (float)(F(O("boyut", "40")) * S);
        var col = Hex(O("renk", "#ffffff"));
        Color? col2 = o.ContainsKey("renk2") ? (Color?)Hex(o["renk2"]) : null;
        string hiz = O("hiz", "orta"), dsatir = O("dsatir", "orta");
        bool dikey = O("dikey", "0") == "1";
        float aci = F(O("aci", "0"));
        var style = FontStyle.Regular;
        if (O("kalin", "0") == "1") style |= FontStyle.Bold;
        if (O("egik", "0") == "1") style |= FontStyle.Italic;
        float satir = F(O("satir", "1.2"));
        float harf = F(O("harf", "0"));

        // Yerel koordinat: metin satırları (0,0)'dan, uzunluk ekseni boyunca
        float boxLen = dikey ? h : w, boxThk = dikey ? w : h;
        GraphicsPath path = null; float asc = 0;
        using (var ff = new FontFamily(font))
        {
            for (int tries = 0; tries < 60; tries++)
            {
                path = BuildText(text, ff, style, size, satir, harf, hiz);
                var bb = path.GetBounds();
                if (bb.Width <= boxLen * 1.0001f || size < 4) break;
                size *= 0.97f; path.Dispose();
            }
            asc = size * ff.GetCellAscent(style) / ff.GetEmHeight(style);
        }
        var b = path.GetBounds();
        // hizalama: uzunluk ekseni
        float lx = hiz == "sol" ? -b.Left : hiz == "sag" ? boxLen - b.Right : (boxLen - b.Width) / 2 - b.Left;
        float ly = dsatir == "ust" ? -b.Top : dsatir == "alt" ? boxThk - b.Bottom : (boxThk - b.Height) / 2 - b.Top;
        // taban=Y : ilk satırın taban çizgisi mutlak Y'de (yatay metin)
        if (o.ContainsKey("taban")) ly = (float)(F(o["taban"]) * S) - y - asc;
        // sol=X : ilk karakter hücresi mutlak X'ten başlar (mürekkep değil, hücre)
        if (o.ContainsKey("sol")) lx = (float)(F(o["sol"]) * S) - x;
        var m = new Matrix();
        if (dikey)
        {
            // 90° saat yönü: yerel (u,v) -> (x + w - v, y + u)
            m.Translate(x + w, y); m.Rotate(90); m.Translate(lx, ly);
        }
        else
        {
            m.Translate(x, y);
            if (aci != 0) { m.Translate(w / 2, h / 2); m.Rotate(aci); m.Translate(-w / 2, -h / 2); }
            m.Translate(lx, ly);
        }
        path.Transform(m);

        Draw(im, g =>
        {
            if (o.ContainsKey("parilti"))
            {
                var p = o["parilti"].Split(':'); var gc = Hex(p[0]); float rad = (float)(F(p[1]) * S); int al = p.Length > 2 ? int.Parse(p[2]) : 40;
                int steps = 8;
                for (int k = steps; k >= 1; k--)
                {
                    float wdt = rad * 2 * k / steps;
                    using (var pen = new Pen(Color.FromArgb(Math.Min(255, al * (steps - k + 1) / steps), gc), wdt) { LineJoin = LineJoin.Round })
                        g.DrawPath(pen, path);
                }
            }
            if (o.ContainsKey("golge"))
            {
                var p = o["golge"].Split(':'); var sc = Hex(p[0]);
                using (var sp = (GraphicsPath)path.Clone())
                {
                    var mm = new Matrix(); mm.Translate((float)(F(p[1]) * S), (float)(F(p[2]) * S)); sp.Transform(mm);
                    using (var br = new SolidBrush(sc)) g.FillPath(br, sp);
                    if (o.ContainsKey("kontur"))
                    {
                        var kp = o["kontur"].Split(':');
                        using (var pen = new Pen(sc, (float)(F(kp[1]) * S * 2)) { LineJoin = LineJoin.Round }) g.DrawPath(pen, sp);
                    }
                }
            }
            if (o.ContainsKey("kontur"))
            {
                var p = o["kontur"].Split(':'); var kc = Hex(p[0]);
                using (var pen = new Pen(kc, (float)(F(p[1]) * S * 2)) { LineJoin = LineJoin.Round }) g.DrawPath(pen, path);
            }
            var bb2 = path.GetBounds();
            Brush br2;
            if (col2.HasValue)
            {
                // degrade metin ekseni boyunca "dik" yönde (ekranda yukarıdan aşağı)
                br2 = new LinearGradientBrush(new RectangleF(bb2.X, bb2.Y - 1, Math.Max(1, bb2.Width), bb2.Height + 2), col, col2.Value, dikey ? 0f : 90f);
            }
            else br2 = new SolidBrush(col);
            g.FillPath(br2, path); br2.Dispose();
        });
        path.Dispose();
    }

    static GraphicsPath BuildText(string text, FontFamily ff, FontStyle st, float size, float satir, float harf, string hiz)
    {
        var path = new GraphicsPath();
        var sf = (StringFormat)StringFormat.GenericTypographic.Clone();
        sf.FormatFlags |= StringFormatFlags.NoWrap | StringFormatFlags.MeasureTrailingSpaces;
        var lines = text.Split('\n');
        float lh = size * satir;
        // satır genişliklerini ölç (hizalama için)
        var widths = new float[lines.Length]; var paths = new GraphicsPath[lines.Length];
        for (int i = 0; i < lines.Length; i++)
        {
            var lp = new GraphicsPath();
            if (harf == 0) lp.AddString(lines[i], ff, (int)st, size, new PointF(0, i * lh), sf);
            else
            {
                float cx = 0;
                foreach (char ch in lines[i])
                {
                    var cp = new GraphicsPath();
                    cp.AddString(ch.ToString(), ff, (int)st, size, new PointF(cx, i * lh), sf);
                    // ilerleme: ölçülü genişlik
                    using (var bmp = new Bitmap(1, 1)) using (var g = Graphics.FromImage(bmp)) using (var fnt = new Font(ff, size, st, GraphicsUnit.Pixel))
                        cx += g.MeasureString(ch.ToString(), fnt, PointF.Empty, sf).Width + harf * size;
                    if (cp.PointCount > 0) lp.AddPath(cp, false);
                    cp.Dispose();
                }
            }
            paths[i] = lp; var bb = lp.GetBounds(); widths[i] = lines[i].Trim().Length == 0 ? 0 : bb.Right;
        }
        float maxW = widths.Max();
        for (int i = 0; i < lines.Length; i++)
        {
            float dx = hiz == "sag" ? maxW - widths[i] : hiz == "orta" ? (maxW - widths[i]) / 2 : 0;
            if (dx != 0) { var mm = new Matrix(); mm.Translate(dx, 0); paths[i].Transform(mm); }
            path.AddPath(paths[i], false); paths[i].Dispose();
        }
        return path;
    }

    // ------------------------------------------------------------------ önizleme
    static void Onizle(string[] a)
    {
        using (var src = LoadAny(a[1]))
        {
            Rectangle r = new Rectangle(0, 0, src.Width, src.Height);
            if (a.Length > 6)
            {
                double s = a.Length > 7 ? double.Parse(a[7], IC) : 1;
                r = new Rectangle((int)(F(a[3]) * s), (int)(F(a[4]) * s), (int)(F(a[5]) * s), (int)(F(a[6]) * s));
            }
            using (var bmp = new Bitmap(r.Width, r.Height, PixelFormat.Format32bppArgb))
            using (var g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.FromArgb(28, 52, 98));
                g.DrawImage(src, new Rectangle(0, 0, r.Width, r.Height), r, GraphicsUnit.Pixel);
                bmp.Save(a[2], ImageFormat.Png);
            }
        }
    }
}
