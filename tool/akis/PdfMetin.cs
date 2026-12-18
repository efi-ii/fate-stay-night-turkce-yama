// PdfMetin: draw.io (Skia) PDF'inden metin işlemlerini konumlarıyla çıkarır.
//   pdfmetin dok <pdf> <cikti.tsv>       -> her Tj/TJ: font, boyut, x, y, unicode metin
//   pdfmetin akis <pdf> <cikti.txt>      -> sayfa içerik akışını açılmış halde yazar
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using System.Globalization;

public static class PdfMetin
{
    public static Encoding L1 = Encoding.GetEncoding(28591);
    public static byte[] Data; public static string S;
    public static Dictionary<int, int> Off = new Dictionary<int, int>();

    public static void Yukle(string pdf)
    {
        Data = File.ReadAllBytes(pdf); S = L1.GetString(Data);
        foreach (Match m in Regex.Matches(S, @"(?<=[\r\n])(\d+) 0 obj")) Off[int.Parse(m.Groups[1].Value)] = m.Index;
    }
    public static string Dict(int n)
    {
        int a = Off[n]; int e = S.IndexOf("endobj", a); int st = S.IndexOf("stream", a);
        if (st > 0 && st < e) e = st; return S.Substring(a, e - a);
    }
    public static byte[] Akis(int n)
    {
        string d = Dict(n);
        var lm = Regex.Match(d, @"/Length (\d+)( 0 R)?");
        int len = int.Parse(lm.Groups[1].Value);
        if (lm.Groups[2].Success) { var m2 = Regex.Match(Dict(len), @"obj\s*(\d+)"); len = int.Parse(m2.Groups[1].Value); }
        int st = S.IndexOf("stream", Off[n]) + 6; if (S[st] == '\r') st++; if (S[st] == '\n') st++;
        var raw = new byte[len]; Array.Copy(Data, st, raw, 0, len);
        if (!d.Contains("FlateDecode")) return raw;
        using (var ms = new MemoryStream(raw, 2, len - 2)) using (var ds = new DeflateStream(ms, CompressionMode.Decompress)) using (var o = new MemoryStream()) { ds.CopyTo(o); return o.ToArray(); }
    }
    public static Dictionary<int, string> ToUni(int n)
    {
        var r = new Dictionary<int, string>(); string c = L1.GetString(Akis(n));
        foreach (Match b in Regex.Matches(c, @"beginbfchar([\s\S]*?)endbfchar"))
            foreach (Match m in Regex.Matches(b.Groups[1].Value, @"<([0-9A-Fa-f]+)>\s*<([0-9A-Fa-f]+)>"))
                r[Convert.ToInt32(m.Groups[1].Value, 16)] = Hex16(m.Groups[2].Value);
        foreach (Match b in Regex.Matches(c, @"beginbfrange([\s\S]*?)endbfrange"))
            foreach (Match m in Regex.Matches(b.Groups[1].Value, @"<([0-9A-Fa-f]+)>\s*<([0-9A-Fa-f]+)>\s*<([0-9A-Fa-f]+)>"))
            {
                int a = Convert.ToInt32(m.Groups[1].Value, 16), z = Convert.ToInt32(m.Groups[2].Value, 16), u = Convert.ToInt32(m.Groups[3].Value, 16);
                for (int i = a; i <= z; i++) r[i] = char.ConvertFromUtf32(u + i - a);
            }
        return r;
    }
    static string Hex16(string h) { var sb = new StringBuilder(); for (int i = 0; i + 4 <= h.Length; i += 4) sb.Append((char)Convert.ToInt32(h.Substring(i, 4), 16)); return sb.ToString(); }

