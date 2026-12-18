// PdfCevir: draw.io/Skia PDF akış şemasını çevirir (artımlı güncelleme ile yeni PDF yazar).
//   pdfcevir etiket <pdf> <etiketler.tsv>                 -> etiket listesi (id, font, hiza, metin; satırlar " ¶ " ile)
//   pdfcevir uygula <pdf> <ceviri.tsv> <cikti.pdf>        -> ceviri.tsv: "İngilizce<TAB>Türkçe" (Türkçede | = zorunlu satır sonu)
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

class Ttf
{
    public byte[] Data; public int Upm; public ushort[] Adv; public Dictionary<int, int> Cmap = new Dictionary<int, int>();
    public string Ad;
    int U16(int o) { return (Data[o] << 8) | Data[o + 1]; }
    uint U32(int o) { return (uint)((Data[o] << 24) | (Data[o + 1] << 16) | (Data[o + 2] << 8) | Data[o + 3]); }
    public Ttf(string path, string ad)
    {
        Ad = ad; Data = File.ReadAllBytes(path);
        int n = U16(4); var tab = new Dictionary<string, int>();
        for (int i = 0; i < n; i++) { int o = 12 + i * 16; tab[Encoding.ASCII.GetString(Data, o, 4)] = (int)U32(o + 8); }
        Upm = U16(tab["head"] + 18);
        int nh = U16(tab["hhea"] + 34); int ng = U16(tab["maxp"] + 4);
        Adv = new ushort[ng]; int hm = tab["hmtx"];
        for (int g = 0; g < ng; g++) Adv[g] = (ushort)U16(hm + 4 * Math.Min(g, nh - 1));
        int cm = tab["cmap"]; int nt = U16(cm + 2); int sub = -1;
        for (int i = 0; i < nt; i++) { int p = U16(cm + 4 + i * 8), e = U16(cm + 6 + i * 8); if (p == 3 && e == 1) sub = cm + (int)U32(cm + 8 + i * 8); }
        int segX2 = U16(sub + 6); int seg = segX2 / 2; int ends = sub + 14, starts = ends + segX2 + 2, deltas = starts + segX2, ros = deltas + segX2;
        for (int s = 0; s < seg; s++)
        {
            int e = U16(ends + 2 * s), st = U16(starts + 2 * s), d = U16(deltas + 2 * s), ro = U16(ros + 2 * s);
            for (int c = st; c <= e && c != 0xFFFF; c++)
            {
                int g;
                if (ro == 0) g = (c + d) & 0xFFFF;
                else { int gi = ros + 2 * s + ro + 2 * (c - st); g = U16(gi); if (g != 0) g = (g + d) & 0xFFFF; }
                if (g != 0) Cmap[c] = g;
            }
        }
    }
    public int Gid(char ch) { int g; return Cmap.TryGetValue(ch, out g) ? g : 0; }
    public double W(string s, double size) { double w = 0; foreach (char c in s) w += Adv[Gid(c)]; return w * size / Upm; }
}

class Satir { public string Font; public double Size, X, Y, W; public string Metin = ""; public string Renk; }
class Etiket
{
    public int Id, Bas, Son; public List<Satir> Satirlar = new List<Satir>();
    public string Metin { get { return string.Join(" ¶ ", Satirlar.Select(s => s.Metin.Trim())); } }
    public string Duz { get { return Regex.Replace(string.Join(" ", Satirlar.Select(s => s.Metin.Trim())), @"\s+", " ").Trim(); } }
    public double Kx0, Ky0, Kx1, Ky1; public bool Kutu; // kutu (etiket uzayında)
}

public static class PdfCevir
{
    static Encoding L1 = Encoding.GetEncoding(28591);
    static byte[] Data; static string S; static Dictionary<int, int> Off = new Dictionary<int, int>();
    static CultureInfo IC = CultureInfo.InvariantCulture;

