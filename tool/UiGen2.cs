using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

class UiGen2
{
    static string ExtDir = @"ilerleme\tmp\ui_png_ext";
    static string BaseDir = @"ilerleme\tmp\ui_png";
    static string OutDir = @"ilerleme\tmp\ui_out_ext_1920";
    static string TitleBgDir = @"ilerleme\tmp\ui_png_ext"; // ta_back_hf/ubw (hd_tum webp -> png)

    static void Main()
    {
        Directory.CreateDirectory(OutDir);

        // 1) t_english_original (4-line Realta Nua title screen subtitle)
        Make4LineSubtitle("t_english_original.png", "t_english_original.png");

        // 2) tb_logo4* & tc_logo4* (3-line title subtitles)
        foreach (var f in Directory.GetFiles(ExtDir, "t?_logo4*.png"))
        {
            string name = Path.GetFileName(f);
            Color fill = name.Contains("_ubw") ? Color.FromArgb(255, 252, 230)
                       : name.Contains("_hf")  ? Color.FromArgb(255, 240, 246)
                       : Color.FromArgb(245, 248, 255);
            Color glow = name.Contains("_ubw") ? Color.FromArgb(245, 225, 140)
                       : name.Contains("_hf")  ? Color.FromArgb(240, 170, 200)
                       : Color.FromArgb(170, 195, 230);
            Make3LineSubtitle(f, Path.Combine(OutDir, name), fill, glow);
        }

        // 3) All 50 click-animation sprites (tsa_*, tsb_*, tsc_*)
        foreach (var f in Directory.GetFiles(ExtDir, "ts*.png"))
        {
            string name = Path.GetFileName(f);
            string label = name.Contains("_config") ? "AYARLAR"
                         : name.Contains("_start")  ? "BAŞLAT"
                         : name.Contains("_load")   ? "YÜKLE"
                         : name.Contains("_extra")  ? "EKSTRA"
                         : name.Contains("_last")   ? "SON BÖLÜM"
                         : null;
            if (label != null)
                MakeClickAnim(f, Path.Combine(OutDir, name), label);
        }

        // 4) All Caution screens (ta_caution*, tb_caution*, tc_caution*)
        foreach (var f in Directory.GetFiles(ExtDir, "t?_caution*.png"))
        {
            string name = Path.GetFileName(f);
            bool isH = name.Contains("_h.");
            string bgPath = PickCautionBg(name);
            MakeCautionScreen(f, bgPath, Path.Combine(OutDir, name), isH);
        }

        // 5) UBW flash composite backgrounds (bg_a = first 3 lines, bg_b = all 8 lines)
        MakeUbwComposite(Path.Combine(ExtDir, "102無限の剣製・呪文bg_a.png"), Path.Combine(OutDir, "102無限の剣製・呪文bg_a.png"), 3);
        MakeUbwComposite(Path.Combine(ExtDir, "102無限の剣製・呪文bg_b.png"), Path.Combine(OutDir, "102無限の剣製・呪文bg_b.png"), 8);

        Console.WriteLine("UiGen2 OK: all Caution, UBW bg, Title subtitle, and 50 click-anim PNGs generated.");
    }

    static string PickCautionBg(string name)
    {
        if (name.StartsWith("ta_caution_hf")) return Path.Combine(TitleBgDir, "ta_back_hf.png");
        if (name.StartsWith("ta_caution_ubw")) return Path.Combine(TitleBgDir, "ta_back_ubw.png");
        if (name.StartsWith("ta_caution")) return Path.Combine(ExtDir, "ta_back.png");
        if (name.StartsWith("tc_caution")) return Path.Combine(ExtDir, "tc_back.png");
        if (name.Contains("_norealta")) return Path.Combine(BaseDir, "tb_back_norealta.png");
        if (name.Contains("_ubw")) return Path.Combine(BaseDir, "tb_back_ubw.png");
        if (name.Contains("_hf")) return Path.Combine(BaseDir, "tb_back_hf.png");
        if (name.Contains("_fate")) return Path.Combine(BaseDir, "tb_back_fate.png");
        return Path.Combine(BaseDir, "tb_back.png");
    }

