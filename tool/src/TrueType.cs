using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace FsnCeviri
{
    /// <summary>
    /// Minimal TrueType (glyf outlines) editor: enough to add accented letters built from glyphs the font
    /// already has (composite glyphs), plus a dotless i cut out of 'i'.
    /// </summary>
    public partial class TrueTypeFont
    {
        public Dictionary<string, byte[]> Tables = new Dictionary<string, byte[]>();
        public uint SfntVersion;
        public List<byte[]> Glyphs = new List<byte[]>();          // raw glyf records
        public List<ushort> Advance = new List<ushort>();
        public List<short> Lsb = new List<short>();
        public SortedDictionary<int, int> Cmap = new SortedDictionary<int, int>(); // codepoint -> glyph

        // ------------------------------------------------------------------ big endian helpers
        public static ushort U16(byte[] b, int o) { return (ushort)((b[o] << 8) | b[o + 1]); }
        public static short S16(byte[] b, int o) { return (short)((b[o] << 8) | b[o + 1]); }
        public static uint U32(byte[] b, int o) { return (uint)((b[o] << 24) | (b[o + 1] << 16) | (b[o + 2] << 8) | b[o + 3]); }
        public static void W16(byte[] b, int o, int v) { b[o] = (byte)(v >> 8); b[o + 1] = (byte)v; }
        public static void W32(byte[] b, int o, uint v) { b[o] = (byte)(v >> 24); b[o + 1] = (byte)(v >> 16); b[o + 2] = (byte)(v >> 8); b[o + 3] = (byte)v; }

        class BE
        {
            public MemoryStream S = new MemoryStream();
            public void U8(int v) { S.WriteByte((byte)v); }
            public void U16(int v) { S.WriteByte((byte)(v >> 8)); S.WriteByte((byte)v); }
            public void U32(uint v) { U16((int)(v >> 16)); U16((int)(v & 0xFFFF)); }
            public void Bytes(byte[] b) { S.Write(b, 0, b.Length); }
            public void Pad4() { while (S.Length % 4 != 0) S.WriteByte(0); }
            public byte[] ToArray() { return S.ToArray(); }
        }

        // ------------------------------------------------------------------ load
        public static TrueTypeFont Load(string path)
        {
            var f = new TrueTypeFont();
            byte[] b = File.ReadAllBytes(path);
            f.SfntVersion = U32(b, 0);
            int n = U16(b, 4);
            for (int i = 0; i < n; i++)
            {
                int o = 12 + 16 * i;
                string tag = Encoding.ASCII.GetString(b, o, 4);
                int off = (int)U32(b, o + 8), len = (int)U32(b, o + 12);
                var t = new byte[len];
                Buffer.BlockCopy(b, off, t, 0, len);
                f.Tables[tag] = t;
            }
            bool cff = f.SfntVersion == 0x4F54544F;
            if (cff) f.ConvertCff();
            foreach (var req in new[] { "head", "maxp", "hhea", "hmtx", "cmap" })
                if (!f.Tables.ContainsKey(req)) throw new Exception("Fontta '" + req + "' tablosu yok.");

            int numGlyphs = U16(f.Tables["maxp"], 4);
            if (!cff) {
            bool longLoca = S16(f.Tables["head"], 50) == 1;
            byte[] loca = f.Tables["loca"], glyf = f.Tables["glyf"];
            for (int g = 0; g < numGlyphs; g++)
            {
                int s = longLoca ? (int)U32(loca, g * 4) : U16(loca, g * 2) * 2;
                int e = longLoca ? (int)U32(loca, g * 4 + 4) : U16(loca, g * 2 + 2) * 2;
                var gd = new byte[Math.Max(0, e - s)];
                if (gd.Length > 0) Buffer.BlockCopy(glyf, s, gd, 0, gd.Length);
                f.Glyphs.Add(gd);
            }
            }
            int nhm = U16(f.Tables["hhea"], 34);
            byte[] hmtx = f.Tables["hmtx"];
            for (int g = 0; g < numGlyphs; g++)
            {
                if (g < nhm) { f.Advance.Add(U16(hmtx, g * 4)); f.Lsb.Add(S16(hmtx, g * 4 + 2)); }
                else { f.Advance.Add(f.Advance[nhm - 1]); f.Lsb.Add(S16(hmtx, nhm * 4 + (g - nhm) * 2)); }
            }
            f.ReadCmap();
            return f;
        }

        void ReadCmap()
        {
            byte[] c = Tables["cmap"];
            int n = U16(c, 2);
            int best = -1, bestScore = -1;
            for (int i = 0; i < n; i++)
            {
                int pid = U16(c, 4 + i * 8), eid = U16(c, 6 + i * 8);
                int off = (int)U32(c, 8 + i * 8);
                int fmt = U16(c, off);
                int score = (pid == 3 && eid == 10 && fmt == 12) ? 4 : (pid == 0 && fmt == 12) ? 3 :
                            (pid == 3 && eid == 1 && fmt == 4) ? 2 : (pid == 0 && fmt == 4) ? 1 : -1;
                if (score > bestScore) { bestScore = score; best = off; }
            }
            if (best < 0) throw new Exception("Desteklenen bir cmap (format 4/12) bulunamadi.");
            int format = U16(c, best);
            if (format == 4)
            {
                int segX2 = U16(c, best + 6);
                int ends = best + 14, starts = ends + segX2 + 2, deltas = starts + segX2, ranges = deltas + segX2;
                for (int s = 0; s < segX2 / 2; s++)
                {
                    int end = U16(c, ends + s * 2), start = U16(c, starts + s * 2);
                    int delta = S16(c, deltas + s * 2), ro = U16(c, ranges + s * 2);
                    for (int ch = start; ch <= end && ch != 0xFFFF; ch++)
                    {
                        int g;
                        if (ro == 0) g = (ch + delta) & 0xFFFF;
                        else
                        {
                            int addr = ranges + s * 2 + ro + (ch - start) * 2;
                            g = U16(c, addr);
                            if (g != 0) g = (g + delta) & 0xFFFF;
                        }
                        if (g != 0) Cmap[ch] = g;
                    }
                }
            }
            else
            {
                uint groups = U32(c, best + 12);
                for (uint i = 0; i < groups; i++)
                {
                    int o = best + 16 + (int)i * 12;
                    uint sc = U32(c, o), ec = U32(c, o + 4), sg = U32(c, o + 8);
                    for (uint ch = sc; ch <= ec; ch++) Cmap[(int)ch] = (int)(sg + ch - sc);
                }
            }
        }

        // ------------------------------------------------------------------ glyph geometry
        public struct BBox { public int XMin, YMin, XMax, YMax; public int W { get { return XMax - XMin; } } public int H { get { return YMax - YMin; } } public int Cx { get { return (XMin + XMax) / 2; } } }

        public int GlyphOf(int ch) { int g; return Cmap.TryGetValue(ch, out g) ? g : -1; }

        public BBox Box(int g)
        {
            var d = Glyphs[g];
            if (d.Length < 10) return new BBox();
            return new BBox { XMin = S16(d, 2), YMin = S16(d, 4), XMax = S16(d, 6), YMax = S16(d, 8) };
        }

        /// <summary>
        /// Horizontal centre to put an accent over/under. Lowercase: middle of the outline between 20% and 70%
        /// of x-height, so a g's ear and tail or an s's terminals don't pull the accent sideways.
        /// </summary>
        public int OpticalCenter(int g, bool upper)
        {
            var bb = Box(g);
            if (upper || IsComposite(g) || Glyphs[g].Length < 10) return bb.Cx;
            int xg = GlyphOf('x');
            int xh = xg >= 0 ? Box(xg).YMax : bb.YMax;
            var s = ParseSimple(g);
            int lo = (int)(xh * 0.2), hi = (int)(xh * 0.7);
            var xs = new List<int>();
            for (int i = 0; i < s.X.Count; i++) if (s.OnCurve[i] && s.Y[i] >= lo && s.Y[i] <= hi) xs.Add(s.X[i]);
            if (xs.Count < 2) return bb.Cx;
            return (xs.Min() + xs.Max()) / 2;
        }

        public bool IsComposite(int g) { return Glyphs[g].Length >= 10 && S16(Glyphs[g], 0) < 0; }

        /// <summary>Components of a composite glyph: (glyph, dx, dy). Only XY-offset components.</summary>
        public List<int[]> Components(int g)
        {
            var res = new List<int[]>();
            var d = Glyphs[g];
            if (!IsComposite(g)) return res;
            int p = 10;
            while (true)
            {
                int flags = U16(d, p), gi = U16(d, p + 2); p += 4;
                int dx, dy;
                if ((flags & 1) != 0) { dx = S16(d, p); dy = S16(d, p + 2); p += 4; }
                else { dx = (sbyte)d[p]; dy = (sbyte)d[p + 1]; p += 2; }
                if ((flags & 2) == 0) { dx = 0; dy = 0; } // point matching: ignore
                if ((flags & 8) != 0) p += 2; else if ((flags & 0x40) != 0) p += 4; else if ((flags & 0x80) != 0) p += 8;
                res.Add(new[] { gi, dx, dy });
                if ((flags & 0x20) == 0) break;
            }
            return res;
        }

        class Simple
        {
            public List<int> EndPts = new List<int>();
            public List<int> X = new List<int>(), Y = new List<int>();
            public List<bool> OnCurve = new List<bool>();
        }

        Simple ParseSimple(int g)
        {
            var d = Glyphs[g];
            int nc = S16(d, 0);
            var s = new Simple();
            int p = 10;
            for (int i = 0; i < nc; i++) { s.EndPts.Add(U16(d, p)); p += 2; }
            int np = nc == 0 ? 0 : s.EndPts[nc - 1] + 1;
            int il = U16(d, p); p += 2 + il;
            var flags = new List<int>();
            while (flags.Count < np)
            {
                int fl = d[p++];
                flags.Add(fl);
                if ((fl & 8) != 0) { int r = d[p++]; for (int k = 0; k < r; k++) flags.Add(fl); }
            }
            int v = 0;
            foreach (var fl in flags)
            {
                if ((fl & 2) != 0) { int dd = d[p++]; v += (fl & 0x10) != 0 ? dd : -dd; }
                else if ((fl & 0x10) == 0) { v += S16(d, p); p += 2; }
                s.X.Add(v);
            }
            v = 0;
            foreach (var fl in flags)
            {
                if ((fl & 4) != 0) { int dd = d[p++]; v += (fl & 0x20) != 0 ? dd : -dd; }
                else if ((fl & 0x20) == 0) { v += S16(d, p); p += 2; }
                s.Y.Add(v);
                s.OnCurve.Add((fl & 1) != 0);
            }
            return s;
        }

        static byte[] EncodeSimple(Simple s)
        {
            var w = new BE();
            int n = s.X.Count;
            w.U16(s.EndPts.Count);
            w.U16(n == 0 ? 0 : s.X.Min()); w.U16(n == 0 ? 0 : s.Y.Min()); w.U16(n == 0 ? 0 : s.X.Max()); w.U16(n == 0 ? 0 : s.Y.Max());
            foreach (var e in s.EndPts) w.U16(e);
            w.U16(0); // no instructions
            var fl = new List<int>(); var xs = new BE(); var ys = new BE();
            int px = 0, py = 0;
            for (int i = 0; i < n; i++)
            {
                int f = s.OnCurve[i] ? 1 : 0;
                int dx = s.X[i] - px, dy = s.Y[i] - py; px = s.X[i]; py = s.Y[i];
                if (dx == 0) f |= 0x10; else if (Math.Abs(dx) < 256) { f |= 2 | (dx > 0 ? 0x10 : 0); xs.U8(Math.Abs(dx)); } else xs.U16(dx);
                if (dy == 0) f |= 0x20; else if (Math.Abs(dy) < 256) { f |= 4 | (dy > 0 ? 0x20 : 0); ys.U8(Math.Abs(dy)); } else ys.U16(dy);
                fl.Add(f);
            }
            foreach (var f in fl) w.U8(f);
            w.Bytes(xs.ToArray()); w.Bytes(ys.ToArray());
            return w.ToArray();
        }

        // ------------------------------------------------------------------ building new glyphs
        /// <summary>Composite glyph: base at (0,0) using its metrics, plus accents at their offsets.</summary>
        public int AddComposite(int baseGlyph, params int[][] accents /* {glyph, dx, dy} */)
        {
            var parts = new List<int[]> { new[] { baseGlyph, 0, 0 } };
            parts.AddRange(accents);
            var bb = Box(baseGlyph);
            int xMin = bb.XMin, yMin = bb.YMin, xMax = bb.XMax, yMax = bb.YMax;
            foreach (var a in accents)
            {
                var ab = Box(a[0]);
                xMin = Math.Min(xMin, ab.XMin + a[1]); xMax = Math.Max(xMax, ab.XMax + a[1]);
                yMin = Math.Min(yMin, ab.YMin + a[2]); yMax = Math.Max(yMax, ab.YMax + a[2]);
            }
            var w = new BE();
            w.U16(-1); w.U16(xMin); w.U16(yMin); w.U16(xMax); w.U16(yMax);
            for (int i = 0; i < parts.Count; i++)
            {
                int flags = 0x0001 | 0x0002 | 0x0004;           // word args, xy values, round to grid
                if (i == 0) flags |= 0x0200;                     // USE_MY_METRICS
                if (i < parts.Count - 1) flags |= 0x0020;        // MORE_COMPONENTS
                w.U16(flags); w.U16(parts[i][0]); w.U16(parts[i][1]); w.U16(parts[i][2]);
            }
            Glyphs.Add(w.ToArray());
            Advance.Add(Advance[baseGlyph]);
            Lsb.Add((short)xMin);
            return Glyphs.Count - 1;
        }

        /// <summary>Copy of a simple glyph without its topmost contour (i -> dotless i, j -> dotless j).</summary>
        public int AddWithoutTopContour(int g)
        {
            if (IsComposite(g))
            {
                // i = dotless + dot as components: the lowest component is the dotless i itself
                var comps = Components(g);
                var low = comps.OrderBy(c => Box(c[0]).YMin + c[2]).First();
                return AddComposite(low[0]);
            }
            var s = ParseSimple(g);
            if (s.EndPts.Count < 2) throw new Exception("glif tek konturlu, nokta ayrilamiyor");
            int top = -1, topY = int.MinValue, start = 0;
            for (int c = 0; c < s.EndPts.Count; c++)
            {
                int minY = int.MaxValue;
                for (int p = start; p <= s.EndPts[c]; p++) minY = Math.Min(minY, s.Y[p]);
                if (minY > topY) { topY = minY; top = c; }
                start = s.EndPts[c] + 1;
            }
            var r = new Simple();
            start = 0;
            for (int c = 0; c < s.EndPts.Count; c++)
            {
                int end = s.EndPts[c];
                if (c != top)
                {
                    for (int p = start; p <= end; p++) { r.X.Add(s.X[p]); r.Y.Add(s.Y[p]); r.OnCurve.Add(s.OnCurve[p]); }
                    r.EndPts.Add(r.X.Count - 1);
                }
                start = end + 1;
            }
            Glyphs.Add(EncodeSimple(r));
            Advance.Add(Advance[g]);
            Lsb.Add((short)r.X.Min());
            return Glyphs.Count - 1;
        }

        public int UnitsPerEm { get { return U16(Tables["head"], 18); } }

        /// <summary>Copy of only the topmost contour of a simple glyph (the dot of i).</summary>
        public int AddTopContourOnly(int g)
        {
            var s = ParseSimple(g);
            if (s.EndPts.Count < 2) return -1;
            int top = -1, topY = int.MinValue, start = 0, ts = 0;
            for (int c = 0; c < s.EndPts.Count; c++)
            {
                int minY = int.MaxValue;
                for (int p = start; p <= s.EndPts[c]; p++) minY = Math.Min(minY, s.Y[p]);
                if (minY > topY) { topY = minY; top = c; ts = start; }
                start = s.EndPts[c] + 1;
            }
            var r = new Simple();
            for (int p = ts; p <= s.EndPts[top]; p++) { r.X.Add(s.X[p]); r.Y.Add(s.Y[p]); r.OnCurve.Add(s.OnCurve[p]); }
            r.EndPts.Add(r.X.Count - 1);
            Glyphs.Add(EncodeSimple(r));
            Advance.Add(0);
            Lsb.Add((short)r.X.Min());
            return Glyphs.Count - 1;
        }

        /// <summary>New simple glyph from contours of (x, y, onCurve) points (clockwise = filled).</summary>
        public int AddSimple(List<List<int[]>> contours, int advance)
        {
            var r = new Simple();
            foreach (var c in contours)
            {
                foreach (var p in c) { r.X.Add(p[0]); r.Y.Add(p[1]); r.OnCurve.Add(p[2] != 0); }
                r.EndPts.Add(r.X.Count - 1);
            }
            Glyphs.Add(EncodeSimple(r));
            Advance.Add((ushort)advance);
            Lsb.Add((short)r.X.Min());
            return Glyphs.Count - 1;
        }

        // ------------------------------------------------------------------ save
        /// <summary>Contours of a glyph with composite parts resolved (offsets only). Null if a part is scaled.</summary>
        Simple Flatten(int g, int dx, int dy, int depth)
        {
            if (depth > 8) return null;
            var r = new Simple();
            if (Glyphs[g].Length < 10) return r;
            if (!IsComposite(g))
            {
                var s = ParseSimple(g);
                int b = r.X.Count;
                for (int i = 0; i < s.X.Count; i++) { r.X.Add(s.X[i] + dx); r.Y.Add(s.Y[i] + dy); r.OnCurve.Add(s.OnCurve[i]); }
                foreach (var e in s.EndPts) r.EndPts.Add(e + b);
                return r;
            }
            var d = Glyphs[g];
            int p = 10;
            while (true)
            {
                int flags = U16(d, p); p += 4;
                p += (flags & 1) != 0 ? 4 : 2;
                if ((flags & 2) == 0 || (flags & (8 | 0x40 | 0x80)) != 0) return null;
                if ((flags & 0x20) == 0) break;
            }
            foreach (var c in Components(g))
            {
                var part = Flatten(c[0], dx + c[1], dy + c[2], depth + 1);
                if (part == null) return null;
                int b = r.X.Count;
                r.X.AddRange(part.X); r.Y.AddRange(part.Y); r.OnCurve.AddRange(part.OnCurve);
                foreach (var e in part.EndPts) r.EndPts.Add(e + b);
            }
            return r;
        }

        /// <summary>
        /// Turns the composite glyphs of the given characters into simple outlines. Some renderers
        /// (the game's outlined/glowing titles) draw nothing for composite glyphs.
        /// </summary>
        public int FlattenComposites(IEnumerable<int> codepoints)
        {
            int n = 0;
            foreach (int cp in codepoints)
            {
                int g = GlyphOf(cp);
                if (g < 0 || !IsComposite(g)) continue;
                var s = Flatten(g, 0, 0, 0);
                if (s == null || s.X.Count == 0) continue;
                Glyphs[g] = EncodeSimple(s);
                Lsb[g] = (short)s.X.Min();
                n++;
            }
            return n;
        }

        public void Save(string path, IEnumerable<int> addedCodepoints)
        {
            if (addedCodepoints != null) FlattenComposites(addedCodepoints);
            int numGlyphs = Glyphs.Count;
            // glyf + loca (always long format: simplest and always valid)
            var glyf = new BE(); var loca = new BE();
            foreach (var g in Glyphs) { loca.U32((uint)glyf.S.Length); glyf.Bytes(g); glyf.Pad4(); }
            loca.U32((uint)glyf.S.Length);
            Tables["glyf"] = glyf.ToArray();
            Tables["loca"] = loca.ToArray();

            // hmtx: full metrics for every glyph
            var hm = new BE();
            for (int g = 0; g < numGlyphs; g++) { hm.U16(Advance[g]); hm.U16(Lsb[g]); }
            Tables["hmtx"] = hm.ToArray();
            var hhea = (byte[])Tables["hhea"].Clone();
            W16(hhea, 34, numGlyphs);
            W16(hhea, 10, Math.Max(U16(hhea, 10), Advance.Max())); // advanceWidthMax
            Tables["hhea"] = hhea;

            var head = (byte[])Tables["head"].Clone();
            W16(head, 50, 1); // long loca
            int xMin = S16(head, 36), yMin = S16(head, 38), xMax = S16(head, 40), yMax = S16(head, 42);
            for (int g = 0; g < numGlyphs; g++)
            {
                if (Glyphs[g].Length < 10) continue;
                var b = Box(g);
                xMin = Math.Min(xMin, b.XMin); yMin = Math.Min(yMin, b.YMin); xMax = Math.Max(xMax, b.XMax); yMax = Math.Max(yMax, b.YMax);
            }
            W16(head, 36, xMin); W16(head, 38, yMin); W16(head, 40, xMax); W16(head, 42, yMax);
            W32(head, 8, 0);
            Tables["head"] = head;

            var maxp = (byte[])Tables["maxp"].Clone();
            W16(maxp, 4, numGlyphs);
            if (maxp.Length >= 32)
            {
                W16(maxp, 10, Math.Max((int)U16(maxp, 10), 2000)); // maxCompositePoints (generous)
                W16(maxp, 12, Math.Max((int)U16(maxp, 12), 200));  // maxCompositeContours
                W16(maxp, 28, Math.Max((int)U16(maxp, 28), 3));    // maxComponentElements
                W16(maxp, 30, Math.Max((int)U16(maxp, 30), 2));    // maxComponentDepth
            }
            Tables["maxp"] = maxp;

            Tables["cmap"] = BuildCmap();

            if (Tables.ContainsKey("post"))
            {
                // version 3: no glyph names (names would have to be extended for every new glyph)
                var post = new byte[32];
                Buffer.BlockCopy(Tables["post"], 0, post, 0, 32);
                W32(post, 0, 0x00030000);
                Tables["post"] = post;
            }
            if (Tables.ContainsKey("OS/2"))
            {
                var os2 = (byte[])Tables["OS/2"].Clone();
                int last = Math.Max(U16(os2, 66), Math.Min(0xFFFF, Cmap.Keys.Max()));
                W16(os2, 66, last);
                if (U16(os2, 0) >= 1 && os2.Length >= 82)
                {
                    uint cp = U32(os2, 78);
                    cp |= 1u << 4;   // 1254 Turkish
                    W32(os2, 78, cp);
                }
                // ulUnicodeRange1 bit 1 = Latin-1 Supplement, bit 2 = Latin Extended-A
                uint ur = U32(os2, 42); ur |= 1u << 2; W32(os2, 42, ur);
                Tables["OS/2"] = os2;
            }
            // tables indexed by glyph count or signed: drop (all optional)
            // (vhea/vmtx: vertical layout only, sized by glyph count; the game draws horizontal text)
            foreach (var t in new[] { "hdmx", "LTSH", "VDMX", "DSIG", "vhea", "vmtx" }) Tables.Remove(t);

            // assemble
            var tags = Tables.Keys.OrderBy(t => t, StringComparer.Ordinal).ToList();
            int n = tags.Count;
            int es = (int)Math.Floor(Math.Log(n, 2));
            var outp = new BE();
            outp.U32(SfntVersion); outp.U16(n); outp.U16((1 << es) * 16); outp.U16(es); outp.U16(n * 16 - (1 << es) * 16);
            int offset = 12 + 16 * n;
            var offsets = new List<int>();
            foreach (var t in tags) { offsets.Add(offset); offset += (Tables[t].Length + 3) & ~3; }
            for (int i = 0; i < n; i++)
            {
                outp.Bytes(Encoding.ASCII.GetBytes(tags[i]));
                outp.U32(Checksum(Tables[tags[i]]));
                outp.U32((uint)offsets[i]);
                outp.U32((uint)Tables[tags[i]].Length);
            }
            foreach (var t in tags) { outp.Bytes(Tables[t]); outp.Pad4(); }
            byte[] file = outp.ToArray();
            uint adj = 0xB1B0AFBA - Checksum(file);
            int headOfs = offsets[tags.IndexOf("head")];
            W32(file, headOfs + 8, adj);
            File.WriteAllBytes(path, file);
        }

        static uint Checksum(byte[] b)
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

        byte[] BuildCmap()
        {
            var bmp = Cmap.Where(kv => kv.Key <= 0xFFFF).ToList();
            bool needs12 = Cmap.Keys.Any(k => k > 0xFFFF);
            // format 4 segments: consecutive codepoints with consecutive glyphs share a delta
            var segs = new List<int[]>(); // start, end, delta
            foreach (var kv in bmp)
            {
                if (kv.Key == 0xFFFF) continue;
                var last = segs.Count > 0 ? segs[segs.Count - 1] : null;
                if (last != null && kv.Key == last[1] + 1 && ((kv.Value - kv.Key) & 0xFFFF) == (last[2] & 0xFFFF)) last[1] = kv.Key;
                else segs.Add(new[] { kv.Key, kv.Key, (kv.Value - kv.Key) & 0xFFFF });
            }
            segs.Add(new[] { 0xFFFF, 0xFFFF, 1 });
            int segCount = segs.Count;
            var f4 = new BE();
            int es = (int)Math.Floor(Math.Log(segCount, 2));
            int len4 = 16 + segCount * 8;
            f4.U16(4); f4.U16(len4); f4.U16(0);
            f4.U16(segCount * 2); f4.U16((1 << es) * 2); f4.U16(es); f4.U16(segCount * 2 - (1 << es) * 2);
            foreach (var s in segs) f4.U16(s[1]);
            f4.U16(0);
            foreach (var s in segs) f4.U16(s[0]);
            foreach (var s in segs) f4.U16(s[2]);
            foreach (var s in segs) f4.U16(0);
            byte[] sub4 = f4.ToArray();
            if (sub4.Length > 0xFFFF) throw new Exception("cmap format 4 cok buyuk");

            byte[] sub12 = null;
            if (needs12)
            {
                var groups = new List<int[]>();
                foreach (var kv in Cmap)
                {
                    var last = groups.Count > 0 ? groups[groups.Count - 1] : null;
                    if (last != null && kv.Key == last[1] + 1 && kv.Value == last[2] + (kv.Key - last[0])) last[1] = kv.Key;
                    else groups.Add(new[] { kv.Key, kv.Key, kv.Value });
                }
                var f12 = new BE();
                f12.U16(12); f12.U16(0); f12.U32((uint)(16 + groups.Count * 12)); f12.U32(0); f12.U32((uint)groups.Count);
                foreach (var g in groups) { f12.U32((uint)g[0]); f12.U32((uint)g[1]); f12.U32((uint)g[2]); }
                sub12 = f12.ToArray();
            }
            var c = new BE();
            int nrec = needs12 ? 3 : 2;
            c.U16(0); c.U16(nrec);
            int off4 = 4 + nrec * 8;
            c.U16(0); c.U16(3); c.U32((uint)off4);
            c.U16(3); c.U16(1); c.U32((uint)off4);
            if (needs12) { c.U16(3); c.U16(10); c.U32((uint)(off4 + sub4.Length)); }
            c.Bytes(sub4);
            if (needs12) c.Bytes(sub12);
            return c.ToArray();
        }
    }

    /// <summary>Adds the Turkish letters a font lacks, built from its own glyphs.</summary>
    public static class TurkishFontFixer
    {
        // target, base, accent (spacing accent codepoints tried in order)
        static readonly object[][] Recipes =
        {
            new object[] { 'ğ', 'g', new[] { 0x02D8, 0x0306 }, "ust" },
            new object[] { 'Ğ', 'G', new[] { 0x02D8, 0x0306 }, "ust" },
            new object[] { 'ş', 's', new[] { 0x00B8, 0x0327 }, "alt" },
            new object[] { 'Ş', 'S', new[] { 0x00B8, 0x0327 }, "alt" },
            new object[] { 'İ', 'I', new[] { 0x02D9, 0x0307 }, "ust" },
            new object[] { 'ç', 'c', new[] { 0x00B8, 0x0327 }, "alt" },
            new object[] { 'Ç', 'C', new[] { 0x00B8, 0x0327 }, "alt" },
            new object[] { 'ö', 'o', new[] { 0x00A8, 0x0308 }, "ust" },
            new object[] { 'Ö', 'O', new[] { 0x00A8, 0x0308 }, "ust" },
            new object[] { 'ü', 'u', new[] { 0x00A8, 0x0308 }, "ust" },
            new object[] { 'Ü', 'U', new[] { 0x00A8, 0x0308 }, "ust" },
        };

        public static List<int> Fix(TrueTypeFont f, Action<string> log, int dxLowerOverride = int.MinValue)
        {
            var added = new List<int>();
            SynthesizeAccents(f, log);
            // reference accent heights measured on letters the font has: ê/Ê (circumflex), else ö/Ö (dieresis)
            int lowTop, capTop;
            MeasureAccentBottom(f, out lowTop, out capTop, log);

            if (f.GlyphOf('ı') < 0)
            {
                int gi = f.GlyphOf('i');
                if (gi < 0) log("  ı: 'i' yok, atlandi");
                else { int g = f.AddWithoutTopContour(gi); f.Cmap['ı'] = g; added.Add('ı'); log("  ı: 'i' harfinin noktasi cikarilarak olusturuldu"); }
            }

            foreach (var r in Recipes)
            {
                char target = (char)r[0], bch = (char)r[1];
                var accents = (int[])r[2];
                bool above = (string)r[3] == "ust";
                if (f.GlyphOf(target) >= 0) continue;
                int bg = f.GlyphOf(bch);
                int accentCp = accents.FirstOrDefault(a => f.GlyphOf(a) > 0);
                if (accentCp == 0) { log("  " + target + ": aksan glifi yok, atlandi"); continue; }
                if (bg < 0) { log("  " + target + ": temel harf '" + bch + "' yok, atlandi"); continue; }
                int ag = f.GlyphOf(accentCp);

                var ab = f.Box(ag);
                bool upper = char.IsUpper(bch);
                int dx, dy;
                int centerX = f.OpticalCenter(bg, upper);
                dx = centerX - ab.Cx;
                if (above)
                {
                    int bottom = upper ? capTop : lowTop;
                    // tall lowercase bases (none here) would need more; I uses cap height
                    dy = bottom - ab.YMin;
                }
                else
                {
                    // cedilla: keep its designed vertical position, measured against ç if the font has one
                    dy = CedillaDy(f, ag, upper);
                    int cdx; if (CedillaDx(f, ag, upper, out cdx)) dx = centerX + cdx - ab.Cx;
                }
                if (dxLowerOverride != int.MinValue && target == 'ğ') dx += dxLowerOverride;
                int ng = f.AddComposite(bg, new[] { ag, dx, dy });
                f.Cmap[target] = ng;
                added.Add(target);
                log(string.Format("  {0}: '{1}' + U+{2:X4}  (dx={3}, dy={4})", target, bch, accentCp, dx, dy));
            }
            return added;
        }

        /// <summary>
        /// Fonts with no breve / dot / cedilla at all (Japanese fonts): the dot is taken from the font's own i,
        /// breve and cedilla are drawn with a stroke as thick as that dot.
        /// </summary>
        static void SynthesizeAccents(TrueTypeFont f, Action<string> log)
        {
            Func<int[], bool> has = cps => cps.Any(c => f.GlyphOf(c) > 0);
            int em = f.UnitsPerEm;
            if (has(new[] { 0x02D9, 0x0307 }) && has(new[] { 0x02D8, 0x0306 }) && has(new[] { 0x00B8, 0x0327 })) return;
            int ig = f.GlyphOf('i');
            int dotG = -1;
            if (ig >= 0 && !f.IsComposite(ig)) dotG = f.AddTopContourOnly(ig);
            int thick = dotG >= 0 ? Math.Min(f.Box(dotG).W, f.Box(dotG).H) : em / 12;
            thick = Math.Max(em / 30, (int)(thick * 0.8));

            if (!has(new[] { 0x02D9, 0x0307 }) && dotG >= 0) { f.Cmap[0x02D9] = dotG; log("  nokta (U+02D9): 'i' harfinin noktasindan"); }

            if (!has(new[] { 0x02D8, 0x0306 }))
            {
                int dg = f.GlyphOf(0x00A8);
                int a = dg > 0 ? (int)(f.Box(dg).W * 0.46) : em / 7;
                int b = (int)(a * 0.8);
                int t = Math.Min(thick, a / 2);
                // lower half ring centred at (0, b), clockwise: outer right->bottom->left, inner left->bottom->right
                var c = new List<int[]>();
                c.AddRange(Arc(0, b, a, b, 0, -180));
                c.AddRange(Arc(0, b, a - t, b - t, -180, 0));
                f.Cmap[0x02D8] = f.AddSimple(new List<List<int[]>> { c }, 0);
                log("  breve (U+02D8): cizildi, kalinlik " + t);
            }

            if (!has(new[] { 0x00B8, 0x0327 }))
            {
                int t = Math.Min(thick, em / 14);
                int ro = Math.Max((int)(em * 0.06), (int)(t * 1.7));
                int ri = ro - t;
                int stemTop = t / 3, stemBot = -(int)(em * 0.045);
                int cy = stemBot - ri;
                var stem = Rect(-t / 2, stemBot - t / 2, t - t / 2, stemTop);
                var hook = new List<int[]>();
                hook.AddRange(Arc(0, cy, ro, ro, 90, -90));
                hook.AddRange(Arc(0, cy, ri, ri, -90, 90));
                var tail = Rect(-(int)(ro * 0.85), cy - ro, 0, cy - ri);
                f.Cmap[0x00B8] = f.AddSimple(new List<List<int[]>> { stem, hook, tail }, 0);
                log("  cedilla (U+00B8): cizildi, kalinlik " + t);
            }
        }

        static List<int[]> Rect(int x0, int y0, int x1, int y1)
        {
            // clockwise (filled) in y-up coordinates
            return new List<int[]> { new[] { x0, y1, 1 }, new[] { x1, y1, 1 }, new[] { x1, y0, 1 }, new[] { x0, y0, 1 } };
        }

        /// <summary>Elliptic arc from angle a0 to a1 (degrees) as quadratic segments of at most 45°.</summary>
        static List<int[]> Arc(int cx, int cy, int rx, int ry, double a0, double a1)
        {
            var pts = new List<int[]>();
            int n = (int)Math.Ceiling(Math.Abs(a1 - a0) / 45.0);
            double step = (a1 - a0) / n;
            for (int i = 0; i <= n; i++)
            {
                double a = (a0 + step * i) * Math.PI / 180;
                pts.Add(new[] { cx + (int)Math.Round(rx * Math.Cos(a)), cy + (int)Math.Round(ry * Math.Sin(a)), 1 });
                if (i < n)
                {
                    double m = (a0 + step * (i + 0.5)) * Math.PI / 180, k = 1 / Math.Cos(step / 2 * Math.PI / 180);
                    pts.Add(new[] { cx + (int)Math.Round(rx * k * Math.Cos(m)), cy + (int)Math.Round(ry * k * Math.Sin(m)), 0 });
                }
            }
            return pts;
        }

        static void MeasureAccentBottom(TrueTypeFont f, out int low, out int cap, Action<string> log)
        {
            // bottom of accents = top of the letter body + gap, taken from existing accented letters
            int[][] pairs = { new[] { 'ê', 'e', 0x02C6, 'Ê', 'E' }, new[] { 'ô', 'o', 0x02C6, 'Ô', 'O' }, new[] { 'ö', 'o', 0x00A8, 'Ö', 'O' }, new[] { 'é', 'e', 0x00B4, 'É', 'E' } };
            foreach (var p in pairs)
            {
                int la = f.GlyphOf(p[0]), acc = f.GlyphOf(p[2]), ua = f.GlyphOf(p[3]);
                if (la < 0 || acc < 0 || ua < 0) continue;
                int accH = f.Box(acc).H;
                low = f.Box(la).YMax - accH;
                cap = f.Box(ua).YMax - accH;
                log(string.Format("  aksan yuksekligi '{0}'/'{1}' harflerinden olculdu: kucuk={2}, buyuk={3}", (char)p[0], (char)p[3], low, cap));
                return;
            }
            // fallback: x-height / cap height + 8%
            int xh = f.Box(f.GlyphOf('x')).YMax, ch = f.Box(f.GlyphOf('H')).YMax;
            int gap = (int)(ch * 0.08);
            low = xh + gap; cap = ch + gap;
            log("  aksan yuksekligi tahmin edildi: kucuk=" + low + ", buyuk=" + cap);
        }

        static int CedillaDy(TrueTypeFont f, int ag, bool upper)
        {
            int c = f.GlyphOf(upper ? 'Ç' : 'ç');
            if (c >= 0)
            {
                if (f.IsComposite(c))
                {
                    var comp = f.Components(c).FirstOrDefault(x => x[0] == ag);
                    if (comp != null) return comp[2];
                }
                // simple ç (e.g. converted CFF fonts): the standalone cedilla may float below the letter,
                // so raise it until its top reaches just above the baseline and joins the stroke
                int dy = f.Box(c).YMin - f.Box(ag).YMin;
                int top = f.Box(ag).YMax + dy, want = f.UnitsPerEm / 20;
                if (top < want) dy += want - top;
                return dy;
            }
            return 0;
        }

        static bool CedillaDx(TrueTypeFont f, int ag, bool upper, out int offsetFromCentre)
        {
            offsetFromCentre = 0;
            int c = f.GlyphOf(upper ? 'Ç' : 'ç'), basec = f.GlyphOf(upper ? 'C' : 'c');
            if (c < 0 || basec < 0 || !f.IsComposite(c)) return false;
            var comp = f.Components(c).FirstOrDefault(x => x[0] == ag);
            if (comp == null) return false;
            offsetFromCentre = f.Box(ag).Cx + comp[1] - f.Box(basec).Cx;
            return true;
        }
    }
}
