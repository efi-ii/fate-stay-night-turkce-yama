using System;
using System.Linq;
using FsnCeviri;

// Compares two PO files entry by entry (context, id, plural, strings).
static class PoCompare
{
    static int Main(string[] a)
    {
        var x = PoFile.Load(a[0]).Entries; var y = PoFile.Load(a[1]).Entries;
        int diff = 0;
        if (x.Count != y.Count) { Console.WriteLine("girdi sayisi: " + x.Count + " vs " + y.Count); diff++; }
        for (int i = 0; i < Math.Min(x.Count, y.Count); i++)
        {
            var p = x[i]; var q = y[i];
            if (p.Context != q.Context || p.Id != q.Id || p.IdPlural != q.IdPlural || !p.Str.SequenceEqual(q.Str))
            {
                diff++;
                if (diff < 8) Console.WriteLine("fark [" + p.Context + "] " + Trim(string.Join("|", p.Str)) + "  =>  " + Trim(string.Join("|", q.Str)));
            }
        }
        Console.WriteLine(a[0] + ": " + x.Count + " girdi, " + diff + " fark");
        return 0;
    }
    static string Trim(string s) { s = s.Replace("\n", "\\n"); return s.Length > 70 ? s.Substring(0, 70) + "…" : s; }
}