    static void DrawVectorText2x(Graphics g, string text, string fontName, FontStyle style, float size2x, RectangleF rect2x, Color fill, Color? glow, int glowPx, Color? shadow, StringAlignment align = StringAlignment.Center)
    {
        g.SmoothingMode = SmoothingMode.HighQuality;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        using (var ff = new FontFamily(fontName))
        {
            var sf = new StringFormat { Alignment = align, LineAlignment = StringAlignment.Center };
            float cur = size2x;
            using (var tmp = new Font(ff, cur, style, GraphicsUnit.Pixel))
            {
                while (g.MeasureString(text, tmp).Width > rect2x.Width * 0.94f && cur > 16f)
                {
                    cur -= 2f;
                    using (var t2 = new Font(ff, cur, style, GraphicsUnit.Pixel))
                        if (g.MeasureString(text, t2).Width <= rect2x.Width * 0.94f) break;
                }
            }
            using (var path = new GraphicsPath())
            {
                if (fontName == "Georgia" && System.Text.RegularExpressions.Regex.IsMatch(text, "[0-9]")) AddLiningDigits(g, path, text, ff, style, cur, rect2x);
                else path.AddString(text, ff, (int)style, cur, rect2x, sf);
                if (glow.HasValue && glowPx > 0)
                {
                    for (int r = glowPx; r >= 2; r -= 2)
                    {
                        int a = Math.Min(150, 18 + (glowPx - r) * 12);
                        using (var pen = new Pen(Color.FromArgb(a, glow.Value), r) { LineJoin = LineJoin.Round })
                            g.DrawPath(pen, path);
                    }
                }
                if (shadow.HasValue)
                {
                    using (var sp = (GraphicsPath)path.Clone())
                    {
                        var m = new Matrix(); m.Translate(3f, 3f); sp.Transform(m);
                        using (var br = new SolidBrush(shadow.Value)) g.FillPath(br, sp);
                    }
                }
                using (var br = new SolidBrush(fill)) g.FillPath(br, path);
            }
        }
    }

    // Georgia has old-style figures (a short 1); digits are set in Cambria (lining) on the same baseline.
    static void AddLiningDigits(Graphics g, GraphicsPath path, string text, FontFamily ff, FontStyle style, float size, RectangleF rect)
    {
        var tf = (StringFormat)StringFormat.GenericTypographic.Clone();
        tf.FormatFlags |= StringFormatFlags.MeasureTrailingSpaces;
        using (var df = new FontFamily("Cambria"))
        {
            Func<FontFamily, float> asc = f => size * f.GetCellAscent(FontStyle.Regular) / f.GetEmHeight(FontStyle.Regular);
            float lineH = size * ff.GetLineSpacing(FontStyle.Regular) / ff.GetEmHeight(FontStyle.Regular);
            float baseline = rect.Y + (rect.Height - lineH) / 2 + asc(ff);
            float x = rect.X + size / 6f;
            int i = 0;
            while (i < text.Length)
            {
                bool dig = char.IsDigit(text[i]);
                int j = i; while (j < text.Length && char.IsDigit(text[j]) == dig) j++;
                string run = text.Substring(i, j - i);
                var fam = dig ? df : ff;
                path.AddString(run, fam, (int)style, size, new PointF(x, baseline - asc(fam)), tf);
                using (var font = new Font(fam, size, style, GraphicsUnit.Pixel))
                    x += g.MeasureString(run, font, new PointF(0, 0), tf).Width;
                i = j;
            }
        }
    }

