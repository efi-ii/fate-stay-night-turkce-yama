using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace FsnCeviri
{
    public enum UnitKind { TextLine, AlignText }

    /// <summary>One translatable piece of a .ks script.</summary>
    public class KsUnit
    {
        public UnitKind Kind;
        public int Line;            // 0-based line index
        public string Context;      // "<label>.<n>"  (stable id inside the file)
        public string Prefix = "";  // leading indentation (kept as-is)
        public string Suffix = "";  // trailing line-control tags like [lr] (kept as-is)
        public string Source;       // what the translator sees
        public string Voice;        // voice file of the speaker, if any (context hint)
        public int AttrStart, AttrLength; // AlignText: span of the attribute value incl. quotes
    }

    public class KsScript
    {
        public string[] Lines;
        public string NewLine = "\r\n";
        public List<KsUnit> Units = new List<KsUnit>();

        static readonly Regex TrailingTags = new Regex(@"((?:\[(?:lr|r|l|p|endindent|nolr|pgtg|pgnl|wsay|block)\])+)\s*$", RegexOptions.IgnoreCase);
        static readonly Regex TagRe = new Regex(@"\[(?!\[)(/?[A-Za-z_0-9]+)[^\]]*\]");
        static readonly Regex AlignTextAttr = new Regex(@"\btext=(""[^""]*""|[^\s""]+)");
        static readonly Regex SayStorage = new Regex(@"^@say\b.*\bstorage=""?([^\s""]+)");

        public bool HasBom;

        /// <param name="text">Script text as decoded by TextCodec.DecodeRaw (a leading BOM is remembered).</param>
        public KsScript(string text)
        {
            if (text.Length > 0 && text[0] == '﻿') { HasBom = true; text = text.Substring(1); }
            if (text.Contains("\r\n")) NewLine = "\r\n"; else NewLine = "\n";
            Lines = text.Replace("\r\n", "\n").Split('\n');
            Parse();
        }

        void Parse()
        {
            string label = "_";
            int counter = 0;
            bool inScript = false;
            string voice = null;
            for (int i = 0; i < Lines.Length; i++)
            {
                string l = Lines[i];
                if (inScript)
                {
                    if (l.TrimStart().StartsWith("@endscript")) inScript = false;
                    continue;
                }
                if (l.Length == 0) continue;
                char c0 = l[0];
                if (c0 == ';') continue;
                if (c0 == '*')
                {
                    int bar = l.IndexOf('|');
                    label = (bar < 0 ? l.Substring(1) : l.Substring(1, bar - 1)).Trim();
                    if (label.Length == 0) label = "_";
                    counter = 0;
                    continue;
                }
                if (c0 == '@')
                {
                    if (l.StartsWith("@iscript")) { inScript = true; continue; }
                    var sm = SayStorage.Match(l);
                    if (sm.Success) voice = sm.Groups[1].Value;
                    if (l.StartsWith("@align"))
                    {
                        var m = AlignTextAttr.Match(l);
                        if (m.Success)
                        {
                            var g = m.Groups[1];
                            string v = g.Value;
                            if (v.StartsWith("\"")) v = v.Substring(1, v.Length - 2);
                            Units.Add(new KsUnit
                            {
                                Kind = UnitKind.AlignText, Line = i, Context = label + "." + counter++,
                                Source = v, AttrStart = g.Index, AttrLength = g.Length, Voice = voice
                            });
                            voice = null;
                        }
                    }
                    continue;
                }
                // a text line
                int p = 0;
                while (p < l.Length && (l[p] == ' ' || l[p] == '\t')) p++;
                string prefix = l.Substring(0, p);
                string rest = l.Substring(p);
                string suffix = "";
                var tm = TrailingTags.Match(rest);
                if (tm.Success)
                {
                    suffix = rest.Substring(tm.Index);
                    rest = rest.Substring(0, tm.Index);
                }
                if (rest.Length == 0) continue;
                string visible = TagRe.Replace(rest, "").Trim();
                if (visible.Length == 0 && !rest.Contains("text=")) continue;
                Units.Add(new KsUnit
                {
                    Kind = UnitKind.TextLine, Line = i, Context = label + "." + counter++,
                    Prefix = prefix, Suffix = suffix, Source = rest, Voice = voice
                });
                voice = null;
            }
        }

        /// <summary>Applies translations (context -> text). Returns the rebuilt script.</summary>
        public string Apply(Func<KsUnit, string> translate)
        {
            var outLines = (string[])Lines.Clone();
            // process right-to-left per line so attribute offsets stay valid
            foreach (var u in Units.OrderByDescending(x => x.Line).ThenByDescending(x => x.AttrStart))
            {
                string tr = translate(u);
                if (tr == null) continue;
                if (u.Kind == UnitKind.TextLine)
                    outLines[u.Line] = u.Prefix + tr + u.Suffix;
                else
                {
                    string l = outLines[u.Line];
                    outLines[u.Line] = l.Substring(0, u.AttrStart) + "\"" + tr + "\"" + l.Substring(u.AttrStart + u.AttrLength);
                }
            }
            return (HasBom ? "﻿" : "") + string.Join(NewLine, outLines);
        }

        // ------------------------------------------------------------------ validation
        public static List<string> TagNames(string s)
        {
            return TagRe.Matches(s).Cast<Match>().Select(m => m.Groups[1].Value.ToLowerInvariant()).ToList();
        }

        static readonly Regex HarmlessTag = new Regex(@"^(lr|r|line\d+|nolr)$");
        static readonly string[] Structural = { "if", "else", "elsif", "endif", "ruby", "indent", "endindent", "align" };

        /// <summary>
        /// Checks a translation against its source. Errors make the build fall back to English for that line,
        /// warnings are only reported. 'fixedText' gets a repaired version when an automatic fix exists.
        /// </summary>
        public static void Validate(KsUnit u, string tr, List<string> errors, List<string> warnings, out string fixedText)
        {
            fixedText = tr;
            if (tr.Contains("\n") || tr.Contains("\r"))
            {
                warnings.Add("satir sonu karakteri bosluga cevrildi");
                fixedText = tr = Regex.Replace(tr, @"\s*[\r\n]+\s*", " ");
            }
            if (u.Kind == UnitKind.AlignText && tr.Contains("\""))
            {
                warnings.Add("align metnindeki \" isaretleri “ ” ile degistirildi");
                var sb = new StringBuilder(); bool open = true;
                foreach (char c in tr) { if (c == '"') { sb.Append(open ? '“' : '”'); open = !open; } else sb.Append(c); }
                fixedText = tr = sb.ToString();
            }
            // KAG skips leading tabs (not spaces) before looking for @ * ;
            if (u.Kind == UnitKind.TextLine && u.Prefix.Replace("\t", "").Length == 0 && tr.TrimStart('\t').Length > 0 && (tr = tr.TrimStart('\t')) != null && (tr[0] == '@' || tr[0] == '*' || tr[0] == ';'))
                errors.Add("satir '" + tr[0] + "' ile baslayamaz (KAG bunu komut/etiket/yorum sanar)");

            // bracket balance (ignoring escaped [[ )
            int depth = 0;
            string t2 = tr.Replace("[[", "");
            foreach (char c in t2)
            {
                if (c == '[') { depth++; } // [align text="[line2]..."] gibi iç içe etiketlere izin ver
                else if (c == ']') { depth--; if (depth < 0) break; }
            }
            if (depth != 0) errors.Add("koseli parantezler dengesiz: [ ve ] sayisi esit degil (metinde [ yazmak icin [[ kullanin)");

            var src = TagNames(u.Source);
            var dst = TagNames(tr);
            foreach (var t in dst.Distinct())
                if (!src.Contains(t) && !HarmlessTag.IsMatch(t))
                    errors.Add("kaynakta olmayan etiket: [" + t + "]");
            foreach (var t in Structural)
            {
                int a = src.Count(x => x == t), b = dst.Count(x => x == t);
                if (a != b) errors.Add(string.Format("[{0}] sayisi farkli (kaynak {1}, ceviri {2})", t, a, b));
            }
            var others = src.Concat(dst).Distinct().Where(t => !Structural.Contains(t));
            foreach (var t in others)
            {
                int a = src.Count(x => x == t), b = dst.Count(x => x == t);
                if (a != b && !errors.Any(e => e.Contains("[" + t + "]")))
                    warnings.Add(string.Format("[{0}] sayisi farkli (kaynak {1}, ceviri {2})", t, a, b));
            }
        }
    }
}
