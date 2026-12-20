using System;
using System.Collections.Generic;
using System.Linq;

namespace FsnCeviri
{
    /// <summary>
    /// Turns an OpenType/CFF font into a TrueType (glyf) font in memory, so the Turkish letter
    /// builder can work on it. Type 2 charstrings are interpreted and every cubic curve is
    /// approximated with quadratic ones.
    /// </summary>
    public partial class TrueTypeFont
    {
        static List<byte[]> CffIndex(byte[] b, ref int p)
        {
            var list = new List<byte[]>();
            int count = U16(b, p); p += 2;
            if (count == 0) return list;
            int os = b[p++], q0 = p;
            Func<int, int> off = i => { int v = 0; for (int k = 0; k < os; k++) v = (v << 8) | b[q0 + i * os + k]; return v; };
            int data = p + (count + 1) * os - 1;
            for (int i = 0; i < count; i++)
            {
                int s = off(i), e = off(i + 1);
                var item = new byte[e - s]; Buffer.BlockCopy(b, data + s, item, 0, e - s); list.Add(item);
            }
            p = data + off(count);
            return list;
        }

        static Dictionary<int, List<double>> CffDict(byte[] b, int s, int e)
        {
            var d = new Dictionary<int, List<double>>(); var ops = new List<double>();
            int p = s;
            while (p < e)
            {
                int b0 = b[p];
                if (b0 <= 21)
                {
                    int op = b0; p++;
                    if (b0 == 12) op = 1200 + b[p++];
                    d[op] = ops; ops = new List<double>();
                }
                else if (b0 == 28) { ops.Add((short)((b[p + 1] << 8) | b[p + 2])); p += 3; }
                else if (b0 == 29) { ops.Add((int)((b[p + 1] << 24) | (b[p + 2] << 16) | (b[p + 3] << 8) | b[p + 4])); p += 5; }
                else if (b0 == 30)
                {
                    p++; var sb = new System.Text.StringBuilder(); bool end = false;
                    while (!end)
                    {
                        int by = b[p++];
                        foreach (int nib in new[] { by >> 4, by & 15 })
                        {
                            if (nib <= 9) sb.Append((char)('0' + nib));
                            else if (nib == 10) sb.Append('.');
                            else if (nib == 11) sb.Append('E');
                            else if (nib == 12) sb.Append("E-");
                            else if (nib == 14) sb.Append('-');
                            else if (nib == 15) { end = true; break; }
                        }
                    }
                    double v; double.TryParse(sb.ToString(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v);
                    ops.Add(v);
                }
                else if (b0 >= 32 && b0 <= 246) { ops.Add(b0 - 139); p++; }
                else if (b0 >= 247 && b0 <= 250) { ops.Add((b0 - 247) * 256 + b[p + 1] + 108); p += 2; }
                else if (b0 >= 251 && b0 <= 254) { ops.Add(-(b0 - 251) * 256 - b[p + 1] - 108); p += 2; }
                else p++;
            }
            return d;
        }

        static int Bias(int n) { return n < 1240 ? 107 : n < 33900 ? 1131 : 32768; }

        class Path
        {
            // each contour: list of points {x, y, kind} kind 0 = on curve, 1 = cubic control
            public List<List<double[]>> Contours = new List<List<double[]>>();
            public double X, Y;
            List<double[]> cur;
            public void Move(double dx, double dy) { Close(); X += dx; Y += dy; cur = new List<double[]> { new[] { X, Y, 0 } }; }
            public void Line(double dx, double dy) { X += dx; Y += dy; cur.Add(new[] { X, Y, 0 }); }
            public void Curve(double a, double b, double c, double d, double e, double f)
            {
                double x1 = X + a, y1 = Y + b, x2 = x1 + c, y2 = y1 + d; X = x2 + e; Y = y2 + f;
                cur.Add(new[] { x1, y1, 1 }); cur.Add(new[] { x2, y2, 1 }); cur.Add(new[] { X, Y, 0 });
            }
            public void Close() { if (cur != null && cur.Count > 1) Contours.Add(cur); cur = null; }
        }

        class CharstringRunner
        {
            public List<byte[]> GSubrs, Subrs;
            public Path P = new Path();
            List<double> st = new List<double>();
            int stems; bool widthDone;
            public bool Seac;

            void Width(bool odd) { if (!widthDone && odd && st.Count > 0) st.RemoveAt(0); widthDone = true; }

            public bool Run(byte[] c)
            {
                int p = 0;
                while (p < c.Length)
                {
                    int b0 = c[p++];
                    if (b0 >= 32 || b0 == 28)
                    {
                        if (b0 == 28) { st.Add((short)((c[p] << 8) | c[p + 1])); p += 2; }
                        else if (b0 <= 246) st.Add(b0 - 139);
                        else if (b0 <= 250) st.Add((b0 - 247) * 256 + c[p++] + 108);
                        else if (b0 <= 254) st.Add(-(b0 - 251) * 256 - c[p++] - 108);
                        else { st.Add(((c[p] << 24) | (c[p + 1] << 16) | (c[p + 2] << 8) | c[p + 3]) / 65536.0); p += 4; }
                        continue;
                    }
                    int i = 0;
                    switch (b0)
                    {
                        case 1: case 3: case 18: case 23:
                            Width(st.Count % 2 == 1); stems += st.Count / 2; st.Clear(); break;
                        case 19: case 20:
                            Width(st.Count % 2 == 1); stems += st.Count / 2; st.Clear(); p += (stems + 7) / 8; break;
                        case 21: Width(st.Count > 2); P.Move(st[0], st[1]); st.Clear(); break;
                        case 22: Width(st.Count > 1); P.Move(st[0], 0); st.Clear(); break;
                        case 4: Width(st.Count > 1); P.Move(0, st[0]); st.Clear(); break;
                        case 5: for (; i + 1 < st.Count; i += 2) P.Line(st[i], st[i + 1]); st.Clear(); break;
                        case 6: case 7:
                            {
                                bool h = b0 == 6;
                                for (; i < st.Count; i++) { if (h) P.Line(st[i], 0); else P.Line(0, st[i]); h = !h; }
                                st.Clear(); break;
                            }
                        case 8: for (; i + 5 < st.Count; i += 6) P.Curve(st[i], st[i + 1], st[i + 2], st[i + 3], st[i + 4], st[i + 5]); st.Clear(); break;
                        case 27:
                            {
                                double dy1 = 0; if (st.Count % 2 == 1) { dy1 = st[0]; i = 1; }
                                for (; i + 3 < st.Count; i += 4) { P.Curve(st[i], dy1, st[i + 1], st[i + 2], st[i + 3], 0); dy1 = 0; }
                                st.Clear(); break;
                            }
                        case 26:
                            {
                                double dx1 = 0; if (st.Count % 2 == 1) { dx1 = st[0]; i = 1; }
                                for (; i + 3 < st.Count; i += 4) { P.Curve(dx1, st[i], st[i + 1], st[i + 2], 0, st[i + 3]); dx1 = 0; }
                                st.Clear(); break;
                            }
                        case 30: case 31:
                            {
                                bool h = b0 == 31;
                                for (; i + 3 < st.Count; i += 4)
                                {
                                    double last = (st.Count - i == 5) ? st[i + 4] : 0;
                                    if (h) P.Curve(st[i], 0, st[i + 1], st[i + 2], last, st[i + 3]);
                                    else P.Curve(0, st[i], st[i + 1], st[i + 2], st[i + 3], last);
                                    h = !h;
                                }
                                st.Clear(); break;
                            }
                        case 24:
                            for (; i + 5 < st.Count - 2; i += 6) P.Curve(st[i], st[i + 1], st[i + 2], st[i + 3], st[i + 4], st[i + 5]);
                            P.Line(st[i], st[i + 1]); st.Clear(); break;
                        case 25:
                            for (; i + 1 < st.Count - 6; i += 2) P.Line(st[i], st[i + 1]);
                            P.Curve(st[i], st[i + 1], st[i + 2], st[i + 3], st[i + 4], st[i + 5]); st.Clear(); break;
                        case 10: case 29:
                            {
                                var subrs = b0 == 10 ? Subrs : GSubrs;
                                int n = (int)st[st.Count - 1]; st.RemoveAt(st.Count - 1);
                                if (!Run(subrs[n + Bias(subrs.Count)])) return false;
                                break;
                            }
                        case 11: return true;
                        case 14:
                            Width(st.Count == 1 || st.Count == 5);
                            if (st.Count == 4) Seac = true;
                            P.Close(); return false;
                        case 12:
                            {
                                int b1 = c[p++]; var s = st;
                                if (b1 == 35) { P.Curve(s[0], s[1], s[2], s[3], s[4], s[5]); P.Curve(s[6], s[7], s[8], s[9], s[10], s[11]); }
                                else if (b1 == 34) { P.Curve(s[0], 0, s[1], s[2], s[3], 0); P.Curve(s[4], 0, s[5], -s[2], s[6], 0); }
                                else if (b1 == 36) { P.Curve(s[0], s[1], s[2], s[3], s[4], 0); P.Curve(s[5], 0, s[6], s[7], s[8], -(s[1] + s[3] + s[7])); }
                                else if (b1 == 37)
                                {
                                    double x0 = P.X, y0 = P.Y, dx = 0, dy = 0;
                                    for (int k = 0; k < 10; k += 2) { dx += s[k]; dy += s[k + 1]; }
                                    P.Curve(s[0], s[1], s[2], s[3], s[4], s[5]);
                                    double ex, ey;
                                    if (Math.Abs(dx) > Math.Abs(dy)) { ex = s[10]; ey = y0 - (P.Y + s[7] + s[9]); }
                                    else { ex = x0 - (P.X + s[6] + s[8]); ey = s[10]; }
                                    P.Curve(s[6], s[7], s[8], s[9], ex, ey);
                                }
                                else if (b1 == 9) { s[s.Count - 1] = Math.Abs(s[s.Count - 1]); break; }
                                else if (b1 == 10) { double v = s[s.Count - 2] + s[s.Count - 1]; s.RemoveRange(s.Count - 2, 2); s.Add(v); break; }
                                else if (b1 == 11) { double v = s[s.Count - 2] - s[s.Count - 1]; s.RemoveRange(s.Count - 2, 2); s.Add(v); break; }
                                else if (b1 == 12) { double v = s[s.Count - 2] / s[s.Count - 1]; s.RemoveRange(s.Count - 2, 2); s.Add(v); break; }
                                else if (b1 == 24) { double v = s[s.Count - 2] * s[s.Count - 1]; s.RemoveRange(s.Count - 2, 2); s.Add(v); break; }
                                else if (b1 == 14) { s[s.Count - 1] = -s[s.Count - 1]; break; }
                                else if (b1 == 18) { s.RemoveAt(s.Count - 1); break; }
                                else if (b1 == 27) { s.Add(s[s.Count - 1]); break; }
                                else if (b1 == 28) { double t = s[s.Count - 1]; s[s.Count - 1] = s[s.Count - 2]; s[s.Count - 2] = t; break; }
                                st.Clear(); break;
                            }
                        default: st.Clear(); break;
                    }
                }
                return true;
            }
        }

        /// <summary>Quadratic TrueType contour points from a cubic contour (direction reversed).</summary>
        static List<int[]> ToQuadratic(List<double[]> c)
        {
            var pts = new List<double[]>();
            pts.Add(new[] { c[0][0], c[0][1], 1 });
            int i = 1;
            while (i < c.Count)
            {
                if (c[i][2] == 0) { pts.Add(new[] { c[i][0], c[i][1], 1 }); i++; continue; }
                double[] p0 = c[i - 1], p1 = c[i], p2 = c[i + 1], p3 = c[i + 2];
                double ex = p3[0] - 3 * p2[0] + 3 * p1[0] - p0[0], ey = p3[1] - 3 * p2[1] + 3 * p1[1] - p0[1];
                double err = Math.Sqrt(ex * ex + ey * ey) * Math.Sqrt(3) / 36;
                int n = Math.Max(1, Math.Min(8, (int)Math.Ceiling(Math.Pow(err / 0.4, 1.0 / 3))));
                for (int k = 0; k < n; k++)
                {
                    double t0 = (double)k / n, t1 = (double)(k + 1) / n;
                    Func<double, int, double> B = (t, ax) => { double u = 1 - t; return u * u * u * p0[ax] + 3 * u * u * t * p1[ax] + 3 * u * t * t * p2[ax] + t * t * t * p3[ax]; };
                    Func<double, int, double> D = (t, ax) => { double u = 1 - t; return 3 * (u * u * (p1[ax] - p0[ax]) + 2 * u * t * (p2[ax] - p1[ax]) + t * t * (p3[ax] - p2[ax])); };
                    double h = t1 - t0;
                    // sub-cubic control points, then the quadratic control (3(c1+c2) - a - b) / 4
                    double ax_ = B(t0, 0), ay = B(t0, 1), bx = B(t1, 0), by = B(t1, 1);
                    double c1x = ax_ + D(t0, 0) * h / 3, c1y = ay + D(t0, 1) * h / 3;
                    double c2x = bx - D(t1, 0) * h / 3, c2y = by - D(t1, 1) * h / 3;
                    pts.Add(new[] { (3 * (c1x + c2x) - ax_ - bx) / 4, (3 * (c1y + c2y) - ay - by) / 4, 0 });
                    pts.Add(new[] { bx, by, 1 });
                }
                i += 3;
            }
            var r = new List<int[]>();
            foreach (var p in pts)
            {
                var q = new[] { (int)Math.Round(p[0]), (int)Math.Round(p[1]), (int)p[2] };
                if (r.Count > 0 && q[2] == 1 && r[r.Count - 1][2] == 1 && r[r.Count - 1][0] == q[0] && r[r.Count - 1][1] == q[1]) continue;
                r.Add(q);
            }
            if (r.Count > 1 && r[r.Count - 1][2] == 1 && r[r.Count - 1][0] == r[0][0] && r[r.Count - 1][1] == r[0][1]) r.RemoveAt(r.Count - 1);
            r.Reverse();
            return r;
        }

        /// <summary>Fills Glyphs from the 'CFF ' table and turns the font into a TrueType one.</summary>
        void ConvertCff()
        {
            byte[] b = Tables["CFF "];
            int p = b[2];
            CffIndex(b, ref p);                          // names
            var top = CffIndex(b, ref p)[0];
            CffIndex(b, ref p);                          // strings
            var gsubrs = CffIndex(b, ref p);
            var tb = new byte[top.Length]; Buffer.BlockCopy(top, 0, tb, 0, top.Length);
            var td = CffDict(tb, 0, tb.Length);
            if (td.ContainsKey(1230)) throw new Exception("CID CFF fontlar desteklenmiyor.");
            int csOff = (int)td[17][0];
            var charstrings = CffIndex(b, ref csOff);
            var subrs = new List<byte[]>();
            if (td.ContainsKey(18))
            {
                int psize = (int)td[18][0], poff = (int)td[18][1];
                var pd = CffDict(b, poff, poff + psize);
                if (pd.ContainsKey(19)) { int so = poff + (int)pd[19][0]; subrs = CffIndex(b, ref so); }
            }
            int maxPts = 0, maxCont = 0, seac = 0;
            Glyphs.Clear();
            foreach (var cs in charstrings)
            {
                var run = new CharstringRunner { GSubrs = gsubrs, Subrs = subrs };
                run.Run(cs); run.P.Close();
                if (run.Seac) seac++;
                var s = new Simple();
                foreach (var c in run.P.Contours)
                {
                    var q = ToQuadratic(c);
                    if (q.Count < 2) continue;
                    foreach (var pt in q) { s.X.Add(pt[0]); s.Y.Add(pt[1]); s.OnCurve.Add(pt[2] == 1); }
                    s.EndPts.Add(s.X.Count - 1);
                }
                Glyphs.Add(s.EndPts.Count == 0 ? new byte[0] : EncodeSimple(s));
                maxPts = Math.Max(maxPts, s.X.Count); maxCont = Math.Max(maxCont, s.EndPts.Count);
            }
            if (seac > 0) Console.WriteLine("  Uyari: " + seac + " glifte seac (eski aksan birlestirme) var, aksanlari atlandi.");
            Tables.Remove("CFF "); Tables.Remove("VORG");
            var maxp = new byte[32];
            W32(maxp, 0, 0x00010000); W16(maxp, 4, Glyphs.Count);
            W16(maxp, 6, maxPts + 200); W16(maxp, 8, maxCont + 20);
            W16(maxp, 14, 2);
            Tables["maxp"] = maxp;
            Tables["glyf"] = new byte[0]; Tables["loca"] = new byte[0];
            SfntVersion = 0x00010000;
        }
    }
}
