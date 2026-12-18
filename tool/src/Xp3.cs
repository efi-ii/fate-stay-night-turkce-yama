using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace FsnCeviri
{
    public class Xp3Segment
    {
        public uint Flags;          // 1 = zlib compressed
        public long Offset;
        public long OriginalSize;
        public long PackedSize;
    }

    public class Xp3Entry
    {
        public string Name;
        public uint Flags;          // info flags (0x80000000 = protected)
        public long OriginalSize;
        public long PackedSize;
        public uint Adler;
        public List<Xp3Segment> Segments = new List<Xp3Segment>();
    }

    /// <summary>KiriKiri2 / KiriKiri Z XP3 archive reader (unencrypted).</summary>
    public class Xp3Reader : IDisposable
    {
        static readonly byte[] Magic = { 0x58, 0x50, 0x33, 0x0D, 0x0A, 0x20, 0x0A, 0x1A, 0x8B, 0x67, 0x01 };
        readonly FileStream fs;
        readonly BinaryReader br;
        public readonly List<Xp3Entry> Entries = new List<Xp3Entry>();
        public readonly string Path;

        public Xp3Reader(string path)
        {
            Path = path;
            fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 16);
            br = new BinaryReader(fs);
            byte[] m = br.ReadBytes(11);
            for (int i = 0; i < 11; i++)
                if (m[i] != Magic[i]) throw new InvalidDataException("XP3 degil: " + path);

            long indexOfs = br.ReadInt64();
            // KiriKiri2 v2.30+ header: 0x17 cushion
            if (indexOfs == 0x17)
            {
                // 0x13: minor version(4) 0x17: 0x80 0x18: 0(8) 0x20: real index offset
                fs.Position = 0x20;
                indexOfs = br.ReadInt64();
            }
            ReadIndex(indexOfs);
        }

        void ReadIndex(long ofs)
        {
            while (true)
            {
                fs.Position = ofs;
                byte flag = br.ReadByte();
                byte[] index;
                if ((flag & 7) == 1)
                {
                    long packed = br.ReadInt64();
                    long orig = br.ReadInt64();
                    index = ZlibDecompress(br.ReadBytes((int)packed), (int)orig);
                }
                else
                {
                    long size = br.ReadInt64();
                    index = br.ReadBytes((int)size);
                }
                ParseIndex(index);
                if ((flag & 0x80) == 0) break;
                // continued index (rare) - not used by modern archives
                break;
            }
        }

        void ParseIndex(byte[] index)
        {
            var r = new BinaryReader(new MemoryStream(index));
            while (r.BaseStream.Position + 12 <= index.Length)
            {
                string tag = Encoding.ASCII.GetString(r.ReadBytes(4));
                long size = r.ReadInt64();
                long end = r.BaseStream.Position + size;
                if (tag == "File")
                {
                    var e = new Xp3Entry();
                    while (r.BaseStream.Position + 12 <= end)
                    {
                        string ct = Encoding.ASCII.GetString(r.ReadBytes(4));
                        long cs = r.ReadInt64();
                        long cend = r.BaseStream.Position + cs;
                        if (ct == "info")
                        {
                            e.Flags = r.ReadUInt32();
                            e.OriginalSize = r.ReadInt64();
                            e.PackedSize = r.ReadInt64();
                            int len = r.ReadUInt16();
                            e.Name = Encoding.Unicode.GetString(r.ReadBytes(len * 2));
                        }
                        else if (ct == "segm")
                        {
                            while (r.BaseStream.Position + 28 <= cend)
                            {
                                var s = new Xp3Segment();
                                s.Flags = r.ReadUInt32();
                                s.Offset = r.ReadInt64();
                                s.OriginalSize = r.ReadInt64();
                                s.PackedSize = r.ReadInt64();
                                e.Segments.Add(s);
                            }
                        }
                        else if (ct == "adlr")
                        {
                            e.Adler = r.ReadUInt32();
                        }
                        r.BaseStream.Position = cend;
                    }
                    if (e.Name != null) Entries.Add(e);
                }
                r.BaseStream.Position = end;
            }
        }

        public byte[] Read(Xp3Entry e)
        {
            var outp = new byte[e.OriginalSize];
            long pos = 0;
            foreach (var s in e.Segments)
            {
                fs.Position = s.Offset;
                byte[] raw = br.ReadBytes((int)s.PackedSize);
                byte[] data = (s.Flags & 7) == 1 ? ZlibDecompress(raw, (int)s.OriginalSize) : raw;
                Buffer.BlockCopy(data, 0, outp, (int)pos, data.Length);
                pos += data.Length;
            }
            return outp;
        }

        public byte[] ReadRaw(Xp3Segment s)
        {
            fs.Position = s.Offset;
            return br.ReadBytes((int)s.PackedSize);
        }

        public Xp3Entry Find(string name)
        {
            foreach (var e in Entries)
                if (string.Equals(e.Name, name, StringComparison.OrdinalIgnoreCase)) return e;
            return null;
        }

        public static byte[] ZlibDecompress(byte[] data, int origSize)
        {
            // skip 2-byte zlib header, ignore trailing adler32
            using (var ms = new MemoryStream(data, 2, data.Length - 2))
            using (var ds = new DeflateStream(ms, CompressionMode.Decompress))
            {
                var outp = new byte[origSize];
                int read = 0;
                while (read < origSize)
                {
                    int n = ds.Read(outp, read, origSize - read);
                    if (n <= 0) break;
                    read += n;
                }
                return outp;
            }
        }

        public void Dispose() { br.Close(); }
    }

    /// <summary>One file going into a new archive: either new data, or a raw copy from another archive.</summary>
    public class Xp3OutEntry
    {
        public string Name;
        public byte[] Data;            // new content (will be zlib compressed if it helps)
        public Xp3Reader Source;       // or: copy packed segments verbatim from here
        public Xp3Entry SourceEntry;
        public static readonly HashSet<string> StoreOnly = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            { ".png", ".jpg", ".jpeg", ".webp", ".ogg", ".mpg", ".mp4", ".wmv", ".tlg" };
    }

    /// <summary>Writes an unencrypted XP3 archive (same layout KiriKiri Z / the English patch uses).</summary>
    public static class Xp3Writer
    {
        public static void Write(string outPath, IList<Xp3OutEntry> files, Action<int, int> progress = null)
        {
            var index = new MemoryStream();
            var iw = new BinaryWriter(index);
            string tmp = outPath + ".tmp";
            using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 20))
            {
                var w = new BinaryWriter(fs);
                w.Write(new byte[] { 0x58, 0x50, 0x33, 0x0D, 0x0A, 0x20, 0x0A, 0x1A, 0x8B, 0x67, 0x01 });
                w.Write((long)0); // index offset placeholder

                int done = 0;
                foreach (var f in files)
                {
                    var segs = new List<Xp3Segment>();
                    long origSize, packedSize;
                    uint adler, infoFlags = 0;
                    if (f.Data == null)
                    {
                        var se = f.SourceEntry;
                        foreach (var s in se.Segments)
                        {
                            var ns = new Xp3Segment { Flags = s.Flags, OriginalSize = s.OriginalSize, PackedSize = s.PackedSize, Offset = fs.Position };
                            w.Write(f.Source.ReadRaw(s));
                            segs.Add(ns);
                        }
                        origSize = se.OriginalSize; packedSize = se.PackedSize; adler = se.Adler; infoFlags = se.Flags;
                    }
                    else
                    {
                        byte[] data = f.Data;
                        adler = Adler32(data);
                        byte[] packed = data;
                        bool comp = false;
                        if (!Xp3OutEntry.StoreOnly.Contains(System.IO.Path.GetExtension(f.Name)))
                        {
                            byte[] z = ZlibCompress(data);
                            if (z.Length < data.Length) { packed = z; comp = true; }
                        }
                        segs.Add(new Xp3Segment { Flags = (uint)(comp ? 1 : 0), Offset = fs.Position, OriginalSize = data.Length, PackedSize = packed.Length });
                        w.Write(packed);
                        origSize = data.Length; packedSize = packed.Length;
                    }

                    string name = f.Name.Replace('\\', '/');
                    byte[] nameBytes = Encoding.Unicode.GetBytes(name);
                    var file = new MemoryStream();
                    var fw = new BinaryWriter(file);
                    fw.Write(Encoding.ASCII.GetBytes("info"));
                    fw.Write((long)(4 + 8 + 8 + 2 + nameBytes.Length));
                    fw.Write(infoFlags);
                    fw.Write(origSize);
                    fw.Write(packedSize);
                    fw.Write((ushort)name.Length);
                    fw.Write(nameBytes);
                    fw.Write(Encoding.ASCII.GetBytes("segm"));
                    fw.Write((long)(28 * segs.Count));
                    foreach (var s in segs)
                    {
                        fw.Write(s.Flags);
                        fw.Write(s.Offset);
                        fw.Write(s.OriginalSize);
                        fw.Write(s.PackedSize);
                    }
                    fw.Write(Encoding.ASCII.GetBytes("adlr"));
                    fw.Write((long)4);
                    fw.Write(adler);
                    fw.Flush();

                    iw.Write(Encoding.ASCII.GetBytes("File"));
                    iw.Write(file.Length);
                    iw.Write(file.ToArray());
                    done++;
                    if (progress != null) progress(done, files.Count);
                }
                iw.Flush();

                long indexOfs = fs.Position;
                byte[] rawIndex = index.ToArray();
                byte[] packedIndex = ZlibCompress(rawIndex);
                w.Write((byte)1);
                w.Write((long)packedIndex.Length);
                w.Write((long)rawIndex.Length);
                w.Write(packedIndex);
                fs.Position = 11;
                w.Write(indexOfs);
                w.Flush();
            }
            if (File.Exists(outPath)) File.Delete(outPath);
            File.Move(tmp, outPath);
        }

        public static byte[] ZlibCompress(byte[] data)
        {
            var ms = new MemoryStream();
            ms.WriteByte(0x78); ms.WriteByte(0xDA);
            using (var ds = new DeflateStream(ms, CompressionLevel.Optimal, true))
                ds.Write(data, 0, data.Length);
            uint a = Adler32(data);
            ms.WriteByte((byte)(a >> 24)); ms.WriteByte((byte)(a >> 16));
            ms.WriteByte((byte)(a >> 8)); ms.WriteByte((byte)a);
            return ms.ToArray();
        }

        public static uint Adler32(byte[] data)
        {
            uint a = 1, b = 0;
            int i = 0, n = data.Length;
            while (n > 0)
            {
                int t = n < 3800 ? n : 3800;
                n -= t;
                while (t-- > 0) { a += data[i++]; b += a; }
                a %= 65521; b %= 65521;
            }
            return (b << 16) | a;
        }
    }
}