    static void Make4LineSubtitle(string srcName, string dstName)
    {
        using (var src = new Bitmap(Path.Combine(ExtDir, srcName)))
        using (var hi = new Bitmap(src.Width * 2, src.Height * 2, PixelFormat.Format32bppArgb))
        using (var bmp = new Bitmap(src.Width, src.Height, PixelFormat.Format32bppArgb))
        {
            string[] lines = {
                "“Sana söylemediğim bir sırrım var… Ben bir Büyücüyüm.”",
                "Üvey babasının ölümünden üç yıl sonra,",
                "kasabada tuhaf olaylar yaşanmaya başlar,",
                "ve kendini “Efendi” denen Büyücüler arasındaki bir savaşın içinde bulur."
            };
            using (var gh = Graphics.FromImage(hi))
            {
                gh.Clear(Color.Transparent);
                float lh = hi.Height / 4.0f;
                for (int i = 0; i < 4; i++)
                {
                    var r = new RectangleF(0, i * lh, hi.Width, lh);
                    DrawVectorText2x(gh, lines[i], "Georgia", FontStyle.Regular, 38f, r, Color.FromArgb(245, 242, 248, 255), Color.FromArgb(140, 180, 225), 10, Color.FromArgb(180, 8, 16, 35));
                }
            }
            using (var gd = Graphics.FromImage(bmp))
            {
                gd.InterpolationMode = InterpolationMode.HighQualityBicubic;
                gd.DrawImage(hi, 0, 0, bmp.Width, bmp.Height);
            }
            bmp.Save(Path.Combine(OutDir, dstName), ImageFormat.Png);
        }
    }

    static void Make3LineSubtitle(string srcPath, string dstPath, Color fillCol, Color glowCol)
    {
        using (var src = new Bitmap(srcPath))
        using (var hi = new Bitmap(src.Width * 2, src.Height * 2, PixelFormat.Format32bppArgb))
        using (var bmp = new Bitmap(src.Width, src.Height, PixelFormat.Format32bppArgb))
        {
            string[] lines = {
                "“Sana söylemediğim bir sırrım var… Ben bir Büyücüyüm.”",
                "Üvey babasının ölümünden üç yıl sonra kasabada tuhaf olaylar yaşanmaya başlar,",
                "ve kendini “Efendi” denen Büyücüler arasındaki bir savaşın içinde bulur."
            };
            using (var gh = Graphics.FromImage(hi))
            {
                gh.Clear(Color.Transparent);
                float lh = hi.Height / 3.0f;
                for (int i = 0; i < 3; i++)
                {
                    var r = new RectangleF(0, i * lh, hi.Width, lh);
                    DrawVectorText2x(gh, lines[i], "Georgia", FontStyle.Regular, 42f, r, fillCol, glowCol, 8, Color.FromArgb(170, 10, 18, 35));
                }
            }
            using (var gd = Graphics.FromImage(bmp))
            {
                gd.InterpolationMode = InterpolationMode.HighQualityBicubic;
                gd.DrawImage(hi, 0, 0, bmp.Width, bmp.Height);
            }
            bmp.Save(dstPath, ImageFormat.Png);
        }
    }

    static Color SampleDominantColor(Bitmap bmp)
    {
        long sr = 0, sg = 0, sb = 0, cnt = 0;
        for (int y = 0; y < bmp.Height; y += 2)
            for (int x = 0; x < bmp.Width; x += 2)
            {
                Color c = bmp.GetPixel(x, y);
                if (c.A > 140) { sr += c.R; sg += c.G; sb += c.B; cnt++; }
            }
        if (cnt == 0) return Color.FromArgb(240, 235, 240, 250);
        return Color.FromArgb(245, (int)(sr / cnt), (int)(sg / cnt), (int)(sb / cnt));
    }

    static void MakeClickAnim(string srcPath, string dstPath, string label)
    {
        using (var src = new Bitmap(srcPath))
        using (var hi = new Bitmap(src.Width * 2, src.Height * 2, PixelFormat.Format32bppArgb))
        using (var bmp = new Bitmap(src.Width, src.Height, PixelFormat.Format32bppArgb))
        {
            Color col = SampleDominantColor(src);
            string font = srcPath.Contains("_last") ? "Times New Roman" : "Segoe UI Light";
            using (var gh = Graphics.FromImage(hi))
            {
                gh.Clear(Color.Transparent);
                DrawVectorText2x(gh, label, font, FontStyle.Regular, hi.Height * 0.72f, new RectangleF(0, 0, hi.Width, hi.Height), col, col, 10, null);
            }
            using (var gd = Graphics.FromImage(bmp))
            {
                gd.InterpolationMode = InterpolationMode.HighQualityBicubic;
                gd.DrawImage(hi, 0, 0, bmp.Width, bmp.Height);
            }
            bmp.Save(dstPath, ImageFormat.Png);
        }
    }

