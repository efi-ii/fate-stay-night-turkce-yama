using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace FsnCeviri
{
    public class PoEntry
    {
        public List<string> TranslatorComments = new List<string>(); // "# "
        public List<string> ExtractedComments = new List<string>();  // "#."
        public List<string> References = new List<string>();         // "#:"
        public HashSet<string> Flags = new HashSet<string>();        // "#,"
        public string Context;
        public string Id = "";
        public string IdPlural;
        public List<string> Str = new List<string> { "" };

        public bool IsHeader { get { return Id == "" && Context == null; } }
        public bool IsFuzzy { get { return Flags.Contains("fuzzy"); } }
        public bool IsTranslated { get { return !IsFuzzy && Str.Count > 0 && Str.All(s => s.Length > 0); } }
        public string Key { get { return (Context ?? "") + "\u0004" + Id; } }
        public string Translation { get { return Str.Count > 0 ? Str[0] : ""; } set { Str[0] = value; } }
    }

    public class PoFile
    {
        public List<PoEntry> Entries = new List<PoEntry>();

        public PoEntry Header { get { return Entries.FirstOrDefault(e => e.IsHeader); } }
        public IEnumerable<PoEntry> Messages { get { return Entries.Where(e => !e.IsHeader); } }

        public Dictionary<string, PoEntry> ByKey()
        {
            var d = new Dictionary<string, PoEntry>();
            foreach (var e in Messages) d[e.Key] = e;
            return d;
        }

        public Dictionary<string, PoEntry> ByContext()
        {
            var d = new Dictionary<string, PoEntry>();
            foreach (var e in Messages) if (e.Context != null) d[e.Context] = e;
            return d;
        }

        // ------------------------------------------------------------------ parse
        public static PoFile Load(string path) { return Parse(File.ReadAllText(path, Encoding.UTF8)); }

        public static PoFile Parse(string text)
        {
            var po = new PoFile();
            var lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            PoEntry cur = new PoEntry();
            bool hasContent = false;
            string field = null; int strIndex = 0;
            Action flush = () =>
            {
                if (hasContent) po.Entries.Add(cur);
                cur = new PoEntry(); hasContent = false; field = null;
            };

            foreach (var raw in lines)
            {
                string line = raw.TrimEnd();
                if (line.Length > 0 && line[0] == '\uFEFF') line = line.Substring(1);
                if (line.Length == 0) { if (hasContent && field != null) flush(); continue; }
                if (line.StartsWith("#~")) continue; // obsolete
                if (line.StartsWith("#"))
                {
                    if (field != null) flush(); // a comment after strings starts a new entry
                    if (line.StartsWith("#.")) cur.ExtractedComments.Add(line.Substring(2).TrimStart());
                    else if (line.StartsWith("#:")) cur.References.Add(line.Substring(2).Trim());
                    else if (line.StartsWith("#,"))
                    {
                        foreach (var fl in line.Substring(2).Split(',')) if (fl.Trim().Length > 0) cur.Flags.Add(fl.Trim());
                    }
                    else if (line.StartsWith("#|")) { }
                    else cur.TranslatorComments.Add(line.Length > 1 ? line.Substring(line[1] == ' ' ? 2 : 1) : "");
                    hasContent = true;
                    continue;
                }
                if (line.StartsWith("\""))
                {
                    string v = Unquote(line);
                    switch (field)
                    {
                        case "msgctxt": cur.Context += v; break;
                        case "msgid": cur.Id += v; break;
                        case "msgid_plural": cur.IdPlural += v; break;
                        case "msgstr": cur.Str[strIndex] += v; break;
                    }
                    continue;
                }
                int sp = line.IndexOf(' ');
                if (sp < 0) continue;
                string kw = line.Substring(0, sp);
                string val = Unquote(line.Substring(sp + 1).Trim());
                if (kw == "msgctxt" || (kw == "msgid" && field != null && field != "msgctxt"))
                {
                    if (field != null && field != "msgctxt") flush();
                }
                hasContent = true;
                if (kw == "msgctxt") { field = kw; cur.Context = val; }
                else if (kw == "msgid") { field = kw; cur.Id = val; }
                else if (kw == "msgid_plural") { field = kw; cur.IdPlural = val; }
                else if (kw == "msgstr") { field = kw; strIndex = 0; cur.Str[0] = val; }
                else if (kw.StartsWith("msgstr["))
                {
                    field = "msgstr";
                    strIndex = int.Parse(kw.Substring(7, kw.Length - 8));
                    while (cur.Str.Count <= strIndex) cur.Str.Add("");
                    cur.Str[strIndex] = val;
                }
            }
            if (hasContent) po.Entries.Add(cur);
            return po;
        }

        static string Unquote(string s)
        {
            s = s.Trim();
            if (s.Length >= 2 && s[0] == '"' && s[s.Length - 1] == '"') s = s.Substring(1, s.Length - 2);
            var sb = new StringBuilder();
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c == '\\' && i + 1 < s.Length)
                {
                    char n = s[++i];
                    switch (n)
                    {
                        case 'n': sb.Append('\n'); break;
                        case 't': sb.Append('\t'); break;
                        case 'r': sb.Append('\r'); break;
                        case '"': sb.Append('"'); break;
                        case '\\': sb.Append('\\'); break;
                        default: sb.Append('\\').Append(n); break;
                    }
                }
                else sb.Append(c);
            }
            return sb.ToString();
        }

        // ------------------------------------------------------------------ write
        public static string Escape(string s)
        {
            return s.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\t", "\\t").Replace("\r", "\\r").Replace("\n", "\\n");
        }

        /// <summary>Standard gettext style (for translators: Poedit, Weblate, text editors).</summary>
        public void Save(string path)
        {
            var sb = new StringBuilder();
            foreach (var e in Entries)
            {
                foreach (var c in e.TranslatorComments) sb.Append("# ").Append(c).Append('\n');
                foreach (var c in e.ExtractedComments) sb.Append("#. ").Append(c).Append('\n');
                foreach (var c in e.References) sb.Append("#: ").Append(c).Append('\n');
                if (e.Flags.Count > 0) sb.Append("#, ").Append(string.Join(", ", e.Flags)).Append('\n');
                if (e.Context != null) WriteField(sb, "msgctxt", e.Context);
                WriteField(sb, "msgid", e.Id);
                if (e.IdPlural != null)
                {
                    WriteField(sb, "msgid_plural", e.IdPlural);
                    for (int i = 0; i < e.Str.Count; i++) WriteField(sb, "msgstr[" + i + "]", e.Str[i]);
                }
                else WriteField(sb, "msgstr", e.Translation);
                sb.Append('\n');
            }
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
            File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
        }

        static void WriteField(StringBuilder sb, string kw, string v)
        {
            int nl = v.IndexOf('\n');
            if (nl < 0 || nl == v.Length - 1)
            {
                sb.Append(kw).Append(" \"").Append(Escape(v)).Append("\"\n");
                return;
            }
            sb.Append(kw).Append(" \"\"\n");
            int start = 0;
            while (start < v.Length)
            {
                int i = v.IndexOf('\n', start);
                string part = i < 0 ? v.Substring(start) : v.Substring(start, i - start + 1);
                sb.Append('"').Append(Escape(part)).Append("\"\n");
                start = i < 0 ? v.Length : i + 1;
            }
        }

        /// <summary>
        /// Format the game's own TJS parser understands: exactly 'kw "value"' on one line, CRLF, no BOM.
        /// Empty msgstr in the game means "show the Japanese msgid", so callers must fill every msgstr.
        /// </summary>
        public byte[] ToGameBytes()
        {
            var sb = new StringBuilder();
            foreach (var e in Entries)
            {
                if (e.Context != null) sb.Append("msgctxt \"").Append(Escape(e.Context)).Append("\"\r\n");
                sb.Append("msgid \"").Append(Escape(e.Id)).Append("\"\r\n");
                if (e.IdPlural != null)
                {
                    sb.Append("msgid_plural \"").Append(Escape(e.IdPlural)).Append("\"\r\n");
                    for (int i = 0; i < e.Str.Count; i++)
                        sb.Append("msgstr[").Append(i).Append("] \"").Append(Escape(e.Str[i])).Append("\"\r\n");
                }
                else sb.Append("msgstr \"").Append(Escape(e.Translation)).Append("\"\r\n");
                sb.Append("\r\n");
            }
            return new UTF8Encoding(false).GetBytes(sb.ToString());
        }

        /// <summary>
        /// Compiles this PO catalog into a standard GNU gettext binary .mo file (little-endian, sorted orig table).
        /// </summary>
        public byte[] ToMoBytes()
        {
            var utf8 = new UTF8Encoding(false);
            var map = new Dictionary<string, Tuple<byte[], byte[]>>(StringComparer.Ordinal);
            foreach (var e in Entries)
            {
                string val = e.IdPlural != null ? string.Join("\0", e.Str) : e.Translation;
                if (!e.IsHeader && val.Length == 0) continue;
                string keyStr = (e.Context != null ? e.Context + "\x04" : "")
                              + e.Id
                              + (e.IdPlural != null ? "\0" + e.IdPlural : "");
                if (!map.ContainsKey(keyStr))
                    map[keyStr] = Tuple.Create(utf8.GetBytes(keyStr), utf8.GetBytes(val));
            }
            var items = map.Values.ToList();
            items.Sort((a, b) =>
            {
                var x = a.Item1; var y = b.Item1;
                int len = Math.Min(x.Length, y.Length);
                for (int i = 0; i < len; i++)
                {
                    int d = x[i].CompareTo(y[i]);
                    if (d != 0) return d;
                }
                return x.Length.CompareTo(y.Length);
            });

            int n = items.Count;
            int origTableOff = 28;
            int transTableOff = 28 + n * 8;
            int dataOff = 28 + n * 16;

            var origOffs = new int[n];
            var transOffs = new int[n];
            int cur = dataOff;
            for (int i = 0; i < n; i++) { origOffs[i] = cur; cur += items[i].Item1.Length + 1; }
            for (int i = 0; i < n; i++) { transOffs[i] = cur; cur += items[i].Item2.Length + 1; }

            var ms = new MemoryStream(cur);
            var w = new BinaryWriter(ms);
            w.Write(0x950412DEu);          // magic (LE)
            w.Write(0u);                   // revision
            w.Write((uint)n);              // count
            w.Write((uint)origTableOff);   // orig table offset
            w.Write((uint)transTableOff);  // trans table offset
            w.Write(0u);                   // hash table size (0 = binary search)
            w.Write((uint)dataOff);        // hash table offset
            for (int i = 0; i < n; i++) { w.Write((uint)items[i].Item1.Length); w.Write((uint)origOffs[i]); }
            for (int i = 0; i < n; i++) { w.Write((uint)items[i].Item2.Length); w.Write((uint)transOffs[i]); }
            for (int i = 0; i < n; i++) { w.Write(items[i].Item1); w.Write((byte)0); }
            for (int i = 0; i < n; i++) { w.Write(items[i].Item2); w.Write((byte)0); }
            w.Flush();
            return ms.ToArray();
        }
    }
}
