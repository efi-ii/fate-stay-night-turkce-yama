using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace FsnCeviri
{
    /// <summary>
    /// Translation project layout:
    ///   proje.ini              settings (game folder, source language, target language...)
    ///   kaynak/                readable (decoded, UTF-8) copies of the source patch's text files - reference only
    ///   po/hikaye/**.po        story text, one PO per .ks script
    ///   po/arayuz/*.po         menus, choices, status screen (translation.po, settings.po) and character names
    ///   ekler/                 files placed here replace / are added to the built archive (images, fonts, dic...)
    ///   cikti/                 build output
    /// </summary>
    public class Project
    {
        public string Dir;
        public Dictionary<string, string> Ini = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        public string GameDir { get { return Ini["oyun"]; } }
        public string SourceLang { get { return Ini["kaynak"]; } }
        public string TargetLang { get { return Ini["hedef"]; } }
        public string Locale { get { return Get("locale", "tr_TR"); } }
        public string MenuName { get { return Get("menu_adi", "&Türkçe"); } }
        public string SourceArchive { get { return Path.Combine(GameDir, "patch_lang_" + SourceLang + ".xp3"); } }
        public string TargetFileName { get { return "patch_lang_" + TargetLang + ".xp3"; } }

        public string StoryPoDir { get { return Path.Combine(Dir, "po", "hikaye"); } }
        public string UiPoDir { get { return Path.Combine(Dir, "po", "arayuz"); } }
        public string RefDir { get { return Path.Combine(Dir, "kaynak"); } }
        public string ExtraDir { get { return Path.Combine(Dir, "ekler"); } }

        const string CharaDic = "chara2displayname.dic";
        const string CharaPo = "karakterler.po";
        static readonly string[] UiPoNames = { "translation.po", "settings.po" };
        static readonly string[] TextExts = { ".ks", ".po", ".dic", ".tjs", ".txt", ".fcf", ".csv", ".ini" };

        string Get(string k, string def) { string v; return Ini.TryGetValue(k, out v) && v.Length > 0 ? v : def; }

        public static Project Open(string dir)
        {
            var p = new Project { Dir = Path.GetFullPath(dir) };
            string ini = Path.Combine(p.Dir, "proje.ini");
            if (!File.Exists(ini)) throw new Exception("proje.ini bulunamadi: " + ini + "  (once 'fsnceviri baslat' calistirin)");
            foreach (var line in File.ReadAllLines(ini, Encoding.UTF8))
            {
                var l = line.Trim();
                if (l.Length == 0 || l[0] == '#' || l[0] == ';') continue;
                int eq = l.IndexOf('=');
                if (eq > 0) p.Ini[l.Substring(0, eq).Trim()] = l.Substring(eq + 1).Trim();
            }
            foreach (var k in new[] { "oyun", "kaynak", "hedef" })
                if (!p.Ini.ContainsKey(k)) throw new Exception("proje.ini icinde '" + k + "' eksik");
            return p;
        }

        public static void CreateIni(string dir, string game, string source, string target, string locale, string menu)
        {
            Directory.CreateDirectory(dir);
            var sb = new StringBuilder();
            sb.AppendLine("# fsnceviri proje ayarlari");
            sb.AppendLine("# Oyun klasoru (patch_lang_*.xp3 dosyalarinin oldugu yer)");
            sb.AppendLine("oyun=" + game);
            sb.AppendLine("# Cevirinin kaynagi: english veya english-retrans (patch_lang_<kaynak>.xp3)");
            sb.AppendLine("kaynak=" + source);
            sb.AppendLine("# Olusacak dil paketinin adi -> patch_lang_<hedef>.xp3  (sadece a-z 0-9 -)");
            sb.AppendLine("hedef=" + target);
            sb.AppendLine("# Windows dili bununla eslesirse oyun ilk acilista bu dili secer");
            sb.AppendLine("locale=" + locale);
            sb.AppendLine("# Oyun ici dil menusunde gorunen ad (& = kisayol harfi)");
            sb.AppendLine("menu_adi=" + menu);
            File.WriteAllText(Path.Combine(dir, "proje.ini"), sb.ToString(), new UTF8Encoding(false));
        }

        // =================================================================== init / update
        public void ExtractAndUpdate(bool verbose)
        {
            if (!File.Exists(SourceArchive)) throw new Exception("Kaynak arsiv yok: " + SourceArchive);
            Directory.CreateDirectory(ExtraDir);
            int nScripts = 0, nUnits = 0, nKept = 0, nFuzzy = 0;
            var written = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            using (var x = new Xp3Reader(SourceArchive))
            {
                Console.WriteLine("Kaynak: " + SourceArchive + "  (" + x.Entries.Count + " dosya)");
                foreach (var e in x.Entries)
                {
                    string ext = Path.GetExtension(e.Name).ToLowerInvariant();
                    if (!TextExts.Contains(ext)) continue;
                    byte[] data = x.Read(e);
                    string text = TextCodec.Decode(data);
                    string refPath = Path.Combine(RefDir, e.Name.Replace('/', '\\'));
                    Directory.CreateDirectory(Path.GetDirectoryName(refPath));
                    File.WriteAllText(refPath, text, new UTF8Encoding(true));

                    if (ext == ".ks")
                    {
                        var ks = new KsScript(TextCodec.DecodeRaw(data));
                        if (ks.Units.Count == 0) continue;
                        var po = BuildStoryPo(e.Name, ks);
                        string poPath = StoryPoPath(e.Name);
                        int kept, fuzzy;
                        Merge(po, poPath, out kept, out fuzzy);
                        po.Save(poPath);
                        written.Add(Path.GetFullPath(poPath));
                        nScripts++; nUnits += ks.Units.Count; nKept += kept; nFuzzy += fuzzy;
                        if (verbose) Console.WriteLine("  " + e.Name + ": " + ks.Units.Count + " satir");
                    }
                    else if (UiPoNames.Contains(Path.GetFileName(e.Name).ToLowerInvariant()))
                    {
                        var po = BuildUiPo(PoFile.Parse(text));
                        string poPath = Path.Combine(UiPoDir, Path.GetFileName(e.Name).ToLowerInvariant());
                        int kept, fuzzy;
                        Merge(po, poPath, out kept, out fuzzy);
                        po.Save(poPath);
                        nKept += kept; nFuzzy += fuzzy;
                        Console.WriteLine("  arayuz: " + Path.GetFileName(poPath) + " (" + po.Messages.Count() + " girdi)");
                    }
                    else if (Path.GetFileName(e.Name).ToLowerInvariant() == CharaDic)
                    {
                        var po = BuildCharaPo(text);
                        string poPath = Path.Combine(UiPoDir, CharaPo);
                        int kept, fuzzy;
                        Merge(po, poPath, out kept, out fuzzy);
                        po.Save(poPath);
                        nKept += kept; nFuzzy += fuzzy;
                        Console.WriteLine("  arayuz: " + CharaPo + " (" + po.Messages.Count() + " girdi)");
                    }
                }
            }
            Console.WriteLine(string.Format("Hikaye: {0} script, {1} metin satiri.", nScripts, nUnits));
            if (Directory.Exists(StoryPoDir))
            {
                var orphans = Directory.GetFiles(StoryPoDir, "*.po", SearchOption.AllDirectories)
                    .Where(f => !written.Contains(Path.GetFullPath(f))).ToList();
                if (orphans.Count > 0)
                {
                    Console.WriteLine("Dikkat: su po dosyalarinin scripti kaynakta yok (derlemede kullanilmaz, isterseniz silin):");
                    foreach (var o in orphans) Console.WriteLine("  " + o.Substring(Dir.Length + 1));
                }
            }
            if (nKept > 0) Console.WriteLine(string.Format("Mevcut ceviriler korundu: {0}  (kaynagi degistigi icin 'fuzzy' isaretlenen: {1})", nKept, nFuzzy));
        }

        string StoryPoPath(string ksName)
        {
            return Path.Combine(StoryPoDir, Path.ChangeExtension(ksName.Replace('/', '\\'), ".po"));
        }

        PoFile BuildStoryPo(string ksName, KsScript ks)
        {
            var po = new PoFile();
            po.Entries.Add(MakeHeader(ksName));
            foreach (var u in ks.Units)
            {
                var e = new PoEntry { Context = u.Context, Id = u.Source };
                e.References.Add(ksName + ":" + (u.Line + 1));
                if (u.Voice != null) e.ExtractedComments.Add("ses: " + u.Voice + "  (" + SpeakerHint(u.Voice) + ")");
                if (u.Kind == UnitKind.AlignText) e.ExtractedComments.Add("ortali metin (@align)");
                po.Entries.Add(e);
            }
            return po;
        }

        static readonly Dictionary<string, string> Speakers = new Dictionary<string, string>
        {
            {"shi","Shirou"},{"sak","Sakura"},{"sab","Saber"},{"rin","Rin"},{"iri","Illya"},{"tai","Taiga"},
            {"ara","Archer"},{"arc","Archer"},{"lan","Lancer"},{"rid","Rider"},{"cas","Caster"},{"ass","Assassin"},
            {"ber","Berserker"},{"gil","Gilgamesh"},{"kot","Kotomine"},{"shn","Shinji"},{"shj","Shinji"},{"zou","Zouken"},
            {"kuz","Kuzuki"},{"iss","Issei"},{"aya","Ayako"},{"kir","Kiritsugu"},{"hsn","Hassan"},{"has","Hassan"},
            {"mak","Makidera"},{"him","Himuro"},{"sae","Saegusa"},{"hun","Hassan"},{"tig","Taiga"},{"ili","Illya"},
        };

        static string SpeakerHint(string voice)
        {
            var m = Regex.Match(voice, @"_([a-z]{3})_");
            string who;
            if (m.Success && Speakers.TryGetValue(m.Groups[1].Value, out who)) return who;
            return m.Success ? m.Groups[1].Value : "?";
        }

        PoEntry MakeHeader(string what)
        {
            var h = new PoEntry { Id = "" };
            h.TranslatorComments.Add("Fate/stay night Realta Nua - " + what);
            h.TranslatorComments.Add("Kaynak dil: " + SourceLang + "  ->  Hedef: " + TargetLang);
            h.Translation = "Project-Id-Version: fsn " + what + "\n" +
                            "Language: " + Locale.Split('_')[0] + "\n" +
                            "MIME-Version: 1.0\n" +
                            "Content-Type: text/plain; charset=UTF-8\n" +
                            "Content-Transfer-Encoding: 8bit\n" +
                            "Plural-Forms: nplurals=2; plural=(n != 1);\n";
            return h;
        }

        // UI po: the game's PO is keyed by the Japanese msgid; translators get the English text as msgid.
        static string UiKey(PoEntry src) { return (src.Context != null ? src.Context + "|" : "") + src.Id; }
        static bool IsForcedUi(PoEntry src) { return src.Context == "locale" || src.Context == "language_menu_name"; }

        PoFile BuildUiPo(PoFile src)
        {
            var po = new PoFile();
            po.Entries.Add(MakeHeader("arayuz"));
            foreach (var s in src.Messages)
            {
                if (IsForcedUi(s)) continue; // set from proje.ini
                var e = new PoEntry { Context = UiKey(s) };
                e.References.AddRange(s.References);
                if (s.Context != null) e.ExtractedComments.Add("anahtar: " + s.Context);
                e.ExtractedComments.Add("ja: " + s.Id.Replace("\n", "\\n"));
                if (s.IdPlural != null)
                {
                    e.Id = s.Str.Count > 0 && s.Str[0].Length > 0 ? s.Str[0] : s.Id;
                    e.IdPlural = s.Str.Count > 1 && s.Str[1].Length > 0 ? s.Str[1] : s.IdPlural;
                    e.Str = new List<string> { "", "" };
                }
                else
                {
                    e.Id = s.Translation.Length > 0 ? s.Translation : s.Id;
                }
                po.Entries.Add(e);
            }
            return po;
        }

        // chara2displayname.dic:   "セイバー" => ["Saber", "Saber's"],
        static readonly Regex DicLine = new Regex(@"^(\s*)""((?:[^""\\]|\\.)*)""(\s*=>\s*)\[(.*)\](\s*,?\s*)$");
        static readonly Regex DicStr = new Regex(@"""((?:[^""\\]|\\.)*)""");
        static string TjsUnescape(string s) { return s.Replace("\\\"", "\"").Replace("\\\\", "\\"); }
        static string TjsEscape(string s) { return s.Replace("\\", "\\\\").Replace("\"", "\\\""); }

        PoFile BuildCharaPo(string text)
        {
            var po = new PoFile();
            po.Entries.Add(MakeHeader("karakter adlari"));
            foreach (var line in text.Replace("\r\n", "\n").Split('\n'))
            {
                var m = DicLine.Match(line);
                if (!m.Success) continue;
                string key = TjsUnescape(m.Groups[2].Value);
                var vals = DicStr.Matches(m.Groups[4].Value).Cast<Match>().Select(x => TjsUnescape(x.Groups[1].Value)).ToList();
                for (int i = 0; i < vals.Count; i++)
                {
                    var e = new PoEntry { Context = key + "|" + i, Id = vals[i] };
                    e.ExtractedComments.Add(i == 0 ? "karakter adi (yalin hali)" : "karakter adi - ingilizce iyelik hali (…'s); Turkcede ornegin: Saber'in");
                    po.Entries.Add(e);
                }
            }
            return po;
        }

        /// <summary>Copies translations from an existing PO into a freshly generated one.</summary>
        static void Merge(PoFile fresh, string oldPath, out int kept, out int fuzzy)
        {
            kept = 0; fuzzy = 0;
            if (!File.Exists(oldPath)) return;
            var old = PoFile.Load(oldPath).ByContext();
            foreach (var e in fresh.Messages)
            {
                PoEntry o;
                if (e.Context == null || !old.TryGetValue(e.Context, out o)) continue;
                if (o.Str.All(s => s.Length == 0)) continue;
                for (int i = 0; i < e.Str.Count && i < o.Str.Count; i++) e.Str[i] = o.Str[i];
                e.TranslatorComments.AddRange(o.TranslatorComments);
                kept++;
                if (o.Id != e.Id || o.IsFuzzy) { e.Flags.Add("fuzzy"); fuzzy++; }
            }
        }

        // =================================================================== validation
        public class Report
        {
            public int Errors, Warnings;
            public List<string> Lines = new List<string>();
            public void Add(bool err, string where, string msg)
            {
                if (err) Errors++; else Warnings++;
                Lines.Add((err ? "HATA   " : "uyari  ") + where + ": " + msg);
            }
        }

        static readonly Regex Placeholder = new Regex(@"%(\d+\$)?[-+0#]*\d*(\.\d+)?[sdifxXcu%]");

        /// <summary>Returns the text to put into the script for this unit (translation, or null = keep source).</summary>
        static string ResolveStory(KsUnit u, PoEntry e, Report rep, string file)
        {
            if (e == null || !e.IsTranslated) return null;
            string where = file + ":" + (u.Line + 1) + " [" + u.Context + "]";
            if (e.Id != u.Source)
            {
                rep.Add(false, where, "kaynak metin degismis, ceviri kullanilmadi (po dosyasini 'guncelle' ile yenileyin)");
                return null;
            }
            var errs = new List<string>(); var warns = new List<string>();
            string fixedText;
            KsScript.Validate(u, e.Translation, errs, warns, out fixedText);
            foreach (var w in warns) rep.Add(false, where, w);
            foreach (var er in errs) rep.Add(true, where, er + "  -> bu satir icin kaynak metin kullanilacak");
            return errs.Count > 0 ? null : fixedText;
        }

        static void ValidateUi(PoEntry e, Report rep, string file)
        {
            if (!e.IsTranslated) return;
            for (int i = 0; i < e.Str.Count; i++)
            {
                string src = i == 0 ? e.Id : (e.IdPlural ?? e.Id);
                var a = Placeholder.Matches(src).Cast<Match>().Select(m => m.Value).OrderBy(s => s).ToList();
                var b = Placeholder.Matches(e.Str[i]).Cast<Match>().Select(m => m.Value).OrderBy(s => s).ToList();
                if (!a.SequenceEqual(b))
                    rep.Add(true, file + " [" + Short(e.Context) + "]", "%s/%d yer tutuculari kaynakla ayni degil -> ingilizce kullanilacak");
            }
        }

        static string Short(string s) { s = s ?? ""; s = s.Replace("\n", " "); return s.Length > 40 ? s.Substring(0, 40) + "…" : s; }

        // =================================================================== build
        public string Build(string outPath, Report rep, bool forceReencode = false)
        {
            if (!File.Exists(SourceArchive)) throw new Exception("Kaynak arsiv yok: " + SourceArchive);
            if (!Regex.IsMatch(TargetLang, "^[a-z0-9\\-]+$")) throw new Exception("hedef dil adi sadece kucuk harf, rakam ve - icermeli: " + TargetLang);
            if (outPath == null) outPath = Path.Combine(Dir, "cikti", TargetFileName);
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outPath)));

            int translated = 0, total = 0;
            var outEntries = new List<Xp3OutEntry>();
            using (var x = new Xp3Reader(SourceArchive))
            {
                // Pre-build UI .po and compiled .mo files so .mo entries (which may appear before .po) get updated too.
                var uiBuilt = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
                foreach (var e in x.Entries)
                {
                    string fn = Path.GetFileName(e.Name).ToLowerInvariant();
                    if (!UiPoNames.Contains(fn)) continue;
                    var outPo = BuildGameUiPoFile(PoFile.Parse(TextCodec.Decode(x.Read(e))), Path.Combine(UiPoDir, fn), rep, ref translated, ref total);
                    uiBuilt[fn] = outPo.ToGameBytes();
                    uiBuilt[Path.ChangeExtension(fn, ".mo")] = outPo.ToMoBytes();
                }

                var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var e in x.Entries)
                {
                    names.Add(e.Name);
                    string fname = Path.GetFileName(e.Name).ToLowerInvariant();
                    string extra = Path.Combine(ExtraDir, e.Name.Replace('/', '\\'));
                    byte[] data = null;

                    if (File.Exists(extra))
                        data = ReadExtra(extra);
                    else if (e.Name.EndsWith(".ks", StringComparison.OrdinalIgnoreCase))
                    {
                        string poPath = StoryPoPath(e.Name);
                        if (File.Exists(poPath) || forceReencode)
                        {
                            var ks = new KsScript(TextCodec.DecodeRaw(x.Read(e)));
                            var po = File.Exists(poPath) ? PoFile.Load(poPath).ByContext() : new Dictionary<string, PoEntry>();
                            int n = 0;
                            string result = ks.Apply(u =>
                            {
                                PoEntry pe; po.TryGetValue(u.Context, out pe);
                                string t = ResolveStory(u, pe, rep, e.Name);
                                if (t != null) n++;
                                return t;
                            });
                            total += ks.Units.Count; translated += n;
                            result = TranslateLabelCaptions(result);
                            if (n > 0 || forceReencode) data = TextCodec.EncodeCompressed(result);
                        }
                    }
                    else if (uiBuilt.ContainsKey(fname))
                        data = uiBuilt[fname];
                    else if (fname == CharaDic)
                        data = BuildGameCharaDic(TextCodec.Decode(x.Read(e)), rep, ref translated, ref total);

                    outEntries.Add(data != null ? new Xp3OutEntry { Name = e.Name, Data = data }
                                                : new Xp3OutEntry { Name = e.Name, Source = x, SourceEntry = e });
                }
                // brand-new files from ekler/
                if (Directory.Exists(ExtraDir))
                    foreach (var f in Directory.GetFiles(ExtraDir, "*", SearchOption.AllDirectories))
                    {
                        string rel = f.Substring(ExtraDir.Length + 1).Replace('\\', '/');
                        if (!names.Contains(rel)) outEntries.Add(new Xp3OutEntry { Name = rel, Data = ReadExtra(f) });
                    }

                int lastPct = -1;
                Xp3Writer.Write(outPath, outEntries, (d, t) =>
                {
                    int pct = d * 100 / t;
                    if (pct / 10 != lastPct / 10) { Console.Write("\r  yaziliyor... %" + pct + "   "); lastPct = pct; }
                });
                Console.WriteLine();
            }
            Console.WriteLine(string.Format("Cevrilmis girdi: {0} / {1}  (%{2:0.0})", translated, total, total == 0 ? 0 : translated * 100.0 / total));
            return outPath;
        }

        Dictionary<string, PoEntry> uiTranslations;

        /// <summary>
        /// Label captions written directly in a script (*page0|Last Episode) become the save title.
        /// They are translated with the matching entry of the UI translation.po, if there is one.
        /// </summary>
        string TranslateLabelCaptions(string ks)
        {
            if (uiTranslations == null)
            {
                string p = Path.Combine(UiPoDir, "translation.po");
                uiTranslations = File.Exists(p) ? PoFile.Load(p).ByContext() : new Dictionary<string, PoEntry>();
            }
            return Regex.Replace(ks, @"^(\*[^|\r\n]*\|)([^&\r\n][^\r\n]*?)(\r?)$", m =>
            {
                PoEntry pe;
                if (uiTranslations.TryGetValue(m.Groups[2].Value, out pe) && !string.IsNullOrEmpty(pe.Translation))
                    return m.Groups[1].Value + pe.Translation + m.Groups[3].Value;
                return m.Value;
            }, RegexOptions.Multiline);
        }

        static readonly string[] KrTextExts = { ".ks", ".dic", ".tjs", ".txt", ".fcf" };

        /// <summary>
        /// Files from ekler/. KiriKiri script/dictionary files written in a normal editor (UTF-8, maybe
        /// without BOM) are converted to the engine's compressed UTF-16 format like the originals,
        /// since text without a BOM may be read with the wrong encoding. Everything else is copied as-is.
        /// </summary>
        static byte[] ReadExtra(string path)
        {
            byte[] b = File.ReadAllBytes(path);
            if (!KrTextExts.Contains(Path.GetExtension(path).ToLowerInvariant()) || TextCodec.IsKrEncoded(b)) return b;
            return TextCodec.EncodeCompressed(TextCodec.Decode(b));
        }

        PoFile BuildGameUiPoFile(PoFile src, string trPath, Report rep, ref int translated, ref int total)
        {
            var tr = File.Exists(trPath) ? PoFile.Load(trPath).ByContext() : new Dictionary<string, PoEntry>();
            string file = Path.GetFileName(trPath);
            var outPo = new PoFile();
            foreach (var s in src.Entries)
            {
                var o = new PoEntry { Context = s.Context, Id = s.Id, IdPlural = s.IdPlural, Str = new List<string>(s.Str) };
                if (s.IsHeader)
                {
                    o.Translation = Regex.Replace(s.Translation, @"Language: [^\n]*", "Language: " + Locale.Split('_')[0]);
                }
                else if (s.Context == "locale") o.Translation = Locale;
                else if (s.Context == "language_menu_name") o.Translation = MenuName;
                else
                {
                    total++;
                    PoEntry t;
                    if (tr.TryGetValue(UiKey(s), out t) && t.IsTranslated)
                    {
                        var before = rep.Errors;
                        ValidateUi(t, rep, file);
                        if (rep.Errors == before)
                        {
                            for (int i = 0; i < o.Str.Count && i < t.Str.Count; i++) o.Str[i] = t.Str[i];
                            translated++;
                        }
                    }
                }
                outPo.Entries.Add(o);
            }
            // translated entries the source does not have (strings of newer game versions, e.g. UE 1.1.5 menus)
            var seen = new HashSet<string>(src.Entries.Where(s => !s.IsHeader).Select(s => UiKey(s)));
            foreach (var kv in tr)
            {
                var t = kv.Value;
                if (file != "translation.po") break;   // game entries there: msgid = Japanese, no context
                if (t.IsHeader || !t.IsTranslated || seen.Contains(kv.Key)) continue;
                var before = rep.Errors;
                ValidateUi(t, rep, file);
                if (rep.Errors != before) continue;
                outPo.Entries.Add(new PoEntry { Context = null, Id = t.Context, Str = new List<string>(t.Str) });
            }
            return outPo;
        }

        byte[] BuildGameCharaDic(string text, Report rep, ref int translated, ref int total)
        {
            string trPath = Path.Combine(UiPoDir, CharaPo);
            var tr = File.Exists(trPath) ? PoFile.Load(trPath).ByContext() : new Dictionary<string, PoEntry>();
            var lines = text.Replace("\r\n", "\n").Split('\n');
            int tot = 0, done = 0;
            for (int li = 0; li < lines.Length; li++)
            {
                var m = DicLine.Match(lines[li]);
                if (!m.Success) continue;
                string key = TjsUnescape(m.Groups[2].Value);
                int idx = 0;
                string list = DicStr.Replace(m.Groups[4].Value, new MatchEvaluator(sm =>
                {
                    tot++;
                    PoEntry t;
                    string val = TjsUnescape(sm.Groups[1].Value);
                    if (tr.TryGetValue(key + "|" + idx++, out t) && t.IsTranslated) { val = t.Translation; done++; }
                    return "\"" + TjsEscape(val) + "\"";
                }));
                lines[li] = m.Groups[1].Value + "\"" + m.Groups[2].Value + "\"" + m.Groups[3].Value + "[" + list + "]" + m.Groups[5].Value;
            }
            total += tot; translated += done;
            return TextCodec.EncodeCompressed(string.Join("\r\n", lines));
        }

        // =================================================================== check (no build)
        public void Check(Report rep)
        {
            if (!File.Exists(SourceArchive)) throw new Exception("Kaynak arsiv yok: " + SourceArchive);
            using (var x = new Xp3Reader(SourceArchive))
                foreach (var e in x.Entries)
                {
                    if (!e.Name.EndsWith(".ks", StringComparison.OrdinalIgnoreCase)) continue;
                    string poPath = StoryPoPath(e.Name);
                    if (!File.Exists(poPath)) continue;
                    var po = PoFile.Load(poPath);
                    if (!po.Messages.Any(m => m.IsTranslated)) continue;
                    var byCtx = po.ByContext();
                    var ks = new KsScript(TextCodec.DecodeRaw(x.Read(e)));
                    foreach (var u in ks.Units)
                    {
                        PoEntry pe; byCtx.TryGetValue(u.Context, out pe);
                        ResolveStory(u, pe, rep, e.Name);
                    }
                }
            foreach (var f in UiPoNames)
            {
                string p = Path.Combine(UiPoDir, f);
                if (File.Exists(p)) foreach (var e in PoFile.Load(p).Messages) ValidateUi(e, rep, f);
            }
        }

        // =================================================================== stats
        public void Stats(bool perFile)
        {
            var groups = new SortedDictionary<string, int[]>();
            int T = 0, D = 0, F = 0;
            foreach (var root in new[] { StoryPoDir, UiPoDir })
            {
                if (!Directory.Exists(root)) continue;
                foreach (var f in Directory.GetFiles(root, "*.po", SearchOption.AllDirectories).OrderBy(s => s, StringComparer.Ordinal))
                {
                    var po = PoFile.Load(f);
                    int t = 0, d = 0, fz = 0;
                    foreach (var e in po.Messages) { t++; if (e.IsTranslated) d++; else if (e.IsFuzzy) fz++; }
                    T += t; D += d; F += fz;
                    string rel = f.Substring(Path.Combine(Dir, "po").Length + 1);
                    string g = perFile ? rel : GroupName(rel);
                    int[] a;
                    if (!groups.TryGetValue(g, out a)) groups[g] = a = new int[3];
                    a[0] += t; a[1] += d; a[2] += fz;
                }
            }
            foreach (var kv in groups)
                Console.WriteLine(string.Format("{0,7:0.0}%  {1,6}/{2,-6} {3}{4}", Pct(kv.Value[1], kv.Value[0]), kv.Value[1], kv.Value[0], kv.Key,
                    kv.Value[2] > 0 ? "  (fuzzy: " + kv.Value[2] + ")" : ""));
            Console.WriteLine(new string('-', 50));
            Console.WriteLine(string.Format("{0,7:0.0}%  {1,6}/{2,-6} TOPLAM{3}", Pct(D, T), D, T, F > 0 ? "  (fuzzy: " + F + ")" : ""));
        }

        static double Pct(int a, int b) { return b == 0 ? 0 : a * 100.0 / b; }

        static string GroupName(string rel)
        {
            // hikaye\セイバールート三日目-05.po -> hikaye\セイバールート三日目
            string dir = Path.GetDirectoryName(rel);
            string n = Path.GetFileNameWithoutExtension(rel);
            if (dir.StartsWith("arayuz")) return rel;
            n = Regex.Replace(n, @"-\d+$", "");
            return Path.Combine(dir, n);
        }
    }
}
