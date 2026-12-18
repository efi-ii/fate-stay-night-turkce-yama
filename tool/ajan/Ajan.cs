// ajan.exe — Çeviri ajanları için yardımcı: iş dağıtma (kilit), parça çıkarma, çeviri yazma + doğrulama.
// Derleme: tool\build.ps1 (Po.cs ile birlikte derlenir)
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace FsnCeviri
{
    static class Ajan
    {
        static string Root;      // proje kökü (ceviri klasörünün bir üstü)
        static string PoDir;     // ceviri\po
        static string LockDir;   // ilerleme\kilit
        static string LogFile;   // ilerleme\gunluk.txt
        static readonly TimeSpan StaleLock = TimeSpan.FromMinutes(90);

        static int Main(string[] argv)
        {
            Console.OutputEncoding = new UTF8Encoding(false);
            Root = FindRoot();
            PoDir = Path.Combine(Root, "ceviri", "po");
            LockDir = Path.Combine(Root, "ilerleme", "kilit");
            LogFile = Path.Combine(Root, "ilerleme", "gunluk.txt");
            Directory.CreateDirectory(LockDir);
            if (argv.Length == 0) { Usage(); return 1; }
            try
            {
                var rest = argv.Skip(1).ToArray();
                switch (argv[0])
                {
                    case "al": return CmdClaim(rest);
                    case "parca": return CmdChunk(rest);
                    case "yaz": return CmdWrite(rest);
                    case "birak": return CmdRelease(rest);
                    case "durum": return CmdStatus();
                    case "kilit-temizle": return CmdClearLocks();
                    case "tm": return CmdTm(rest);
                    case "sira": return CmdOrder();
                    default: Usage(); return 1;
                }
            }
            catch (Exception ex) { Console.Error.WriteLine("HATA: " + ex.Message); return 2; }
        }

        static void Usage()
        {
            Console.WriteLine(@"ajan.exe komutlari:
  al <ajan-adi>                 Siradaki bos (kilitsiz, cevrilmemis satiri olan) dosyayi kilitleyip yolunu yazar
  parca <po> [adet]             Siradaki cevrilmemis 'adet' (vars. 60) satiri + onceki baglami yazar
  yaz <po> <ceviri.txt>         Ceviri dosyasini dogrulayip PO'ya yazar (hatali satirlar yazilmaz)
  birak <po>                    Dosyanin kilidini kaldirir
  durum                         Genel ilerleme + aktif kilitler
  kilit-temizle                 Tum kilitleri siler (yeni oturum baslarken, hicbir ajan calismiyorken)
  tm                            Ayni Ingilizce metni baska yerde cevrilmis bos satirlari otomatik doldurur
  sira                          Dosya sirasini gosterir");
        }

        static string FindRoot()
        {
            var d = new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);
            while (d != null)
            {
                if (Directory.Exists(Path.Combine(d.FullName, "ceviri", "po"))) return d.FullName;
                d = d.Parent;
            }
            throw new Exception("proje koku bulunamadi");
        }

        // ------------------------------------------------------------ dosya sırası
        static int Kanji(string s)
        {
            string digits = "〇一二三四五六七八九";
            int total = 0, cur = 0;
            foreach (char c in s)
            {
                int i = digits.IndexOf(c);
                if (i >= 0) cur = i;
                else if (c == '十') { total += (cur == 0 ? 1 : cur) * 10; cur = 0; }
            }
            return total + cur;
        }

        static string[] RouteOrder = { "プロローグ", "セイバールート", "セイバーエピローグ", "凛ルート", "凛エピローグ",
            "桜ルート", "桜エピローグ", "ラストエピソード", "タイガー" };

        static Tuple<int, int, int, int, string> SortKey(string rel)
        {
            string name = Path.GetFileNameWithoutExtension(rel);
            int group = 50;
            if (rel.StartsWith("arayuz")) group = 90;
            else if (rel.StartsWith("hikaye" + Path.DirectorySeparatorChar + "h")) group = 70;
            else if (name.StartsWith("体験版")) group = 80;
            int route = RouteOrder.Length;
            for (int i = 0; i < RouteOrder.Length; i++) if (name.StartsWith(RouteOrder[i])) { route = i; break; }
            var m = Regex.Match(name, @"([〇一二三四五六七八九十]+)日目");
            int day = m.Success ? Kanji(m.Groups[1].Value) : 0;
            var m2 = Regex.Match(name, @"-(\d+)$");
            int sub = m2.Success ? int.Parse(m2.Groups[1].Value) : -1;
            if (name.EndsWith("2") && !m2.Success) sub = 2;
            return Tuple.Create(group, route, day, sub, name);
        }

        static List<string> AllFiles()
        {
            return Directory.GetFiles(PoDir, "*.po", SearchOption.AllDirectories)
                .Select(f => f.Substring(PoDir.Length + 1))
                .Where(r => !r.EndsWith("settings.po"))
                .OrderBy(r => SortKey(r)).ToList();
        }

        static string Full(string po)
        {
            if (File.Exists(po)) return Path.GetFullPath(po);
            string p = Path.Combine(PoDir, po);
            if (File.Exists(p)) return p;
            throw new Exception("dosya yok: " + po);
        }
        static string Rel(string full) { return full.Substring(PoDir.Length + 1); }
        static string LockPath(string rel) { return Path.Combine(LockDir, rel.Replace(Path.DirectorySeparatorChar, '_') + ".lock"); }

        static int Untranslated(PoFile po) { return po.Messages.Count(e => !e.IsTranslated && e.Id.Length > 0); }

        static void Log(string msg)
        {
            File.AppendAllText(LogFile, DateTime.Now.ToString("yyyy-MM-dd HH:mm") + "  " + msg + "\r\n", new UTF8Encoding(false));
        }

        // ------------------------------------------------------------ al
        static int CmdClaim(string[] a)
        {
            string who = a.Length > 0 ? a[0] : "ajan";
            foreach (var rel in AllFiles())
            {
                string lp = LockPath(rel);
                if (File.Exists(lp))
                {
                    if (DateTime.Now - File.GetLastWriteTime(lp) < StaleLock) continue;
                    try { File.Delete(lp); } catch { continue; }
                }
                var po = PoFile.Load(Path.Combine(PoDir, rel));
                int left = Untranslated(po);
                if (left == 0) continue;
                try
                {
                    using (var fs = new FileStream(lp, FileMode.CreateNew, FileAccess.Write))
                    {
                        var b = Encoding.UTF8.GetBytes(who + " " + DateTime.Now.ToString("s"));
                        fs.Write(b, 0, b.Length);
                    }
                }
                catch (IOException) { continue; }
                Log(who + " aldi: " + rel + " (" + left + " satir)");
                Console.WriteLine(Path.Combine(PoDir, rel));
                Console.WriteLine("# kalan satir: " + left + " / " + po.Messages.Count());
                return 0;
            }
            Console.WriteLine("BITTI: alinacak dosya kalmadi.");
            return 3;
        }

        static int CmdRelease(string[] a)
        {
            string rel = Rel(Full(a[0]));
            string lp = LockPath(rel);
            if (File.Exists(lp)) File.Delete(lp);
            var po = PoFile.Load(Full(a[0]));
            Log("birakildi: " + rel + " (kalan " + Untranslated(po) + ")");
            Console.WriteLine("kilit kaldirildi: " + rel);
            return 0;
        }

        static int CmdClearLocks()
        {
            int n = 0;
            foreach (var f in Directory.GetFiles(LockDir, "*.lock")) { File.Delete(f); n++; }
            Console.WriteLine(n + " kilit silindi.");
            return 0;
        }

        // ------------------------------------------------------------ parca
        static string Enc(string s) { return s.Replace("\\", "\\\\").Replace("\n", "\\n"); }
        static string Dec(string s)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < s.Length; i++)
            {
                if (s[i] == '\\' && i + 1 < s.Length)
                {
                    if (s[i + 1] == 'n') { sb.Append('\n'); i++; continue; }
                    if (s[i + 1] == '\\') { sb.Append('\\'); i++; continue; }
                }
                sb.Append(s[i]);
            }
            return sb.ToString();
        }

        static string Speaker(PoEntry e)
        {
            foreach (var c in e.ExtractedComments)
            {
                var m = Regex.Match(c, @"^ses:\s*\S+\s*\((.*)\)");
                if (m.Success) return m.Groups[1].Value;
                if (c.StartsWith("karakter adi")) return c;
            }
            return null;
        }

        static int CmdChunk(string[] a)
        {
            string full = Full(a[0]);
            int n = a.Length > 1 ? int.Parse(a[1]) : 60;
            var po = PoFile.Load(full);
            var msgs = po.Messages.ToList();
            int first = msgs.FindIndex(e => !e.IsTranslated && e.Id.Length > 0);
            if (first < 0) { Console.WriteLine("BITTI: bu dosyada cevrilmemis satir yok."); return 3; }
            var sb = new StringBuilder();
            sb.AppendLine("### DOSYA: " + Rel(full) + "   kalan: " + Untranslated(po) + " / " + msgs.Count);
            sb.AppendLine("### BAGLAM (onceki satirlar, CEVIRMEYIN)");
            for (int i = Math.Max(0, first - 6); i < first; i++)
            {
                var e = msgs[i];
                sb.AppendLine("EN: " + Enc(e.Id));
                if (e.IsTranslated) sb.AppendLine("TR: " + Enc(e.Translation));
            }
            sb.AppendLine("### CEVRILECEK");
            int count = 0;
            for (int i = first; i < msgs.Count && count < n; i++)
            {
                var e = msgs[i];
                if (e.IsTranslated || e.Id.Length == 0) continue;
                string sp = Speaker(e);
                sb.Append('@').Append(i);
                if (sp != null) sb.Append("  {").Append(sp).Append('}');
                if (e.IsFuzzy && e.Translation.Length > 0) sb.Append("  (eski ceviri: ").Append(Enc(e.Translation)).Append(')');
                sb.AppendLine();
                sb.AppendLine(Enc(e.Id));
                count++;
            }
            Console.Write(sb.ToString());
            return 0;
        }

        // ------------------------------------------------------------ yaz + doğrulama
        static readonly Regex TagRx = new Regex(@"\[\[|\[(?:[^\[\]""]|""[^""]*"")*\]");
        static readonly Regex FmtRx = new Regex(@"%[sd%]");

        static List<string> Tags(string s)
        {
            return TagRx.Matches(s).Cast<Match>().Select(m => m.Value)
                .Where(t => !Regex.IsMatch(t, @"^\[line\d+\]$"))
                .Select(t => t.StartsWith("[ruby ") ? "[ruby text=…]"   // ruby içeriği çevrilebilir
                          : t.StartsWith("[align ") ? Regex.Replace(t, @"(text|textforlength)=(?:""[^""]*""|[^\s\]]+)", m => m.Groups[1].Value.ToLowerInvariant() + "=…", RegexOptions.IgnoreCase) // tabela yazıları (tırnaklı/tırnaksız)
                          : t)
                .ToList();
        }

        static string Validate(string en, string tr)
        {
            if (tr.Trim().Length == 0) return "bos ceviri";
            var te = Tags(en); var tt = Tags(tr);
            var se = string.Join("|", te.OrderBy(x => x, StringComparer.Ordinal));
            var st = string.Join("|", tt.OrderBy(x => x, StringComparer.Ordinal));
            if (se != st) return "etiketler uyusmuyor. Ingilizce: " + string.Join(" ", te) + "  Turkce: " + string.Join(" ", tt);
            // if/else/endif sırası aynı olmalı
            var oe = te.Where(t => t.StartsWith("[if") || t == "[else]" || t == "[endif]").Select(t => t.StartsWith("[if") ? "if" : t);
            var ot = tt.Where(t => t.StartsWith("[if") || t == "[else]" || t == "[endif]").Select(t => t.StartsWith("[if") ? "if" : t);
            if (!oe.SequenceEqual(ot)) return "[if]/[else]/[endif] sirasi bozuk";
            if (FmtRx.Matches(en).Count != FmtRx.Matches(tr).Count) return "%s/%d sayisi uyusmuyor";
            string stripped = TagRx.Replace(tr, "");
            if (stripped.Contains("[") || stripped.Contains("]")) return "tek basina [ veya ] var (koseli parantez icin [[ kullanin)";
            return null;
        }

        static int CmdWrite(string[] a)
        {
            string full = Full(a[0]);
            var po = PoFile.Load(full);
            var msgs = po.Messages.ToList();
            var lines = File.ReadAllLines(a[1], Encoding.UTF8);
            int ok = 0; var errors = new List<string>();
            for (int i = 0; i < lines.Length; i++)
            {
                var m = Regex.Match(lines[i].Trim().TrimStart('﻿'), @"^@(\d+)\b");
                if (!m.Success) continue;
                int idx = int.Parse(m.Groups[1].Value);
                // çeviri: bir sonraki boş olmayan satır
                int j = i + 1;
                while (j < lines.Length && lines[j].Trim().Length == 0) j++;
                if (j >= lines.Length || Regex.IsMatch(lines[j].Trim(), @"^@\d+\b")) { errors.Add("@" + idx + ": ceviri satiri yok"); continue; }
                string tr = Dec(lines[j].Trim());
                i = j;
                if (idx < 0 || idx >= msgs.Count) { errors.Add("@" + idx + ": gecersiz numara"); continue; }
                var e = msgs[idx];
                // orijinalin baş/son boşluklarını koru
                string lead = e.Id.Substring(0, e.Id.Length - e.Id.TrimStart().Length);
                string trail = e.Id.Substring(e.Id.TrimEnd().Length);
                tr = lead + tr.Trim() + trail;
                string err = Validate(e.Id, tr);
                if (err != null) { errors.Add("@" + idx + ": " + err + "\n     EN: " + Enc(e.Id)); continue; }
                e.Translation = tr;
                e.Flags.Remove("fuzzy");
                ok++;
            }
            po.Save(full);
            string lp = LockPath(Rel(full));
            if (File.Exists(lp)) File.SetLastWriteTime(lp, DateTime.Now);
            Console.WriteLine("yazildi: " + ok + " satir.  hatali: " + errors.Count + ".  dosyada kalan: " + Untranslated(po));
            foreach (var er in errors) Console.WriteLine("  " + er);
            if (errors.Count > 0) Console.WriteLine("Hatali satirlar yazilmadi; 'parca' komutu onlari tekrar verecek, duzeltip yeniden yazin.");
            return errors.Count > 0 ? 4 : 0;
        }

        // ------------------------------------------------------------ durum / tm / sira
        static int CmdStatus()
        {
            int total = 0, done = 0, files = 0, filesDone = 0;
            foreach (var rel in AllFiles())
            {
                var po = PoFile.Load(Path.Combine(PoDir, rel));
                int t = po.Messages.Count(e => e.Id.Length > 0);
                int d = t - Untranslated(po);
                total += t; done += d; files++; if (d == t) filesDone++;
            }
            Console.WriteLine(string.Format("Toplam: {0}/{1} satir (%{2:0.0}), {3}/{4} dosya tamam", done, total, 100.0 * done / Math.Max(1, total), filesDone, files));
            var locks = Directory.GetFiles(LockDir, "*.lock");
            Console.WriteLine("Aktif kilit: " + locks.Length);
            foreach (var l in locks)
                Console.WriteLine("  " + Path.GetFileNameWithoutExtension(l) + "  <- " + File.ReadAllText(l) + "  (son islem " + File.GetLastWriteTime(l).ToString("HH:mm") + ")");
            return 0;
        }

        static int CmdTm(string[] a)
        {
            var mem = new Dictionary<string, string>();
            var all = AllFiles();
            foreach (var rel in all)
                foreach (var e in PoFile.Load(Path.Combine(PoDir, rel)).Messages)
                    if (e.IsTranslated && e.Id.Length > 0 && !mem.ContainsKey(e.Id)) mem[e.Id] = e.Translation;
            int filled = 0;
            foreach (var rel in all)
            {
                if (File.Exists(LockPath(rel))) continue; // ajan üzerinde çalışıyor
                string p = Path.Combine(PoDir, rel);
                var po = PoFile.Load(p); int f = 0;
                foreach (var e in po.Messages)
                {
                    string t;
                    if (!e.IsTranslated && e.Id.Length > 0 && mem.TryGetValue(e.Id, out t)) { e.Translation = t; e.Flags.Remove("fuzzy"); f++; }
                }
                if (f > 0) { po.Save(p); filled += f; }
            }
            Console.WriteLine("TM ile doldurulan satir: " + filled);
            return 0;
        }

        static int CmdOrder()
        {
            foreach (var rel in AllFiles()) Console.WriteLine(rel);
            return 0;
        }
    }
}
