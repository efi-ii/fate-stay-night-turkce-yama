using System;
using System.IO;
using System.Text;

namespace FsnCeviri
{
    /// <summary>
    /// KiriKiri text file encodings:
    ///   FE FE 00 FF FE : xor obfuscated UTF-16
    ///   FE FE 01 FF FE : bit-swap obfuscated UTF-16
    ///   FE FE 02 FF FE : int64 packed, int64 orig, zlib(UTF-16LE)
    ///   FF FE          : plain UTF-16LE,  EF BB BF : UTF-8
    /// </summary>
    public static class TextCodec
    {
        const char Bom = '﻿';

        public static bool IsKrEncoded(byte[] b)
        {
            return b.Length >= 5 && b[0] == 0xFE && b[1] == 0xFE && b[3] == 0xFF && b[4] == 0xFE;
        }

        public static string Decode(byte[] b) { return Strip(DecodeRaw(b)); }

        /// <summary>Decodes without removing a leading BOM character inside the payload.</summary>
        public static string DecodeRaw(byte[] b)
        {
            if (IsKrEncoded(b))
            {
                int mode = b[2];
                if (mode == 2)
                {
                    long packed = BitConverter.ToInt64(b, 5);
                    long orig = BitConverter.ToInt64(b, 13);
                    var z = new byte[packed];
                    Buffer.BlockCopy(b, 21, z, 0, (int)packed);
                    return Encoding.Unicode.GetString(Xp3Reader.ZlibDecompress(z, (int)orig));
                }
                var sb = new StringBuilder();
                for (int i = 5; i + 1 < b.Length; i += 2)
                {
                    int ch = b[i] | (b[i + 1] << 8);
                    if (mode == 0)
                    {
                        if (ch >= 0x20) ch = ch ^ (((ch & 0xFE) << 8) ^ 1);
                    }
                    else if (mode == 1)
                    {
                        ch = ((ch & 0xAAAA) >> 1) | ((ch & 0x5555) << 1);
                    }
                    sb.Append((char)ch);
                }
                return sb.ToString();
            }
            if (b.Length >= 2 && b[0] == 0xFF && b[1] == 0xFE) return Encoding.Unicode.GetString(b, 2, b.Length - 2);
            if (b.Length >= 3 && b[0] == 0xEF && b[1] == 0xBB && b[2] == 0xBF) return Encoding.UTF8.GetString(b, 3, b.Length - 3);
            try { return new UTF8Encoding(false, true).GetString(b); }
            catch { return Encoding.GetEncoding(932).GetString(b); } // Shift-JIS
        }

        static string Strip(string s) { return s.Length > 0 && s[0] == Bom ? s.Substring(1) : s; }

        /// <summary>Plain UTF-16LE with BOM: KiriKiri reads it natively.</summary>
        public static byte[] EncodePlain(string s)
        {
            var body = Encoding.Unicode.GetBytes(Strip(s));
            var outp = new byte[body.Length + 2];
            outp[0] = 0xFF; outp[1] = 0xFE;
            Buffer.BlockCopy(body, 0, outp, 2, body.Length);
            return outp;
        }

        /// <summary>KiriKiri compressed text (mode 2), same as the original patch files.</summary>
        public static byte[] EncodeCompressed(string s)
        {
            byte[] raw = Encoding.Unicode.GetBytes(s);
            byte[] z = Xp3Writer.ZlibCompress(raw);
            var ms = new MemoryStream();
            var w = new BinaryWriter(ms);
            w.Write(new byte[] { 0xFE, 0xFE, 0x02, 0xFF, 0xFE });
            w.Write((long)z.Length);
            w.Write((long)raw.Length);
            w.Write(z);
            w.Flush();
            return ms.ToArray();
        }
    }
}
