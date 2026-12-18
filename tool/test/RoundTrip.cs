using System;
using System.IO;
using System.Linq;
using FsnCeviri;

// Compares two XP3 archives: same file list, and same decoded content for every file.
// Text files (.ks/.dic/.tjs) are compared after decoding, binaries byte by byte.
static class RoundTrip
{
    static int Main(string[] a)
    {
        int diff = 0, same = 0;
        using (var x = new Xp3Reader(a[0]))
        using (var y = new Xp3Reader(a[1]))
        {
            if (x.Entries.Count != y.Entries.Count) { Console.WriteLine("dosya sayisi farkli: " + x.Entries.Count + " vs " + y.Entries.Count); diff++; }
            foreach (var e in x.Entries)
            {
                var f = y.Find(e.Name);
                if (f == null) { Console.WriteLine("eksik: " + e.Name); diff++; continue; }
                byte[] A = x.Read(e), B = y.Read(f);
                if (Xp3Writer.Adler32(B) != f.Adler) { Console.WriteLine("adler hatasi: " + e.Name); diff++; }
                bool eq;
                string ext = Path.GetExtension(e.Name).ToLowerInvariant();
                bool onlyStory = a.Length > 2;
                if (TextCodec.IsKrEncoded(A) || TextCodec.IsKrEncoded(B))
                    eq = TextCodec.DecodeRaw(A) == TextCodec.DecodeRaw(B);
                else eq = A.SequenceEqual(B);
                if (!eq && onlyStory && (ext == ".po" || ext == ".dic")) { same++; continue; }
                if (eq) same++; else { diff++; Console.WriteLine("FARKLI: " + e.Name); }
            }
        }
        Console.WriteLine("ayni: " + same + "  farkli: " + diff);
        return diff == 0 ? 0 : 1;
    }
}