    static string Dict(int n) { int a = Off[n]; int e = S.IndexOf("endobj", a); int st = S.IndexOf("stream", a); if (st > 0 && st < e) e = st; return S.Substring(a, e - a); }
    static byte[] Akis(int n)
    {
        string d = Dict(n); var lm = Regex.Match(d, @"/Length (\d+)( 0 R)?"); int len = int.Parse(lm.Groups[1].Value);
        if (lm.Groups[2].Success) len = int.Parse(Regex.Match(Dict(len), @"obj\s*(\d+)").Groups[1].Value);
        int st = S.IndexOf("stream", Off[n]) + 6; if (S[st] == '\r') st++; if (S[st] == '\n') st++;
        var raw = new byte[len]; Array.Copy(Data, st, raw, 0, len); if (!d.Contains("FlateDecode")) return raw;
        using (var ms = new MemoryStream(raw, 2, len - 2)) using (var ds = new DeflateStream(ms, CompressionMode.Decompress)) using (var o = new MemoryStream()) { ds.CopyTo(o); return o.ToArray(); }
    }
    static Dictionary<int, string> ToUni(int n)
    {
        var r = new Dictionary<int, string>(); string c = L1.GetString(Akis(n));
        foreach (Match b in Regex.Matches(c, @"beginbfchar([\s\S]*?)endbfchar"))
            foreach (Match m in Regex.Matches(b.Groups[1].Value, @"<([0-9A-Fa-f]+)>\s*<([0-9A-Fa-f]+)>")) { var sb = new StringBuilder(); string h = m.Groups[2].Value; for (int i = 0; i + 4 <= h.Length; i += 4) sb.Append((char)Convert.ToInt32(h.Substring(i, 4), 16)); r[Convert.ToInt32(m.Groups[1].Value, 16)] = sb.ToString(); }
        foreach (Match b in Regex.Matches(c, @"beginbfrange([\s\S]*?)endbfrange"))
            foreach (Match m in Regex.Matches(b.Groups[1].Value, @"<([0-9A-Fa-f]+)>\s*<([0-9A-Fa-f]+)>\s*<([0-9A-Fa-f]+)>"))
            { int a = Convert.ToInt32(m.Groups[1].Value, 16), z = Convert.ToInt32(m.Groups[2].Value, 16), u = Convert.ToInt32(m.Groups[3].Value, 16); for (int i = a; i <= z; i++) r[i] = char.ConvertFromUtf32(u + i - a); }
        return r;
    }
    static Dictionary<int, double> Genislik(int fontObj)
    {
        var r = new Dictionary<int, double>(); string fd = Dict(fontObj);
        int desc = int.Parse(Regex.Match(fd, @"/DescendantFonts \[(\d+)").Groups[1].Value); string dd = Dict(desc);
        var w = Regex.Match(dd, @"/W \[([\s\S]*?)\]\s*/DW").Groups[1].Value;
        foreach (Match m in Regex.Matches(w, @"(\d+)\s*\[([^\]]*)\]|(\d+)\s+(\d+)\s+([\d.]+)")) { if (m.Groups[1].Success) { int c = int.Parse(m.Groups[1].Value); foreach (var x in m.Groups[2].Value.Split(new[] { ' ', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries)) r[c++] = double.Parse(x, IC); } else { int a1 = int.Parse(m.Groups[3].Value), a2 = int.Parse(m.Groups[4].Value); double v = double.Parse(m.Groups[5].Value, IC); for (int c = a1; c <= a2; c++) r[c] = v; } }
        return r;
    }
    static double D(string s) { return double.Parse(s, IC); }
    static string F(double v) { return v.ToString("0.###", IC); }

    static int sayfaNo, contNo, rootNo; static string sayfa;
    static Dictionary<string, Dictionary<int, string>> fmap = new Dictionary<string, Dictionary<int, string>>();
    static Dictionary<string, Dictionary<int, double>> fw = new Dictionary<string, Dictionary<int, double>>();
    static Dictionary<string, string> fname = new Dictionary<string, string>();
    static string C;  // içerik akışı (latin1)
    static List<Etiket> Etiketler = new List<Etiket>();

    static void Yukle(string pdf)
    {
        Data = File.ReadAllBytes(pdf); S = L1.GetString(Data);
        foreach (Match m in Regex.Matches(S, @"(?<=[\r\n])(\d+) 0 obj")) Off[int.Parse(m.Groups[1].Value)] = m.Index;
        foreach (var kv in Off) { string d = Dict(kv.Key); if (Regex.IsMatch(d, @"/Type /Page\b")) { sayfa = d; sayfaNo = kv.Key; break; } }
        rootNo = int.Parse(Regex.Match(S.Substring(S.LastIndexOf("trailer")), @"/Root (\d+)").Groups[1].Value);
        contNo = int.Parse(Regex.Match(sayfa, @"/Contents (\d+)").Groups[1].Value);
        var fr = Regex.Match(sayfa, @"/Font <<([\s\S]*?)>>").Groups[1].Value;
        foreach (Match m in Regex.Matches(fr, @"/(\w+) (\d+) 0 R"))
        {
            int fn = int.Parse(m.Groups[2].Value); string fd = Dict(fn);
            fname[m.Groups[1].Value] = Regex.Match(fd, @"/BaseFont /\w+\+(\S+)").Groups[1].Value;
            fmap[m.Groups[1].Value] = ToUni(int.Parse(Regex.Match(fd, @"/ToUnicode (\d+)").Groups[1].Value));
            fw[m.Groups[1].Value] = Genislik(fn);
        }
        C = L1.GetString(Akis(contNo));
        Ayristir();
    }

    // en üst düzey q..Q bölümlerine ayır; BT içerenler etiket
    class Cerceve { public int Bas; public bool Yol, Klip; public double x0 = 1e9, y0 = 1e9, x1 = -1e9, y1 = -1e9; public Etiket E; }
    static void Ayristir()
    {
        var tok = new Regex(@"\[(?:[^\]\\]|\\.)*\]|<<|>>|<[0-9A-Fa-f\s]*>|\((?:[^)\\]|\\.)*\)|/[^\s/\[\]<>()]+|[^\s/\[\]<>()]+");
        var st = new List<string>(); var kutular = new List<double[]>();
        double[] cm = { 1, 0, 0, 1, 0, 0 }; var cmS = new Stack<double[]>(); var fr = new Stack<Cerceve>(); var rS = new Stack<string>();
        fr.Push(new Cerceve { Bas = 0 });
        Etiket cur = null; string font = ""; double fs = 0, tx = 0, ty = 0; string renk = "0 0 0"; Satir sat = null;
        foreach (Match m in tok.Matches(C))
        {
            string t = m.Value;
            bool op = char.IsLetter(t[0]) || t == "'" || t == "\"";
            if (!op) { st.Add(t); continue; }
            var f = fr.Peek();
            switch (t)
            {
                case "q": fr.Push(new Cerceve { Bas = m.Index }); cmS.Push((double[])cm.Clone()); rS.Push(renk); break;
                case "Q":
                    fr.Pop(); cm = cmS.Pop(); renk = rS.Pop();
                    if (f.E != null) { f.E.Son = m.Index + 1; Etiketler.Add(f.E); cur = null; }
                    else if (f.Yol && !f.Klip) kutular.Add(new[] { f.x0, f.y0, f.x1, f.y1 });
                    break;
                case "W": case "W*": f.Klip = true; break;
                case "cm": { var n = Nums(st, 6); cm = Mul(n, cm); break; }
                case "m": case "l": { var p = Pt(D(st[st.Count - 2]), D(st[st.Count - 1]), cm); Gen(f, p); f.Yol = true; break; }
                case "c": { for (int k = 0; k < 3; k++) Gen(f, Pt(D(st[st.Count - 6 + 2 * k]), D(st[st.Count - 5 + 2 * k]), cm)); f.Yol = true; break; }
                case "re": { if (f.E == null) { double x = D(st[st.Count - 4]), y = D(st[st.Count - 3]), w = D(st[st.Count - 2]), h = D(st[st.Count - 1]); Gen(f, Pt(x, y, cm)); Gen(f, Pt(x + w, y + h, cm)); f.Yol = true; } break; }
                case "rg": renk = string.Join(" ", st.Skip(st.Count - 3)); break;
                case "BT":
                    if (f.E == null)
                    {
                        f.E = new Etiket { Bas = f.Bas }; cur = f.E;
                        cur_cm[cur] = (double[])cm.Clone(); cur_k[cur] = kutular.Skip(Math.Max(0, kutular.Count - 8)).ToList();
                    }
                    cur = f.E; break;
                case "Tf": font = st[st.Count - 2].TrimStart('/'); fs = D(st[st.Count - 1]); break;
                case "Tm":
                    {
                        var n = Nums(st, 6); tx = n[4]; ty = n[5];
                        sat = cur.Satirlar.FirstOrDefault(s => Math.Abs(s.Y - ty) < 0.6 && s.Font == font);
                        if (sat == null) { sat = new Satir { Font = font, Size = fs, X = tx, Y = ty, Renk = renk }; cur.Satirlar.Add(sat); }
                        break;
                    }
                case "Tj": case "TJ":
                    {
                        string arg = st[st.Count - 1]; double w;
                        string txt = Decode(arg, font, out w); w = w * fs / 1000.0; sat.Metin += txt; sat.W = Math.Max(sat.W, tx + w - sat.X); tx += w; break;
                    }
            }
            st.Clear();
        }
        for (int i = 0; i < Etiketler.Count; i++) Etiketler[i].Id = i;
        // kutuları etiket uzayına çevir
        foreach (var e in Etiketler)
        {
            var cmE = cur_cm[e]; var inv = Inv(cmE);
            double cx = e.Satirlar.Average(s => s.X + s.W / 2), cy = (e.Satirlar.Min(s => s.Y) + e.Satirlar.Max(s => s.Y)) / 2;
            var pc = Pt(cx, cy, cmE); e.Kutu = false;
            foreach (var k in cur_k[e].AsEnumerable().Reverse())
            {
                if (pc[0] > k[0] && pc[0] < k[2] && pc[1] > k[1] && pc[1] < k[3])
                {
                    var a = Pt(k[0], k[1], inv); var b = Pt(k[2], k[3], inv);
                    e.Kx0 = Math.Min(a[0], b[0]); e.Kx1 = Math.Max(a[0], b[0]); e.Ky0 = Math.Min(a[1], b[1]); e.Ky1 = Math.Max(a[1], b[1]); e.Kutu = true; break;
                }
            }
        }
    }
    static Dictionary<Etiket, double[]> cur_cm = new Dictionary<Etiket, double[]>();
    static Dictionary<Etiket, List<double[]>> cur_k = new Dictionary<Etiket, List<double[]>>();

    static void Gen(Cerceve f, double[] p) { f.x0 = Math.Min(f.x0, p[0]); f.y0 = Math.Min(f.y0, p[1]); f.x1 = Math.Max(f.x1, p[0]); f.y1 = Math.Max(f.y1, p[1]); }
    static double[] Pt(double x, double y, double[] m) { return new[] { x * m[0] + y * m[2] + m[4], x * m[1] + y * m[3] + m[5] }; }
    static double[] Inv(double[] m) { double det = m[0] * m[3] - m[1] * m[2]; return new[] { m[3] / det, -m[1] / det, -m[2] / det, m[0] / det, (m[2] * m[5] - m[3] * m[4]) / det, (m[1] * m[4] - m[0] * m[5]) / det }; }
    static double[] Nums(List<string> st, int k) { var r = new double[k]; for (int i = 0; i < k; i++) r[i] = D(st[st.Count - k + i]); return r; }
    static double[] Mul(double[] a, double[] b) { return new[] { a[0] * b[0] + a[1] * b[2], a[0] * b[1] + a[1] * b[3], a[2] * b[0] + a[3] * b[2], a[2] * b[1] + a[3] * b[3], a[4] * b[0] + a[5] * b[2] + b[4], a[4] * b[1] + a[5] * b[3] + b[5] }; }
    static string Decode(string arg, string font, out double w)
    {
        var sb = new StringBuilder(); w = 0; var map = fmap[font]; var ww = fw[font]; double fsz = 12;
        foreach (Match h in Regex.Matches(arg, @"<([0-9A-Fa-f\s]*)>"))
        {
            string x = Regex.Replace(h.Groups[1].Value, @"\s", "");
            for (int i = 0; i + 4 <= x.Length; i += 4) { int code = Convert.ToInt32(x.Substring(i, 4), 16); string u; sb.Append(map.TryGetValue(code, out u) ? u : "?"); double gw; if (ww.TryGetValue(code, out gw)) w += gw; }
        }
        w = w * 1; return sb.ToString().Replace('\u00a0', ' ');
    }

    public static int Main(string[] a)
    {
        Yukle(a[1]);
        // genişlikleri font boyutuyla ölçekle
        if (a[0] == "etiket")
        {
            var sb = new StringBuilder();
            foreach (var e in Etiketler)
                sb.AppendFormat(IC, "{0}\t{1}\t{2}\t{3}\t{4}\n", e.Id, fname[e.Satirlar[0].Font], e.Kutu ? F(e.Kx1 - e.Kx0) + "x" + F(e.Ky1 - e.Ky0) : "-", e.Satirlar.Count, e.Metin);
            File.WriteAllText(a[2], sb.ToString(), new UTF8Encoding(false));
            Console.WriteLine(Etiketler.Count + " etiket");
            return 0;
        }
        if (a[0] == "uygula") return Uygula(a[2], a[3]);
        return 1;
    }

    // ---------------------------------------------------------------- yazma
    static Ttf[] Fontlar; static Dictionary<string, int> FontSec = new Dictionary<string, int>();
    static List<HashSet<int>> Kullanilan = new List<HashSet<int>>();

    static int Uygula(string ceviriYol, string cikti)
    {
        string fd = Environment.GetEnvironmentVariable("WINDIR") + @"\Fonts\";
        Fontlar = new[] { new Ttf(fd + "arial.ttf", "ArialMT"), new Ttf(fd + "arialbd.ttf", "Arial-BoldMT"), new Ttf(Environment.GetEnvironmentVariable("AKIS_SERIF") ?? (fd + "georgiab.ttf"), "Serif") };
        foreach (var f in Fontlar) Kullanilan.Add(new HashSet<int>());
        var cev = new Dictionary<string, string>();
        foreach (var ln in File.ReadAllLines(ceviriYol, Encoding.UTF8))
        {
            if (ln.Length == 0 || ln.StartsWith("#")) continue; var p = ln.Split('\t'); if (p.Length < 2) continue;
            cev[Norm(p[0])] = p[1];
        }
        var eksik = new List<string>();
        var sb = new StringBuilder(); int pos = 0;
        foreach (var e in Etiketler)
        {
            string tr; string key = Norm(e.Duz);
            if (!cev.TryGetValue(key, out tr)) { eksik.Add(e.Duz); continue; }
            if (tr == "=") continue; // aynen kalsın
            sb.Append(C, pos, e.Bas - pos);
            sb.Append(Yeniden(e, tr));
            pos = e.Son;
        }
        sb.Append(C, pos, C.Length - pos);
        if (eksik.Count > 0) { File.WriteAllLines(cikti + ".eksik.txt", eksik.Distinct(), new UTF8Encoding(false)); Console.WriteLine("eksik çeviri: " + eksik.Distinct().Count()); }
        Yaz(L1.GetBytes(sb.ToString()), cikti);
        return 0;
    }
    static string Norm(string s) { return Regex.Replace(s.Replace('\u00a0', ' ').Replace('’', '\''), @"\s+", " ").Trim(); }

    static string Yeniden(Etiket e, string tr)
    {
        // etiket bölümünü: BT..ET dışındaki her şey korunur, BT..ET'ler atılır, yeni metin eklenir
        string seg = C.Substring(e.Bas, e.Son - e.Bas);
        string govde = Regex.Replace(seg, @"BT[\s\S]*?ET\s", "");
        int qEnd = govde.LastIndexOf('Q');
        bool serif = e.Satirlar.Any(s => fname[s.Font].Contains("Domine"));
        if (tr.Contains("¶") && serif)
        {
            // büyük satırlar vektör çizim + görünmez metin: bloğu baştan yaz
            var parts = tr.Split('¶'); var ob = new StringBuilder();
            string cmL = Regex.Match(seg, @"^q\s*([^\n]*cm)").Groups[1].Value;
            ob.Append("q\n" + cmL + "\n/G3 gs\n");
            for (int i = 0; i < e.Satirlar.Count && i < parts.Length; i++)
            {
                string l = parts[i].Trim(); if (l.Length == 0) continue;
                var s = e.Satirlar[i]; var tf = Fontlar[2];
                double w = tf.W(l, s.Size);
                double x = s.Size >= 30 ? s.X : s.X + s.W / 2 - w / 2;
                string rk = (s.Size < 30 || l.Contains("/")) ? "1 1 1" : "0 0 0";
                var hx = new StringBuilder();
                foreach (char ch in l) { int g = tf.Gid(ch); Kullanilan[2].Add(g); hx.Append(g.ToString("X4")); GlifUni[2][g] = ch; }
                ob.AppendFormat(IC, "{0} rg\nBT\n/FT2 {1} Tf\n1 0 0 -1 {2} {3} Tm\n<{4}> Tj\nET\n", rk, F(s.Size), F(x), F(s.Y), hx);
            }
            ob.Append("Q\n");
            return ob.ToString();
        }
        if (tr.Contains("¶"))
        {
            var parts = tr.Split('¶'); var ob = new StringBuilder();
            for (int i = 0; i < e.Satirlar.Count && i < parts.Length; i++)
            {
                string l = parts[i].Trim(); if (l.Length == 0) continue;
                var s = e.Satirlar[i]; int fj = FontIndex(fname[s.Font]); var tf = Fontlar[fj];
                double w = tf.W(l, s.Size);
                double x = (fj == 2 && s.Size >= 30) ? s.X : s.X + s.W / 2 - w / 2;
                var hx = new StringBuilder();
                foreach (char ch in l) { int g = tf.Gid(ch); Kullanilan[fj].Add(g); hx.Append(g.ToString("X4")); GlifUni[fj][g] = ch; }
                ob.AppendFormat(IC, "{0} rg\nBT\n/FT{1} {2} Tf\n1 0 0 -1 {3} {4} Tm\n<{5}> Tj\nET\n", s.Renk, fj, F(s.Size), F(x), F(s.Y), hx);
            }
            return govde.Substring(0, qEnd) + ob.ToString() + govde.Substring(qEnd);
        }
        var ilk = e.Satirlar[0];
        int fi = FontIndex(fname[ilk.Font]);
        var ttf = Fontlar[fi];
        double size = ilk.Size;
        double spacing = e.Satirlar.Count > 1 ? (e.Satirlar.Max(s => s.Y) - e.Satirlar.Min(s => s.Y)) / (e.Satirlar.Count - 1) : size * 1.2;
        bool sol = e.Satirlar.Count > 1 ? e.Satirlar.Max(s => s.X) - e.Satirlar.Min(s => s.X) < 0.5 && e.Satirlar.Select(s => Math.Round(s.W)).Distinct().Count() > 1 : false;
        if (fname[ilk.Font].Contains("Domine")) sol = true;
        double cx = e.Satirlar.Average(s => s.X + s.W / 2);
        double x0 = e.Satirlar.Min(s => s.X);
        double maxW = e.Kutu ? (e.Kx1 - e.Kx0) - 6 : Math.Max(e.Satirlar.Max(s => s.W) * 1.25, 1);
        if (!e.Kutu && e.Satirlar.Count == 1) maxW = 1e9;
        double yc = (e.Satirlar.Min(s => s.Y) + e.Satirlar.Max(s => s.Y)) / 2;
        double maxH = e.Kutu ? (e.Ky1 - e.Ky0) - 4 : 1e9;
        List<string> lines = null; double sc = 1;
        for (sc = 1; sc >= 0.70; sc -= 0.05)
        {
            lines = Kir(tr, ttf, size * sc, maxW);
            double h = (lines.Count - 1) * spacing * sc + size * sc;
            if (h <= maxH && lines.All(l => ttf.W(l, size * sc) <= maxW + 0.5)) break;
        }
        if (sc < 0.70) sc = 0.70;
        double sz = size * sc, sp = spacing * sc;
        var o = new StringBuilder();
        double yTop = yc - sp * (lines.Count - 1) / 2;
        for (int i = 0; i < lines.Count; i++)
        {
            string l = lines[i]; double w = ttf.W(l, sz);
            double x = sol ? x0 : cx - w / 2; double y = yTop + i * sp;
            var hex = new StringBuilder();
            foreach (char ch in l) { int g = ttf.Gid(ch); Kullanilan[fi].Add(g); hex.Append(g.ToString("X4")); GlifUni[fi][g] = ch; }
            o.AppendFormat(IC, "{0} rg\nBT\n/FT{1} {2} Tf\n1 0 0 -1 {3} {4} Tm\n<{5}> Tj\nET\n", Satir_renk(e, i), fi, F(sz), F(x), F(y), hex);
        }
        return govde.Substring(0, qEnd) + o.ToString() + govde.Substring(qEnd);
    }
    static string Satir_renk(Etiket e, int i) { return e.Satirlar[Math.Min(i, e.Satirlar.Count - 1)].Renk; }
    static Dictionary<int, char>[] GlifUni = { new Dictionary<int, char>(), new Dictionary<int, char>(), new Dictionary<int, char>() };
    static int FontIndex(string n) { if (n.Contains("Bold")) return 1; if (n.Contains("Domine")) return 2; return 0; }

    static List<string> Kir(string tr, Ttf f, double size, double maxW)
    {
        var r = new List<string>();
        foreach (var par in tr.Split('|'))
        {
            var words = par.Trim().Split(' '); string cur = "";
            foreach (var w in words)
            {
                string t = cur.Length == 0 ? w : cur + " " + w;
                if (cur.Length > 0 && f.W(t, size) > maxW) { r.Add(cur); cur = w; } else cur = t;
            }
            r.Add(cur);
        }
        return r;
    }

    // ---------------------------------------------------------------- PDF artımlı güncelleme
    static byte[] Zlib(byte[] d)
    {
        using (var o = new MemoryStream())
        {
            o.WriteByte(0x78); o.WriteByte(0xDA);
            using (var ds = new DeflateStream(o, CompressionLevel.Optimal, true)) ds.Write(d, 0, d.Length);
            uint a = 1, b = 0; foreach (byte x in d) { a = (a + x) % 65521; b = (b + a) % 65521; }
            uint ad = (b << 16) | a; o.WriteByte((byte)(ad >> 24)); o.WriteByte((byte)(ad >> 16)); o.WriteByte((byte)(ad >> 8)); o.WriteByte((byte)ad);
            return o.ToArray();
        }
    }
    static void Yaz(byte[] icerik, string cikti)
    {
        int next = int.Parse(Regex.Match(S.Substring(S.LastIndexOf("trailer")), @"/Size (\d+)").Groups[1].Value);
        var objs = new List<KeyValuePair<int, byte[]>>();
        Func<string, byte[], byte[]> akisObj = (dict, body) =>
        {
            var z = Zlib(body); var ms = new MemoryStream(); var h = L1.GetBytes("<<" + dict + " /Length " + z.Length + " /Filter /FlateDecode>>\nstream\n");
            ms.Write(h, 0, h.Length); ms.Write(z, 0, z.Length); var t = L1.GetBytes("\nendstream"); ms.Write(t, 0, t.Length); return ms.ToArray();
        };
        // içerik
        objs.Add(new KeyValuePair<int, byte[]>(contNo, akisObj("", icerik)));
        var fontRefs = new StringBuilder();
        for (int i = 0; i < Fontlar.Length; i++)
        {
            if (Kullanilan[i].Count == 0) continue;
            var f = Fontlar[i];
            int ffN = next++, descN = next++, cidN = next++, tuN = next++, t0N = next++;
            objs.Add(new KeyValuePair<int, byte[]>(ffN, akisObj("/Length1 " + f.Data.Length, f.Data)));
            string ad = "TRK" + (char)('A' + i) + "AA+" + f.Ad;
            objs.Add(new KeyValuePair<int, byte[]>(descN, L1.GetBytes("<</Type /FontDescriptor /FontName /" + ad + " /Flags 32 /Ascent 905 /Descent -212 /StemV 80 /CapHeight 716 /ItalicAngle 0 /FontBBox [-665 -325 2000 1040] /FontFile2 " + ffN + " 0 R>>")));
            var w = new StringBuilder("[");
            foreach (int g in Kullanilan[i].OrderBy(x => x)) w.Append(g + " [" + F(f.Adv[g] * 1000.0 / f.Upm) + "] ");
            w.Append("]");
            objs.Add(new KeyValuePair<int, byte[]>(cidN, L1.GetBytes("<</Type /Font /Subtype /CIDFontType2 /BaseFont /" + ad + " /CIDSystemInfo <</Registry (Adobe) /Ordering (Identity) /Supplement 0>> /FontDescriptor " + descN + " 0 R /CIDToGIDMap /Identity /DW 500 /W " + w + ">>")));
            var cm = new StringBuilder("/CIDInit /ProcSet findresource begin\n12 dict begin\nbegincmap\n/CIDSystemInfo <</Registry (Adobe) /Ordering (UCS) /Supplement 0>> def\n/CMapName /Adobe-Identity-UCS def\n/CMapType 2 def\n1 begincodespacerange\n<0000> <FFFF>\nendcodespacerange\n");
            var gl = GlifUni[i].OrderBy(k => k.Key).ToList();
            for (int s = 0; s < gl.Count; s += 100)
            {
                var part = gl.Skip(s).Take(100).ToList(); cm.Append(part.Count + " beginbfchar\n");
                foreach (var kv in part) cm.AppendFormat("<{0:X4}> <{1:X4}>\n", kv.Key, (int)kv.Value);
                cm.Append("endbfchar\n");
            }
            cm.Append("endcmap\nCMapName currentdict /CMap defineresource pop\nend\nend");
            objs.Add(new KeyValuePair<int, byte[]>(tuN, akisObj("", L1.GetBytes(cm.ToString()))));
            objs.Add(new KeyValuePair<int, byte[]>(t0N, L1.GetBytes("<</Type /Font /Subtype /Type0 /BaseFont /" + ad + " /Encoding /Identity-H /DescendantFonts [" + cidN + " 0 R] /ToUnicode " + tuN + " 0 R>>")));
            fontRefs.Append(" /FT" + i + " " + t0N + " 0 R");
        }
        // sayfa sözlüğü
        string pd = sayfa.Substring(sayfa.IndexOf("<<"));
        pd = Regex.Replace(pd, @"/Font <<", "/Font <<" + fontRefs);
        objs.Add(new KeyValuePair<int, byte[]>(sayfaNo, L1.GetBytes(pd.TrimEnd())));

        using (var o = new FileStream(cikti, FileMode.Create))
        {
            o.Write(Data, 0, Data.Length);
            if (Data[Data.Length - 1] != '\n') o.WriteByte((byte)'\n');
            var offs = new SortedDictionary<int, long>();
            foreach (var kv in objs)
            {
                offs[kv.Key] = o.Position;
                var h = L1.GetBytes(kv.Key + " 0 obj\n"); o.Write(h, 0, h.Length); o.Write(kv.Value, 0, kv.Value.Length);
                var t = L1.GetBytes("\nendobj\n"); o.Write(t, 0, t.Length);
            }
            long xref = o.Position; var x = new StringBuilder("xref\n");
            foreach (var kv in offs) x.AppendFormat("{0} 1\n{1:D10} 00000 n \n", kv.Key, kv.Value);
            int prev = int.Parse(Regex.Match(S.Substring(S.LastIndexOf("startxref")), @"startxref\s+(\d+)").Groups[1].Value);
            int infoN = int.Parse(Regex.Match(S.Substring(S.LastIndexOf("trailer")), @"/Info (\d+)").Groups[1].Value);
            x.AppendFormat("trailer\n<</Size {0} /Root {1} 0 R /Info {2} 0 R /Prev {3}>>\nstartxref\n{4}\n%%EOF\n", next, rootNo, infoN, prev, xref);
            var xb = L1.GetBytes(x.ToString()); o.Write(xb, 0, xb.Length);
        }
        Console.WriteLine("yazildi: " + cikti);
    }
}