    public static int Main(string[] a)
    {
        Yukle(a[1]);
        string page = null; foreach (var kv in Off) { string d = Dict(kv.Key); if (Regex.IsMatch(d, @"/Type /Page\b")) { page = d; break; } }
        int cont = int.Parse(Regex.Match(page, @"/Contents (\d+)").Groups[1].Value);
        byte[] cs = Akis(cont);
        if (a[0] == "akis") { File.WriteAllBytes(a[2], cs); return 0; }
        // font eşlemeleri
        var fmap = new Dictionary<string, Dictionary<int, string>>(); var fname = new Dictionary<string, string>();
        var fr = Regex.Match(page, @"/Font <<([\s\S]*?)>>").Groups[1].Value;
        foreach (Match m in Regex.Matches(fr, @"/(\w+) (\d+) 0 R"))
        {
            int fn = int.Parse(m.Groups[2].Value); string fd = Dict(fn);
            fname[m.Groups[1].Value] = Regex.Match(fd, @"/BaseFont /(\S+)").Groups[1].Value;
            fmap[m.Groups[1].Value] = ToUni(int.Parse(Regex.Match(fd, @"/ToUnicode (\d+)").Groups[1].Value));
        }
        // içerik akışını tara
        string c = L1.GetString(cs); var outp = new StringBuilder();
        var tok = new Regex(@"\[(?:[^\]\\]|\\.)*\]|<[0-9A-Fa-f\s]*>|\((?:[^)\\]|\\.)*\)|/[^\s/\[\]<>()]+|[^\s/\[\]<>()]+");
        var st = new List<string>(); string font = ""; double fs = 0; double[] tm = { 1, 0, 0, 1, 0, 0 }; var ctm = new Stack<double[]>(); double[] cm = { 1, 0, 0, 1, 0, 0 };
        double[] fill = { 0, 0, 0 };
        foreach (Match m in tok.Matches(c))
        {
            string t = m.Value;
            if (char.IsLetter(t[0]) || t == "'" || t == "\"" || t == "*")
            {
                switch (t)
                {
                    case "q": ctm.Push((double[])cm.Clone()); break;
                    case "Q": cm = ctm.Pop(); break;
                    case "cm": { var n = Nums(st, 6); cm = Mul(n, cm); break; }
                    case "Tf": font = st[0].TrimStart('/'); fs = D(st[1]); break;
                    case "Tm": tm = Nums(st, 6); break;
                    case "rg": fill = Nums(st, 3); break;
                    case "Tj": case "TJ":
                        {
                            string txt = Decode(st[st.Count - 1], fmap[font]);
                            var g = Mul(tm, cm);
                            outp.AppendFormat(CultureInfo.InvariantCulture, "{0}\t{1:0.##}\t{2:0.###}\t{3:0.###}\t{4:0.###}\t{5:0.###}\t{6}\t{7}\n", fname[font], fs, g[4], g[5], g[0], g[3], string.Format(CultureInfo.InvariantCulture, "{0:0.##},{1:0.##},{2:0.##}", fill[0], fill[1], fill[2]), txt);
                            break;
                        }
                }
                st.Clear();
            }
            else st.Add(t);
        }
        File.WriteAllText(a[2], outp.ToString(), new UTF8Encoding(false));
        return 0;
    }
    static double D(string s) { return double.Parse(s, CultureInfo.InvariantCulture); }
    static double[] Nums(List<string> st, int k) { var r = new double[k]; for (int i = 0; i < k; i++) r[i] = D(st[st.Count - k + i]); return r; }
    static double[] Mul(double[] a, double[] b)
    {
        return new[] { a[0]*b[0]+a[1]*b[2], a[0]*b[1]+a[1]*b[3], a[2]*b[0]+a[3]*b[2], a[2]*b[1]+a[3]*b[3], a[4]*b[0]+a[5]*b[2]+b[4], a[4]*b[1]+a[5]*b[3]+b[5] };
    }
    static string Decode(string arg, Dictionary<int, string> map)
    {
        var sb = new StringBuilder();
        foreach (Match h in Regex.Matches(arg, @"<([0-9A-Fa-f\s]*)>"))
        {
            string x = Regex.Replace(h.Groups[1].Value, @"\s", "");
            for (int i = 0; i + 4 <= x.Length; i += 4) { int code = Convert.ToInt32(x.Substring(i, 4), 16); string u; sb.Append(map.TryGetValue(code, out u) ? u : "?"); }
        }
        return sb.ToString();
    }
}