    static void MakeCautionScreen(string origCautionPath, string cleanBgPath, string dstPath, bool isH)
    {
        using (var orig = new Bitmap(origCautionPath))
        using (var bg = File.Exists(cleanBgPath) ? new Bitmap(cleanBgPath) : new Bitmap(origCautionPath))
        using (var bmp = new Bitmap(orig.Width, orig.Height, PixelFormat.Format32bppArgb))
        {
            using (var g = Graphics.FromImage(bmp))
            {
                g.DrawImage(bg, 0, 0, bmp.Width, bmp.Height);
                // Copy the warning triangle (top-left) and both horizontal lines from the original caution image
                g.DrawImage(orig, new Rectangle(0, 180, 185, 170), new Rectangle(0, 180, 185, 170), GraphicsUnit.Pixel);
                g.DrawImage(orig, new Rectangle(0, 330, bmp.Width, 24), new Rectangle(0, 330, bmp.Width, 24), GraphicsUnit.Pixel);
                g.DrawImage(orig, new Rectangle(0, 1085, bmp.Width, 55), new Rectangle(0, 1085, bmp.Width, 55), GraphicsUnit.Pixel);

                // Detect dark vs light background to choose matching glow/shadow
                Color sampleBg = bg.GetPixel(960, 720);
                bool dark = (sampleBg.R + sampleBg.G + sampleBg.B) < 380;
                Color textCol = Color.White;
                Color glowCol = dark ? Color.FromArgb(110, 190, 255) : Color.FromArgb(90, 130, 145);
                Color shadCol = dark ? Color.FromArgb(180, 10, 25, 55) : Color.FromArgb(165, 55, 85, 95);
                if (origCautionPath.Contains("ta_caution_hf")) { glowCol = Color.FromArgb(255, 120, 180); shadCol = Color.FromArgb(180, 60, 10, 35); }
                if (origCautionPath.Contains("ta_caution_ubw")) { glowCol = Color.FromArgb(255, 170, 90); shadCol = Color.FromArgb(180, 60, 25, 10); }

                // Draw "U  Y  A  R  I" header at 2x
                using (var hi = new Bitmap(900 * 2, 110 * 2, PixelFormat.Format32bppArgb))
                using (var gh = Graphics.FromImage(hi))
                {
                    gh.Clear(Color.Transparent);
                    DrawVectorText2x(gh, "U   Y   A   R   I", "Segoe UI", FontStyle.Regular, 104f, new RectangleF(0, 0, hi.Width, hi.Height), textCol, glowCol, 12, shadCol, StringAlignment.Near);
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.DrawImage(hi, new Rectangle(215, 224, 900, 110), new Rectangle(0, 0, hi.Width, hi.Height), GraphicsUnit.Pixel);
                }

                // Draw body text at 2x
                var lines = new List<string> {
                    "Bu bir kurgu eseridir.",
                    "Bu hikayedeki tüm olaylar ve ortamlar kurgusaldır;",
                    "gerçek kişi ya da kurumlarla hiçbir ilgisi yoktur."
                };
                if (isH) lines.Add("Bu oyunda yer alan tüm karakterler 18 yaşından büyüktür.");

                int bodyW = 1440, bodyH = 440;
                using (var hi = new Bitmap(bodyW * 2, bodyH * 2, PixelFormat.Format32bppArgb))
                using (var gh = Graphics.FromImage(hi))
                {
                    gh.Clear(Color.Transparent);
                    for (int i = 0; i < lines.Count; i++)
                    {
                        var r = new RectangleF(0, i * 172, bodyW * 2, 150);
                        DrawVectorText2x(gh, lines[i], "Georgia", FontStyle.Regular, 104f, r, textCol, glowCol, 12, shadCol, StringAlignment.Near);
                    }
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.DrawImage(hi, new Rectangle(255, 520, bodyW, bodyH), new Rectangle(0, 0, bodyW * 2, bodyH * 2), GraphicsUnit.Pixel);
                }
            }
            bmp.Save(dstPath, ImageFormat.Png);
        }
    }

