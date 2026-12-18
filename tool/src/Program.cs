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
            f.Save(a.Pos[2], added);
            var check = TrueTypeFont.Load(a.Pos[2]);
            var still = TurkishChars.Where(c => check.GlyphOf(c) < 0).ToList();
            Console.WriteLine("Eklenen: " + string.Join(" ", added.Select(c => (char)c)) + "   -> " + a.Pos[2]);
            if (still.Count > 0) Console.WriteLine("Hala eksik: " + string.Join(" ", still));
            return still.Count > 0 ? 3 : 0;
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
