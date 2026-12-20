using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace FsnCeviri
{
    static class Program
    {
        const string Version = "1.0";

        static int Main(string[] argv)
        {
            Console.OutputEncoding = Encoding.UTF8;
            var a = new Args(argv);
            if (a.Pos.Count == 0 || a.Has("yardim") || a.Has("help") || a.Has("h")) { Usage(); return a.Pos.Count == 0 ? 1 : 0; }
            string cmd = a.Pos[0].ToLowerInvariant();
            try
            {
                switch (cmd)
                {
                    case "baslat": case "init": return CmdInit(a);
                    case "guncelle": case "update": return CmdUpdate(a);
                    case "durum": case "stats": return CmdStats(a);
                    case "kontrol": case "check": return CmdCheck(a);
                    case "derle": case "build": return CmdBuild(a);
                    case "arsiv-liste": case "list": return CmdList(a);
                    case "arsiv-cikar": case "extract": return CmdExtract(a);
                    case "paketle": case "pack": return CmdPack(a);
                    case "coz": case "decode": return CmdDecode(a);
                    case "font-bilgi": return CmdFontInfo(a);
                    case "font-tamamla": return CmdFontFix(a);
                    case "font-tamamla-ttc": return CmdFontFixTtc(a);
                    case "yardim": case "help": Usage(); return 0;
                    default:
                        Console.Error.WriteLine("Bilinmeyen komut: " + cmd);
                        Usage();
                        return 1;
                }
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("HATA: " + ex.Message);
                if (a.Has("debug")) Console.Error.WriteLine(ex);
                return 2;
            }
        }

        static void Usage()
        {
            Console.WriteLine(@"fsnceviri " + Version + @" - Fate/stay night Realta Nua (Ultimate Edition) ceviri araci

KULLANIM
  fsnceviri <komut> [secenekler]

PROJE KOMUTLARI
  baslat <oyun_klasoru> [proje_klasoru]   Yeni ceviri projesi olusturur, metinleri cikarir.
        --kaynak english|english-retrans   Ceviri kaynagi (varsayilan: english)
        --hedef turkish                    Dil paketi adi -> patch_lang_<hedef>.xp3
        --locale tr_TR                     Windows dili eslesirse otomatik secilir
        --menu ""&Türkçe""                   Oyunun dil menusundeki ad
  guncelle [proje]     Kaynaktan metinleri yeniden cikarir; mevcut cevirileri korur.
  durum [proje]        Ceviri ilerlemesini gosterir.  --dosya : dosya dosya goster
  kontrol [proje]      Cevirileri dogrular (etiketler, [ ] dengesi, %s ...).
  derle [proje]        Dil paketini (xp3) olusturur.
        --cikti <yol>   Cikti dosyasi (varsayilan: <proje>\cikti\patch_lang_<hedef>.xp3)
        --kur           Paketi dogrudan oyun klasorune yazar
        --log <dosya>   Uyari/hatalari dosyaya yazar

DUSUK SEVIYE ARACLAR
  arsiv-liste <arsiv.xp3> [filtre]           Arsiv icerigini listeler (filtre: *.ks;*.po)
  arsiv-cikar <arsiv.xp3> <klasor> [filtre]  Arsivden dosya cikarir  (--coz: metinleri UTF-8'e cevir)
  paketle <klasor> <arsiv.xp3>               Klasoru xp3 arsivi yapar
  coz <dosya> <cikti>                        KiriKiri sifreli/sikistirilmis metni UTF-8'e cevirir

ORNEK
  fsnceviri baslat ""D:\SteamLibrary\steamapps\common\Blade"" ceviri
  (po\hikaye\*.po ve po\arayuz\*.po dosyalarini Poedit veya bir metin editoru ile cevirin)
  fsnceviri durum ceviri
  fsnceviri derle ceviri --kur
");
        }

        static string ProjectDir(Args a, int pos)
        {
            if (a.Pos.Count > pos) return a.Pos[pos];
            if (File.Exists("proje.ini")) return ".";
            if (File.Exists(Path.Combine("ceviri", "proje.ini"))) return "ceviri";
            throw new Exception("Proje klasoru belirtilmedi (ornek: fsnceviri durum ceviri)");
        }

        static int CmdInit(Args a)
        {
            if (a.Pos.Count < 2) throw new Exception("Oyun klasoru gerekli: fsnceviri baslat <oyun_klasoru> [proje_klasoru]");
            string game = Path.GetFullPath(a.Pos[1]);
            string dir = a.Pos.Count > 2 ? a.Pos[2] : "ceviri";
            string src = a.Get("kaynak", "english");
            if (!File.Exists(Path.Combine(game, "patch_lang_" + src + ".xp3")))
            {
                var found = Directory.GetFiles(game, "patch_lang_*.xp3").Select(Path.GetFileName);
                throw new Exception("patch_lang_" + src + ".xp3 bulunamadi. Mevcut dil paketleri: " + string.Join(", ", found));
            }
            if (File.Exists(Path.Combine(dir, "proje.ini")) && !a.Has("zorla"))
                throw new Exception("Bu klasorde zaten bir proje var. Metinleri yenilemek icin 'guncelle' kullanin (veya --zorla).");
            Project.CreateIni(dir, game, src, a.Get("hedef", "turkish"), a.Get("locale", "tr_TR"), a.Get("menu", "&Türkçe"));
            var p = Project.Open(dir);
            p.ExtractAndUpdate(a.Has("ayrinti"));
            Console.WriteLine();
            Console.WriteLine("Proje hazir: " + p.Dir);
            Console.WriteLine("  Cevrilecek dosyalar : " + Path.Combine(p.Dir, "po"));
            Console.WriteLine("  Okunabilir kaynak   : " + p.RefDir);
            return 0;
        }

        static int CmdUpdate(Args a)
        {
            var p = Project.Open(ProjectDir(a, 1));
            p.ExtractAndUpdate(a.Has("ayrinti"));
            return 0;
        }

        static int CmdStats(Args a)
        {
            Project.Open(ProjectDir(a, 1)).Stats(a.Has("dosya"));
            return 0;
        }

        static int PrintReport(Project.Report rep, Args a)
        {
            string log = a.Get("log", null);
            int max = int.Parse(a.Get("max", "60"));
            if (log != null) File.WriteAllLines(log, rep.Lines, new UTF8Encoding(true));
            foreach (var l in rep.Lines.Take(max)) Console.WriteLine(l);
            if (rep.Lines.Count > max) Console.WriteLine("... ve " + (rep.Lines.Count - max) + " satir daha" + (log == null ? " (tamami icin --log dosya.txt)" : ""));
            Console.WriteLine(string.Format("{0} hata, {1} uyari", rep.Errors, rep.Warnings));
            return rep.Errors > 0 ? 3 : 0;
        }

        static int CmdCheck(Args a)
        {
            var rep = new Project.Report();
            Project.Open(ProjectDir(a, 1)).Check(rep);
            return PrintReport(rep, a);
        }

        static int CmdBuild(Args a)
        {
            var p = Project.Open(ProjectDir(a, 1));
            string outPath = a.Get("cikti", null);
            if (a.Has("kur")) outPath = Path.Combine(p.GameDir, p.TargetFileName);
            if (outPath != null && string.Equals(Path.GetFullPath(outPath), Path.GetFullPath(p.SourceArchive), StringComparison.OrdinalIgnoreCase))
                throw new Exception("Cikti, kaynak arsivin uzerine yazamaz: " + outPath);
            var rep = new Project.Report();
            string result = p.Build(outPath, rep, a.Has("yeniden-kodla"));
            PrintReport(rep, a);
            Console.WriteLine("Olusturuldu: " + result + "  (" + new FileInfo(result).Length / (1024 * 1024) + " MB)");
            if (!a.Has("kur"))
                Console.WriteLine("Oyunda denemek icin dosyayi oyun klasorune kopyalayin ya da 'derle --kur' kullanin.");
            else
                Console.WriteLine("Oyunu acip Ayarlar/dil menusunden '" + p.MenuName.Replace("&", "") + "' secin.");
            return 0;
        }

        static int CmdList(Args a)
        {
            using (var x = new Xp3Reader(a.Pos[1]))
            {
                string filter = a.Pos.Count > 2 ? a.Pos[2] : null;
                int n = 0;
                foreach (var e in x.Entries)
                    if (filter == null || WildMatch(e.Name, filter)) { Console.WriteLine("{0,12} {1}", e.OriginalSize, e.Name); n++; }
                Console.WriteLine(n + " / " + x.Entries.Count + " dosya");
            }
            return 0;
        }

        static int CmdExtract(Args a)
        {
            if (a.Pos.Count < 3) throw new Exception("kullanim: arsiv-cikar <arsiv.xp3> <klasor> [filtre]");
            string filter = a.Pos.Count > 3 ? a.Pos[3] : "*";
            bool decode = a.Has("coz");
            int n = 0;
            using (var x = new Xp3Reader(a.Pos[1]))
                foreach (var e in x.Entries)
                {
                    if (!WildMatch(e.Name, filter)) continue;
                    string p = Path.Combine(a.Pos[2], e.Name.Replace('/', Path.DirectorySeparatorChar));
                    Directory.CreateDirectory(Path.GetDirectoryName(p));
                    byte[] data = x.Read(e);
                    if (decode && TextCodec.IsKrEncoded(data)) File.WriteAllText(p, TextCodec.Decode(data), new UTF8Encoding(true));
                    else File.WriteAllBytes(p, data);
                    n++;
                }
            Console.WriteLine(n + " dosya cikarildi -> " + a.Pos[2]);
            return 0;
        }

        static int CmdPack(Args a)
        {
            if (a.Pos.Count < 3) throw new Exception("kullanim: paketle <klasor> <arsiv.xp3>");
            string dir = Path.GetFullPath(a.Pos[1]);
            var files = Directory.GetFiles(dir, "*", SearchOption.AllDirectories)
                .Select(f => new Xp3OutEntry { Name = f.Substring(dir.Length + 1).Replace('\\', '/'), Data = File.ReadAllBytes(f) })
                .ToList();
            Xp3Writer.Write(a.Pos[2], files);
            Console.WriteLine(files.Count + " dosya paketlendi -> " + a.Pos[2]);
            return 0;
        }

        const string TurkishChars = "çÇğĞıİöÖşŞüÜ";

        static int CmdFontInfo(Args a)
        {
            if (a.Pos.Count < 2) throw new Exception("kullanim: font-bilgi <font.ttf>");
            var f = TrueTypeFont.Load(a.Pos[1]);
            Console.WriteLine("Tablolar: " + string.Join(" ", f.Tables.Keys.OrderBy(k => k, StringComparer.Ordinal)));
            Console.WriteLine("Glif sayisi: " + f.Glyphs.Count + ", karakter: " + f.Cmap.Count);
            string chars = a.Get("harfler", TurkishChars + "˘˙¸¨ˆgGsSIicCx");
            foreach (char c in chars)
            {
                int g = f.GlyphOf(c);
                if (g < 0) { Console.WriteLine(string.Format("  {0} U+{1:X4}  YOK", c, (int)c)); continue; }
                var b = f.Box(g);
                string comp = f.IsComposite(g) ? "  bilesik: " + string.Join(" + ", f.Components(g).Select(x => "#" + x[0] + "(" + x[1] + "," + x[2] + ")")) : "";
                Console.WriteLine(string.Format("  {0} U+{1:X4}  glif #{2,-4} genislik {3,4}  kutu x {4}..{5} y {6}..{7}{8}", c, (int)c, g, f.Advance[g], b.XMin, b.XMax, b.YMin, b.YMax, comp));
            }
            return 0;
        }

        static int CmdFontFix(Args a)
        {
            if (a.Pos.Count < 3) throw new Exception("kullanim: font-tamamla <girdi.ttf> <cikti.ttf>");
            var f = TrueTypeFont.Load(a.Pos[1]);
            var missing = TurkishChars.Where(c => f.GlyphOf(c) < 0).ToList();
            Console.WriteLine("Eksik Turkce harfler: " + (missing.Count == 0 ? "yok" : string.Join(" ", missing)));
            if (missing.Count == 0 && !a.Has("zorla")) return 0;
            var added = TurkishFontFixer.Fix(f, Console.WriteLine);
            if (a.Get("ad-eki", "") != "") f.Tables["name"] = RenameFamily(f.Tables["name"], a.Get("ad-eki", ""));
            f.Save(a.Pos[2], added);
            var check = TrueTypeFont.Load(a.Pos[2]);
            var still = TurkishChars.Where(c => check.GlyphOf(c) < 0).ToList();
            Console.WriteLine("Eklenen: " + string.Join(" ", added.Select(c => (char)c)) + "   -> " + a.Pos[2]);
            if (still.Count > 0) Console.WriteLine("Hala eksik: " + string.Join(" ", still));
            return still.Count > 0 ? 3 : 0;
        }

        /// <summary>font-tamamla for every face of a TrueType collection; identical tables are shared again.</summary>
        /// <summary>
        /// Appends a suffix to the family, full, unique and PostScript names of a 'name' table, so the
        /// patched font can be loaded beside the original without the two being confused.
        /// </summary>
        static byte[] RenameFamily(byte[] t, string suffix)
        {
            int count = TrueTypeFont.U16(t, 2), strOff = TrueTypeFont.U16(t, 4);
            var recs = new List<int[]>(); var strs = new List<byte[]>();
            for (int i = 0; i < count; i++)
            {
                int o = 6 + 12 * i;
                int pid = TrueTypeFont.U16(t, o), eid = TrueTypeFont.U16(t, o + 2), lid = TrueTypeFont.U16(t, o + 4), nid = TrueTypeFont.U16(t, o + 6);
                int len = TrueTypeFont.U16(t, o + 8), off = TrueTypeFont.U16(t, o + 10);
                var s = new byte[len]; Buffer.BlockCopy(t, strOff + off, s, 0, len);
                if (nid == 1 || nid == 3 || nid == 4 || nid == 6 || nid == 16 || nid == 18)
                {
                    string add = nid == 6 ? suffix.Replace(" ", "") : suffix;
                    bool wide = pid == 0 || pid == 3;
                    if (pid == 3 && eid != 1 && eid != 0 && eid != 10) wide = false;
                    if (wide) { var e = Encoding.BigEndianUnicode; s = e.GetBytes(e.GetString(s) + add); }
                    else if (pid == 1 && eid == 0) { s = s.Concat(Encoding.ASCII.GetBytes(add)).ToArray(); }
                }
                recs.Add(new[] { pid, eid, lid, nid }); strs.Add(s);
            }
            var w = new MemoryStream();
            Action<int> u16 = v => { w.WriteByte((byte)(v >> 8)); w.WriteByte((byte)v); };
            u16(0); u16(count); u16(6 + 12 * count);
            int p = 0;
            for (int i = 0; i < count; i++) { u16(recs[i][0]); u16(recs[i][1]); u16(recs[i][2]); u16(recs[i][3]); u16(strs[i].Length); u16(p); p += strs[i].Length; }
            foreach (var s in strs) w.Write(s, 0, s.Length);
            return w.ToArray();
        }

        static int CmdFontFixTtc(Args a)
        {
            if (a.Pos.Count < 3) throw new Exception("kullanim: font-tamamla-ttc <girdi.ttc> <cikti.ttc>");
            byte[] src = File.ReadAllBytes(a.Pos[1]);
            if (Encoding.ASCII.GetString(src, 0, 4) != "ttcf") throw new Exception("TTC dosyasi degil");
            int nFaces = (int)TrueTypeFont.U32(src, 8);
            string tmp = Path.Combine(Path.GetTempPath(), "fsn_ttc_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tmp);
            var faces = new List<SortedDictionary<string, byte[]>>();
            var versions = new List<uint>();
            int worst = 0;
            try
            {
                for (int i = 0; i < nFaces; i++)
                {
                    int off = (int)TrueTypeFont.U32(src, 12 + 4 * i);
                    int nt = TrueTypeFont.U16(src, off + 4);
                    // standalone TTF of this face
                    var w = new MemoryStream();
                    var tags = new List<string>(); var datas = new List<byte[]>();
                    for (int t = 0; t < nt; t++)
                    {
                        int o = off + 12 + 16 * t;
                        tags.Add(Encoding.ASCII.GetString(src, o, 4));
                        int to = (int)TrueTypeFont.U32(src, o + 8), tl = (int)TrueTypeFont.U32(src, o + 12);
                        var d = new byte[tl]; Buffer.BlockCopy(src, to, d, 0, tl); datas.Add(d);
                    }
                    string inTtf = Path.Combine(tmp, "yuz" + i + ".ttf"), outTtf = Path.Combine(tmp, "yuz" + i + "_tr.ttf");
                    File.WriteAllBytes(inTtf, BuildSfnt(TrueTypeFont.U32(src, off), tags, datas));
                    var f = TrueTypeFont.Load(inTtf);
                    Console.WriteLine("Yuz " + i + ":");
                    var missing = TurkishChars.Where(c => f.GlyphOf(c) < 0).ToList();
                    Console.WriteLine("  Eksik Turkce harfler: " + (missing.Count == 0 ? "yok" : string.Join(" ", missing)));
                    var added = TurkishFontFixer.Fix(f, s => Console.WriteLine("  " + s.Trim()));
                    f.Save(outTtf, added);
                    var check = TrueTypeFont.Load(outTtf);
                    var still = TurkishChars.Where(c => check.GlyphOf(c) < 0).ToList();
                    if (still.Count > 0) { Console.WriteLine("  Hala eksik: " + string.Join(" ", still)); worst = 3; }
                    byte[] fb = File.ReadAllBytes(outTtf);
                    versions.Add(TrueTypeFont.U32(fb, 0));
                    var dict = new SortedDictionary<string, byte[]>(StringComparer.Ordinal);
                    int n2 = TrueTypeFont.U16(fb, 4);
                    for (int t = 0; t < n2; t++)
                    {
                        int o = 12 + 16 * t;
                        int to = (int)TrueTypeFont.U32(fb, o + 8), tl = (int)TrueTypeFont.U32(fb, o + 12);
                        var d = new byte[tl]; Buffer.BlockCopy(fb, to, d, 0, tl);
                        dict[Encoding.ASCII.GetString(fb, o, 4)] = d;
                    }
                    string suffix = a.Get("ad-eki", "");
                    if (suffix != "" && dict.ContainsKey("name"))
                    {
                        dict["name"] = RenameFamily(dict["name"], suffix);
                        Console.WriteLine("  Ad eki eklendi: '" + suffix + "'");
                    }
                    faces.Add(dict);
                }
            }
            finally { try { Directory.Delete(tmp, true); } catch { } }

            // assemble the collection: header, one table directory per face, shared table data
            var unique = new List<byte[]>();
            var faceRefs = new List<List<KeyValuePair<string, int>>>();
            foreach (var face in faces)
            {
                var refs = new List<KeyValuePair<string, int>>();
                foreach (var kv in face)
                {
                    int idx = unique.FindIndex(u => u.Length == kv.Value.Length && u.SequenceEqual(kv.Value));
                    if (idx < 0) { unique.Add(kv.Value); idx = unique.Count - 1; }
                    refs.Add(new KeyValuePair<string, int>(kv.Key, idx));
                }
                faceRefs.Add(refs);
            }
            int header = 12 + 4 * faces.Count;
            var dirOffsets = new List<int>();
            int pos = header;
            foreach (var r in faceRefs) { dirOffsets.Add(pos); pos += 12 + 16 * r.Count; }
            pos = (pos + 3) & ~3;
            var dataOffsets = new List<int>();
            foreach (var u in unique) { dataOffsets.Add(pos); pos += (u.Length + 3) & ~3; }
            var outb = new byte[pos];
            Buffer.BlockCopy(Encoding.ASCII.GetBytes("ttcf"), 0, outb, 0, 4);
            TrueTypeFont.W32(outb, 4, 0x00010000);
            TrueTypeFont.W32(outb, 8, (uint)faces.Count);
            for (int i = 0; i < faces.Count; i++) TrueTypeFont.W32(outb, 12 + 4 * i, (uint)dirOffsets[i]);
            for (int i = 0; i < faces.Count; i++)
            {
                int d = dirOffsets[i], n = faceRefs[i].Count;
                int es = (int)Math.Floor(Math.Log(n, 2));
                TrueTypeFont.W32(outb, d, versions[i]);
                TrueTypeFont.W16(outb, d + 4, n); TrueTypeFont.W16(outb, d + 6, (1 << es) * 16);
                TrueTypeFont.W16(outb, d + 8, es); TrueTypeFont.W16(outb, d + 10, n * 16 - (1 << es) * 16);
                for (int t = 0; t < n; t++)
                {
                    int o = d + 12 + 16 * t;
                    var kv = faceRefs[i][t];
                    Buffer.BlockCopy(Encoding.ASCII.GetBytes(kv.Key), 0, outb, o, 4);
                    TrueTypeFont.W32(outb, o + 4, TableChecksum(unique[kv.Value]));
                    TrueTypeFont.W32(outb, o + 8, (uint)dataOffsets[kv.Value]);
                    TrueTypeFont.W32(outb, o + 12, (uint)unique[kv.Value].Length);
                }
            }
            for (int u = 0; u < unique.Count; u++) Buffer.BlockCopy(unique[u], 0, outb, dataOffsets[u], unique[u].Length);
            File.WriteAllBytes(a.Pos[2], outb);
            Console.WriteLine(string.Format("{0} yuz, {1} ortak tablo -> {2} ({3:N0} bayt)", faces.Count, unique.Count, a.Pos[2], outb.Length));
            return worst;
        }

        static byte[] BuildSfnt(uint version, List<string> tags, List<byte[]> datas)
        {
            int n = tags.Count, es = (int)Math.Floor(Math.Log(n, 2));
            int pos = 12 + 16 * n;
            var offs = new List<int>();
            foreach (var d in datas) { offs.Add(pos); pos += (d.Length + 3) & ~3; }
            var b = new byte[pos];
            TrueTypeFont.W32(b, 0, version); TrueTypeFont.W16(b, 4, n); TrueTypeFont.W16(b, 6, (1 << es) * 16);
            TrueTypeFont.W16(b, 8, es); TrueTypeFont.W16(b, 10, n * 16 - (1 << es) * 16);
            for (int i = 0; i < n; i++)
            {
                int o = 12 + 16 * i;
                Buffer.BlockCopy(Encoding.ASCII.GetBytes(tags[i]), 0, b, o, 4);
                TrueTypeFont.W32(b, o + 4, TableChecksum(datas[i]));
                TrueTypeFont.W32(b, o + 8, (uint)offs[i]);
                TrueTypeFont.W32(b, o + 12, (uint)datas[i].Length);
                Buffer.BlockCopy(datas[i], 0, b, offs[i], datas[i].Length);
            }
            return b;
        }

        static uint TableChecksum(byte[] b)
        {
            uint sum = 0;
            for (int i = 0; i < b.Length; i += 4)
            {
                uint v = 0;
                for (int k = 0; k < 4; k++) v = (v << 8) | (i + k < b.Length ? b[i + k] : (byte)0);
                sum += v;
            }
            return sum;
        }

        static int CmdDecode(Args a)
        {
            if (a.Pos.Count < 3) throw new Exception("kullanim: coz <dosya> <cikti>");
            File.WriteAllText(a.Pos[2], TextCodec.Decode(File.ReadAllBytes(a.Pos[1])), new UTF8Encoding(true));
            return 0;
        }

        internal static bool WildMatch(string name, string pattern)
        {
            foreach (var pat in pattern.Split(';'))
            {
                string re = "^" + Regex.Escape(pat.Trim()).Replace("\\*", ".*").Replace("\\?", ".") + "$";
                if (Regex.IsMatch(name, re, RegexOptions.IgnoreCase)) return true;
            }
            return false;
        }
    }

    /// <summary>Tiny argument parser: positional args + --flag / --key value.</summary>
    class Args
    {
        public List<string> Pos = new List<string>();
        Dictionary<string, string> opts = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        static readonly HashSet<string> Flags = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            { "kur", "dosya", "zorla", "ayrinti", "coz", "debug", "yardim", "help", "h", "yeniden-kodla" };

        public Args(string[] argv)
        {
            for (int i = 0; i < argv.Length; i++)
            {
                string s = argv[i];
                if (s.StartsWith("--") || (s.StartsWith("-") && s.Length == 2))
                {
                    string k = s.TrimStart('-');
                    int eq = k.IndexOf('=');
                    if (eq > 0) { opts[k.Substring(0, eq)] = k.Substring(eq + 1); continue; }
                    if (Flags.Contains(k) || i + 1 >= argv.Length) opts[k] = "";
                    else opts[k] = argv[++i];
                }
                else Pos.Add(s);
            }
        }

        public bool Has(string k) { return opts.ContainsKey(k); }
        public string Get(string k, string def) { string v; return opts.TryGetValue(k, out v) ? v : def; }
    }
}