    static void EraseBandVertical(Bitmap bmp, int x0, int y0, int w, int h)
    {
        for (int x = x0; x < x0 + w; x++)
        {
            Color cT = bmp.GetPixel(x, Math.Max(0, y0 - 2));
            Color cB = bmp.GetPixel(x, Math.Min(bmp.Height - 1, y0 + h + 2));
            for (int y = y0; y < y0 + h; y++)
            {
                double t = (double)(y - y0) / Math.Max(1, h - 1);
                int r = (int)(cT.R + (cB.R - cT.R) * t);
                int g = (int)(cT.G + (cB.G - cT.G) * t);
                int b = (int)(cT.B + (cB.B - cT.B) * t);
                bmp.SetPixel(x, y, Color.FromArgb(255, r, g, b));
            }
        }
    }

    static void MakeUbwComposite(string srcPath, string dstPath, int count)
    {
        // Exact Y centers of the 8 English lines in 102無限の剣製・呪文bg_a (first 3) and bg_b (all 8)
        var lines = new[] {
            Tuple.Create("Kılıcımın kemiğiyim ben.", 34, 880, 440, true),
            Tuple.Create("Çeliktir bedenim, ateştir kanım.", 152, 620, 680, false),
            Tuple.Create("Binlerce kılıç yarattım.", 272, 620, 680, false),
            Tuple.Create("Ölümü tanımadım.", 392, 620, 680, false),
            Tuple.Create("Yaşamı da bilmedim.", 512, 620, 680, false),
            Tuple.Create("Nice silah yaratmak için acılara katlandım.", 632, 560, 800, false),
            Tuple.Create("Ama bu eller hiçbir şeyi tutamayacak.", 752, 560, 800, false),
            Tuple.Create("Öyleyse, dua ediyorum: Sonsuz Kılıç Zanaatkarlığı.", 872, 560, 800, false)
        };
        using (var src = new Bitmap(srcPath))
        using (var bmp = new Bitmap(src.Width, src.Height, PixelFormat.Format32bppArgb))
        {
            using (var g = Graphics.FromImage(bmp)) g.DrawImage(src, 0, 0, src.Width, src.Height);
            for (int i = 0; i < count; i++)
            {
                var item = lines[i];
                int yTop = item.Item2;
                EraseBandVertical(bmp, item.Item3, yTop, item.Item4, 42);
                int rw = 1400, rh = 52;
                int rx = item.Item5 ? 896 : (bmp.Width - rw) / 2;
                using (var hi = new Bitmap(rw * 2, rh * 2, PixelFormat.Format32bppArgb))
                using (var gh = Graphics.FromImage(hi))
                using (var gd = Graphics.FromImage(bmp))
                using (var ff = new FontFamily("Georgia"))
                {
                    gh.Clear(Color.Transparent);
                    gh.SmoothingMode = SmoothingMode.HighQuality;
                    gh.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    var sf = new StringFormat { Alignment = item.Item5 ? StringAlignment.Near : StringAlignment.Center, LineAlignment = StringAlignment.Center };
                    using (var path = new GraphicsPath())
                    {
                        path.AddString(item.Item1, ff, (int)FontStyle.Italic, 62f, new RectangleF(0, 0, rw * 2, rh * 2), sf);
                        using (var br = new SolidBrush(Color.FromArgb(240, 58, 38, 22))) gh.FillPath(br, path);
                    }
                    gd.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    gd.DrawImage(hi, new Rectangle(rx, yTop - 5, rw, rh), new Rectangle(0, 0, rw * 2, rh * 2), GraphicsUnit.Pixel);
                }
            }
            bmp.Save(dstPath, ImageFormat.Png);
        }
    }
}
