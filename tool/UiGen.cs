using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;

class UiGen
{
    static string InDir = @"ilerleme\tmp\ui_png";
    static string OutDir = @"ilerleme\tmp\ui_out_1920";

    static void Main(string[] args)
    {
        Directory.CreateDirectory(OutDir);
        if (args.Length > 0 && args[0] == "ek")
        {
            // Temel paket (patch_hd*) düğmeleri — kaynaklar ilerleme\tmp\ui_png içine hd_tum'dan png olarak çıkarılır
            MakeOvalStripHD("conf_back.png", "conf_back.png", 4, "Geri", "Georgia", FontStyle.Regular, 30f, "rmenu");
            MakeOvalStripHD("qs_delete.png", "qs_delete.png", 4, "Sil", "Georgia", FontStyle.Bold, 24f, "yesno");
            MakeOvalStripHD("hx_jump.png", "hx_jump.png", 4, "Git", "Georgia", FontStyle.Bold, 24f, "load");
            MakeOvalStripHD("conf_bgm_classic_button.png", "conf_bgm_classic_button.png", 6, "Klasik", "Segoe UI", FontStyle.Italic | FontStyle.Bold, 22f, "teal");
            MakeOvalStripHD("conf_bgm_original_button.png", "conf_bgm_original_button.png", 6, "Orijinal", "Segoe UI", FontStyle.Italic | FontStyle.Bold, 22f, "teal");
            MakeOvalStripHD("music_bgm_classic_button.png", "music_bgm_classic_button.png", 6, "Klasik", "Segoe UI", FontStyle.Italic | FontStyle.Bold, 22f, "teal");
            MakeOvalStripHD("music_bgm_original_button.png", "music_bgm_original_button.png", 6, "Orijinal", "Segoe UI", FontStyle.Italic | FontStyle.Bold, 22f, "teal");
            MakeSimpleTitle("weapon_title.png", "weapon_title.png", "Silah Menüsü", 34f);
            Console.WriteLine("UiGen ek OK");
            return;
        }

        // 1) Right-click menu buttons (6 states, 2142x74 -> 357x74 each) — 2x supersampled vector HD
        var rmenu = new Dictionary<string, string> {
            { "m_save", "Kaydet" },
            { "m_load", "Yükle" },
            { "m_autoread", "Otomatik Oku" },
            { "m_gotonext", "Sonrakine Geç" },
            { "m_returntop", "Ana Menü" },
            { "m_history", "Geçmiş" },
            { "m_graphic", "Görsel" },
            { "m_config", "Ayarlar" },
            { "m_commune", "İlişkiler" },
            { "m_status", "Durum" },
            { "m_arms", "Silahlar" },
            { "m_exitgame", "Oyundan Çık" },
            { "m_exitmenu", "Menüden Çık" }
        };
        foreach (var kv in rmenu)
            MakeOvalStripHD("m_save.png", kv.Key + ".png", 6, kv.Value, "Georgia", FontStyle.Regular, 31f, "rmenu");

        // 2) Yes/No dialog OK / CANCEL buttons (5 states, 1175x96 -> 235x96 each)
        MakeOvalStripHD("汎用ok.png", "汎用ok.png", 5, "Tamam", "Georgia", FontStyle.Bold, 34f, "yesno");
        MakeOvalStripHD("汎用cancel.png", "汎用cancel.png", 5, "İptal", "Georgia", FontStyle.Bold, 34f, "yesno");

        // 3) Font dialog OK / Cancel buttons (4 states, 804x72 -> 201x72 each)
        MakeOvalStripHD("fnt_okbtn.png", "fnt_okbtn.png", 4, "Tamam", "Segoe UI", FontStyle.Italic, 28f, "teal");
        MakeOvalStripHD("fnt_cancelbtn.png", "fnt_cancelbtn.png", 4, "İptal", "Segoe UI", FontStyle.Italic, 28f, "teal");

        // 4) Config oval buttons
        MakeOvalStripHD("conf_ok.png", "conf_ok.png", 4, "Tamam", "Georgia", FontStyle.Regular, 30f, "rmenu");
        MakeOvalStripHD("conf_default.png", "conf_default.png", 4, "Varsayılan", "Georgia", FontStyle.Regular, 28f, "rmenu");
        MakeOvalStripHD("conf_cancel.png", "conf_cancel.png", 4, "İptal", "Georgia", FontStyle.Regular, 30f, "rmenu");
        MakeOvalStripHD("conf_on.png", "conf_on.png", 6, "AÇIK", "Segoe UI", FontStyle.Italic | FontStyle.Bold, 23f, "teal");
        MakeOvalStripHD("conf_off.png", "conf_off.png", 6, "KAPALI", "Segoe UI", FontStyle.Italic | FontStyle.Bold, 21f, "teal");
        MakeOvalStripHD("conf_chgvoice.png", "conf_chgvoice.png", 4, "Sesler", "Segoe UI", FontStyle.Italic, 23f, "teal");
        MakeOvalStripHD("conf_変更.png", "conf_変更.png", 4, "Değiştir", "Segoe UI", FontStyle.Italic, 27f, "teal");

        // 5) Config mouse A & B strips (6 states)
        MakeMouseA("conf_mousea.png", "conf_mousea.png", "1. Tık: Menü");
        MakeMouseB("conf_mouseb.png", "conf_mouseb.png", "1. Tık: Metni Gizle", "2. Tık: Menü");

        // 6) Load / Save oval buttons (5 states)
        MakeOvalStripHD("load_back.png", "load_back.png", 5, "Geri", "Georgia", FontStyle.Regular, 30f, "rmenu");
        MakeOvalStripHD("save_back.png", "save_back.png", 5, "Geri", "Georgia", FontStyle.Regular, 30f, "rmenu");
        MakeOvalStripHD("load_load.png", "load_load.png", 5, "Yükle", "Georgia", FontStyle.Bold, 24f, "load");
        MakeOvalStripHD("load_delete.png", "load_delete.png", 5, "Sil", "Georgia", FontStyle.Bold, 24f, "load");
        MakeOvalStripHD("load_cancel.png", "load_cancel.png", 5, "İptal", "Georgia", FontStyle.Bold, 24f, "load");
        MakeOvalStripHD("save_save.png", "save_save.png", 5, "Kaydet", "Georgia", FontStyle.Bold, 24f, "save");
        MakeOvalStripHD("save_delete.png", "save_delete.png", 5, "Sil", "Georgia", FontStyle.Bold, 24f, "save");
        MakeOvalStripHD("save_cancel.png", "save_cancel.png", 5, "İptal", "Georgia", FontStyle.Bold, 24f, "save");

        // 7) Load / Save comment frames (1608x271)
        MakeCommentFrame("load_コメント枠.png", "load_コメント枠.png");
        MakeCommentFrame("save_コメント枠.png", "save_コメント枠.png");

        // 8) Config Menu main panel (1459x1236)
        MakeConfigWindow("conf_ウィンドウ.png", "conf_ウィンドウ.png");

        // 9) Title banners
        MakeTitleBanner("conf_title.png", "conf_title.png", "Ayarlar Menüsü", Color.FromArgb(140, 240, 215), Color.FromArgb(245, 255, 252));
        MakeTitleBanner("load_title.png", "load_title.png", "Yükleme Menüsü", Color.FromArgb(230, 140, 165), Color.FromArgb(255, 245, 248));
        MakeTitleBanner("save_title.png", "save_title.png", "Kayıt Menüsü", Color.FromArgb(140, 175, 235), Color.FromArgb(245, 250, 255));
        MakeSimpleTitle("gallery_title.png", "gallery_title.png", "Galeri Menüsü", 34f);
        MakeSimpleTitle("edlist_title.png", "edlist_title.png", "Son Listesi", 25f);

        // 10) Title screen subtitle ("I have a secret...") in all 4 route color variants
        MakeTitleSubtitle("ta_logo4.png", "ta_logo4.png", Color.FromArgb(230, 240, 255), Color.FromArgb(150, 185, 225));
        MakeTitleSubtitle("ta_logo4_fate.png", "ta_logo4_fate.png", Color.FromArgb(230, 240, 255), Color.FromArgb(150, 185, 225));
        MakeTitleSubtitle("ta_logo4_ubw.png", "ta_logo4_ubw.png", Color.FromArgb(255, 252, 230), Color.FromArgb(245, 225, 140));
        MakeTitleSubtitle("ta_logo4_hf.png", "ta_logo4_hf.png", Color.FromArgb(255, 240, 246), Color.FromArgb(240, 170, 200));

        // 11) Unlimited Blade Works 8-line chant images
        var ubw = new[] {
            Tuple.Create("a", "Kılıcımın kemiğiyim ben.", true),
            Tuple.Create("b", "Çeliktir bedenim, ateştir kanım.", false),
            Tuple.Create("c", "Binlerce kılıç yarattım.", false),
            Tuple.Create("d", "Ölümü tanımadım.", false),
            Tuple.Create("e", "Yaşamı da bilmedim.", false),
            Tuple.Create("f", "Nice silah yaratmak için acılara katlandım.", false),
            Tuple.Create("g", "Ama bu eller hiçbir şeyi tutamayacak.", false),
            Tuple.Create("h", "Öyleyse, dua ediyorum: Sonsuz Kılıç Zanaatkarlığı.", false)
        };
        foreach (var item in ubw)
        {
            string fname = "102無限の剣製・呪文" + item.Item1 + ".png";
            MakeUbwLine(fname, fname, item.Item2, item.Item3);
        }

        Console.WriteLine("UiGen HD OK: generated all crisp 1920p Turkish UI PNGs.");
    }

    // Samples clean edge/mid/inner color from the original oval (avoiding center text) and paints a seamless 2x supersampled glossy oval
    static Bitmap RenderCleanOval2x(Bitmap src, int x0, int y0, int sw, int sh)
    {
        // Sample average color at outer ring (r=0.92), mid ring (r=0.72), inner-clean (r=0.58 from left/right clean tips)
        Color cOuter = SampleOvalRing(src, x0, y0, sw, sh, 0.86, 0.96);
        Color cMid   = SampleOvalRing(src, x0, y0, sw, sh, 0.62, 0.80);
        // Estimate center color by extrapolating smoothly from outer -> mid
        int cr = Clamp(cMid.R + (int)((cMid.R - cOuter.R) * 0.45));
        int cg = Clamp(cMid.G + (int)((cMid.G - cOuter.G) * 0.45));
        int cb = Clamp(cMid.B + (int)((cMid.B - cOuter.B) * 0.45));
        Color cCenter = Color.FromArgb(255, cr, cg, cb);

        int W = sw * 2, H = sh * 2;
        var hi = new Bitmap(W, H, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(hi))
        {
            g.SmoothingMode = SmoothingMode.HighQuality;
            g.Clear(Color.Transparent);
            using (var gp = new GraphicsPath())
            {
                gp.AddEllipse(2, 2, W - 4, H - 4);
                using (var pgb = new PathGradientBrush(gp))
                {
                    pgb.CenterPoint = new PointF(W * 0.5f, H * 0.44f);
                    pgb.CenterColor = cCenter;
                    pgb.SurroundColors = new[] { Color.FromArgb(235, cOuter.R, cOuter.G, cOuter.B) };
                    var blend = new ColorBlend(3);
                    blend.Colors = new[] { Color.FromArgb(230, cOuter.R, cOuter.G, cOuter.B), Color.FromArgb(248, cMid.R, cMid.G, cMid.B), cCenter };
                    blend.Positions = new[] { 0.0f, 0.45f, 1.0f };
                    pgb.InterpolationColors = blend;
                    g.FillEllipse(pgb, 2, 2, W - 4, H - 4);
                }
                // Subtle glass highlight along top inner rim
                using (var rim = new Pen(Color.FromArgb(65, 255, 255, 255), 2.5f))
                    g.DrawEllipse(rim, 3, 3, W - 6, H - 6);
            }
        }
        return hi;
    }

    static int Clamp(int v) { return Math.Max(0, Math.Min(255, v)); }

    static Color SampleOvalRing(Bitmap bmp, int x0, int y0, int w, int h, double rMin, double rMax)
    {
        double cx = x0 + w * 0.5, cy = y0 + h * 0.5, rx = w * 0.5, ry = h * 0.5;
        long sr = 0, sg = 0, sb = 0, cnt = 0;
        for (int y = y0; y < y0 + h; y++)
        {
            for (int x = x0; x < x0 + w; x++)
            {
                double dx = (x - cx) / rx, dy = (y - cy) / ry;
                double r = Math.Sqrt(dx * dx + dy * dy);
                if (r < rMin || r > rMax) continue;
                // Prefer left/right clean tips away from center text
                if (Math.Abs(dx) < 0.65 && Math.Abs(dy) < 0.60) continue;
                Color c = bmp.GetPixel(x, y);
                if (c.A < 140) continue;
                sr += c.R; sg += c.G; sb += c.B; cnt++;
            }
        }
        if (cnt == 0) return Color.FromArgb(255, 110, 150, 155);
        return Color.FromArgb(255, (int)(sr / cnt), (int)(sg / cnt), (int)(sb / cnt));
    }

    // Draws crisp vector text via GraphicsPath on a 2x supersampled canvas
    static void DrawVectorText2x(Graphics g, string text, string fontName, FontStyle style, float size2x, RectangleF rect2x, Color fill, Color? glow, int glowPx, Color? shadow)
    {
        g.SmoothingMode = SmoothingMode.HighQuality;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        var ff = new FontFamily(fontName);
        var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        float cur = size2x;
        // Fit width
        using (var tmp = new Font(ff, cur, style, GraphicsUnit.Pixel))
        {
            while (g.MeasureString(text, tmp).Width > rect2x.Width * 0.84f && cur > 20f)
            {
                cur -= 2f;
                using (var t2 = new Font(ff, cur, style, GraphicsUnit.Pixel))
                    if (g.MeasureString(text, t2).Width <= rect2x.Width * 0.84f) break;
            }
        }
        using (var path = new GraphicsPath())
        {
            path.AddString(text, ff, (int)style, cur, rect2x, sf);
            if (glow.HasValue && glowPx > 0)
            {
                for (int r = glowPx; r >= 2; r -= 2)
                {
                    int a = Math.Min(160, 22 + (glowPx - r) * 14);
                    using (var pen = new Pen(Color.FromArgb(a, glow.Value), r) { LineJoin = LineJoin.Round })
                        g.DrawPath(pen, path);
                }
            }
            if (shadow.HasValue)
            {
                using (var sp = (GraphicsPath)path.Clone())
                {
                    var m = new Matrix(); m.Translate(2.5f, 2.5f); sp.Transform(m);
                    using (var br = new SolidBrush(shadow.Value)) g.FillPath(br, sp);
                }
            }
            using (var br = new SolidBrush(fill)) g.FillPath(br, path);
        }
        ff.Dispose();
    }

    static void MakeOvalStripHD(string srcName, string dstName, int states, string text, string fontName, FontStyle style, float size1x, string theme)
    {
        using (var src = new Bitmap(Path.Combine(InDir, srcName)))
        using (var dst = new Bitmap(src.Width, src.Height, PixelFormat.Format32bppArgb))
        {
            int sw = src.Width / states;
            int sh = src.Height;
            using (var gd = Graphics.FromImage(dst))
            {
                gd.Clear(Color.Transparent);
                gd.InterpolationMode = InterpolationMode.HighQualityBicubic;
                gd.SmoothingMode = SmoothingMode.HighQuality;
                gd.PixelOffsetMode = PixelOffsetMode.HighQuality;

                for (int s = 0; s < states; s++)
                {
                    int x0 = s * sw;
                    using (var hi = RenderCleanOval2x(src, x0, 0, sw, sh))
                    using (var gh = Graphics.FromImage(hi))
                    {
                        var r2 = new RectangleF(0, 0, sw * 2, sh * 2);
                        if (theme == "yesno")
                        {
                            Color fill = (s == 2) ? Color.FromArgb(215, 130, 175, 170)
                                       : (s == 4) ? Color.FromArgb(245, 45, 45, 45)
                                       : Color.FromArgb(245, 42, 82, 82);
                            DrawVectorText2x(gh, text, fontName, style, size1x * 2, r2, fill, null, 0, null);
                        }
                        else if (theme == "load" || theme == "save")
                        {
                            Color fill = (theme == "load")
                                ? ((s == 2) ? Color.FromArgb(220, 165, 110, 125) : (s == 4) ? Color.FromArgb(240, 45, 45, 45) : Color.FromArgb(245, 70, 25, 40))
                                : ((s == 2) ? Color.FromArgb(220, 100, 120, 165) : (s == 4) ? Color.FromArgb(240, 45, 45, 45) : Color.FromArgb(245, 30, 45, 85));
                            DrawVectorText2x(gh, text, fontName, style, size1x * 2, r2, fill, null, 0, null);
                        }
                        else if (theme == "teal")
                        {
                            bool bright = (s == 1 || s == 2 || (states == 6 && (s == 3 || s == 4)));
                            Color fill = bright ? Color.White : Color.FromArgb(225, 225, 236, 238);
                            Color? glow = (s == 2) ? (Color?)Color.FromArgb(200, 255, 255) : (bright ? (Color?)Color.FromArgb(140, 235, 235) : null);
                            DrawVectorText2x(gh, text, fontName, style, size1x * 2, r2, fill, glow, s == 2 ? 12 : 6, null);
                        }
                        else // rmenu
                        {
                            bool bright = (s == 1 || s == 2 || s == 4);
                            Color fill = (s == states - 1) ? Color.FromArgb(215, 220, 224, 226) : Color.White;
                            Color? glow = (s == 2) ? (Color?)Color.FromArgb(210, 255, 255) : (bright ? (Color?)Color.FromArgb(145, 235, 235) : null);
                            Color? shad = bright ? null : (Color?)Color.FromArgb(150, 12, 32, 38);
                            DrawVectorText2x(gh, text, fontName, style, size1x * 2, r2, fill, glow, s == 2 ? 12 : 6, shad);
                        }
                        gd.DrawImage(hi, new Rectangle(x0, 0, sw, sh), new Rectangle(0, 0, sw * 2, sh * 2), GraphicsUnit.Pixel);
                    }
                }
            }
            dst.Save(Path.Combine(OutDir, dstName), ImageFormat.Png);
        }
    }

    static void EraseRectVertical(Bitmap bmp, int x0, int y0, int w, int h)
    {
        for (int y = y0; y < y0 + h; y++)
        {
            Color cL = bmp.GetPixel(Math.Max(0, x0 - 2), y);
            Color cR = bmp.GetPixel(Math.Min(bmp.Width - 1, x0 + w + 2), y);
            for (int x = x0; x < x0 + w; x++)
            {
                double t = (double)(x - x0) / Math.Max(1, w - 1);
                int a = (int)(cL.A + (cR.A - cL.A) * t);
                int r = (int)(cL.R + (cR.R - cL.R) * t);
                int g = (int)(cL.G + (cR.G - cL.G) * t);
                int b = (int)(cL.B + (cR.B - cL.B) * t);
                bmp.SetPixel(x, y, Color.FromArgb(a, r, g, b));
            }
        }
    }

    static void MakeMouseA(string srcName, string dstName, string label)
    {
        using (var src = new Bitmap(Path.Combine(InDir, srcName)))
        using (var bmp = new Bitmap(src.Width, src.Height, PixelFormat.Format32bppArgb))
        {
            using (var g = Graphics.FromImage(bmp)) g.DrawImage(src, 0, 0, src.Width, src.Height);
            int sw = bmp.Width / 6;
            for (int s = 0; s < 6; s++)
            {
                int bx = s * sw + 206, bw = 304;
                EraseRectVertical(bmp, bx, 6, bw, bmp.Height - 12);
                using (var hi = new Bitmap(bw * 2, bmp.Height * 2, PixelFormat.Format32bppArgb))
                using (var gh = Graphics.FromImage(hi))
                using (var gd = Graphics.FromImage(bmp))
                {
                    bool bright = (s == 1 || s == 2 || s == 3 || s == 4);
                    Color fill = bright ? Color.White : Color.FromArgb(230, 225, 236, 238);
                    Color? glow = (s == 2) ? (Color?)Color.FromArgb(200, 255, 255) : (bright ? (Color?)Color.FromArgb(140, 230, 230) : null);
                    DrawVectorText2x(gh, label, "Segoe UI", FontStyle.Italic, 48f, new RectangleF(0, 0, bw * 2, bmp.Height * 2), fill, glow, s == 2 ? 10 : 6, null);
                    gd.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    gd.DrawImage(hi, new Rectangle(bx, 0, bw, bmp.Height), new Rectangle(0, 0, bw * 2, bmp.Height * 2), GraphicsUnit.Pixel);
                }
            }
            bmp.Save(Path.Combine(OutDir, dstName), ImageFormat.Png);
        }
    }

    static void MakeMouseB(string srcName, string dstName, string label1, string label2)
    {
        using (var src = new Bitmap(Path.Combine(InDir, srcName)))
        using (var bmp = new Bitmap(src.Width, src.Height, PixelFormat.Format32bppArgb))
        {
            using (var g = Graphics.FromImage(bmp)) g.DrawImage(src, 0, 0, src.Width, src.Height);
            int sw = bmp.Width / 6;
            for (int s = 0; s < 6; s++)
            {
                int bx = s * sw + 206, bw = 318;
                EraseRectVertical(bmp, bx, 6, bw, 46);
                EraseRectVertical(bmp, bx, 80, bw, 46);
                using (var hi = new Bitmap(bw * 2, bmp.Height * 2, PixelFormat.Format32bppArgb))
                using (var gh = Graphics.FromImage(hi))
                using (var gd = Graphics.FromImage(bmp))
                {
                    bool bright = (s == 1 || s == 2 || s == 3 || s == 4);
                    Color fill = bright ? Color.White : Color.FromArgb(230, 225, 236, 238);
                    Color? glow = (s == 2) ? (Color?)Color.FromArgb(200, 255, 255) : (bright ? (Color?)Color.FromArgb(140, 230, 230) : null);
                    DrawVectorText2x(gh, label1, "Segoe UI", FontStyle.Italic, 46f, new RectangleF(0, 4, bw * 2, 108), fill, glow, s == 2 ? 10 : 6, null);
                    DrawVectorText2x(gh, label2, "Segoe UI", FontStyle.Italic, 46f, new RectangleF(0, 152, bw * 2, 108), fill, glow, s == 2 ? 10 : 6, null);
                    gd.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    gd.DrawImage(hi, new Rectangle(bx, 0, bw, bmp.Height), new Rectangle(0, 0, bw * 2, bmp.Height * 2), GraphicsUnit.Pixel);
                }
            }
            bmp.Save(Path.Combine(OutDir, dstName), ImageFormat.Png);
        }
    }

    static void MakeCommentFrame(string srcName, string dstName)
    {
        using (var src = new Bitmap(Path.Combine(InDir, srcName)))
        using (var bmp = new Bitmap(src.Width, src.Height, PixelFormat.Format32bppArgb))
        {
            using (var g = Graphics.FromImage(bmp))
            {
                g.DrawImage(src, 0, 0, src.Width, src.Height);
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                string[] labels = { "Başlık", "Kayıt Zamanı", "Not", "Salt Okunur" };
                int[] ys = { 16, 78, 140, 202 };
                for (int i = 0; i < 4; i++)
                {
                    using (var hi = RenderCleanOval2x(src, 26, ys[i], 246, 54))
                    using (var gh = Graphics.FromImage(hi))
                    {
                        DrawVectorText2x(gh, labels[i], "Segoe UI", FontStyle.Regular, 56f, new RectangleF(0, 0, 246 * 2, 54 * 2), Color.White, null, 0, Color.FromArgb(160, 50, 35, 45));
                        g.DrawImage(hi, new Rectangle(26, ys[i], 246, 54), new Rectangle(0, 0, 246 * 2, 54 * 2), GraphicsUnit.Pixel);
                    }
                }
            }
            bmp.Save(Path.Combine(OutDir, dstName), ImageFormat.Png);
        }
    }

    static void DrawPanelText(Graphics g, Color panelBg, int rx, int ry, int rw, int rh, string text, float size, StringAlignment align = StringAlignment.Near)
    {
        g.SmoothingMode = SmoothingMode.None;
        g.CompositingMode = CompositingMode.SourceCopy;
        using (var br = new SolidBrush(panelBg)) g.FillRectangle(br, rx, ry, rw, rh);
        g.CompositingMode = CompositingMode.SourceOver;
        g.SmoothingMode = SmoothingMode.HighQuality;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        var sf = new StringFormat { Alignment = align, LineAlignment = StringAlignment.Center };
        float cur = size;
        Font f = new Font("Segoe UI", cur, FontStyle.Italic, GraphicsUnit.Pixel);
        while (g.MeasureString(text, f).Width > rw - 4 && cur > 14f)
        {
            f.Dispose(); cur -= 1f;
            f = new Font("Segoe UI", cur, FontStyle.Italic, GraphicsUnit.Pixel);
        }
        using (var sh = new SolidBrush(Color.FromArgb(200, 25, 40, 45)))
            g.DrawString(text, f, sh, new RectangleF(rx + 2, ry + 2, rw, rh), sf);
        using (var wh = new SolidBrush(Color.White))
            g.DrawString(text, f, wh, new RectangleF(rx, ry, rw, rh), sf);
        f.Dispose();
    }

    static void MakeConfigWindow(string srcName, string dstName)
    {
        using (var src = new Bitmap(Path.Combine(InDir, srcName)))
        using (var bmp = new Bitmap(src.Width, src.Height, PixelFormat.Format32bppArgb))
        {
            using (var g = Graphics.FromImage(bmp))
            {
                g.DrawImage(src, 0, 0, src.Width, src.Height);
                Color panelBg = bmp.GetPixel(120, 45);
                DrawPanelText(g, panelBg, 190, 14, 340, 58, "Metin", 42f, StringAlignment.Center);
                DrawPanelText(g, panelBg, 22, 82, 362, 42, "Okunmamış metin gecikmesi", 26f);
                DrawPanelText(g, panelBg, 44, 130, 88, 38, "Hızlı", 24f, StringAlignment.Center);
                DrawPanelText(g, panelBg, 618, 130, 92, 38, "Yavaş", 24f, StringAlignment.Center);
                DrawPanelText(g, panelBg, 108, 180, 540, 40, "Sayfa metnini tek seferde göster", 24f);

                DrawPanelText(g, panelBg, 22, 232, 362, 42, "Okunmuş metin gecikmesi", 26f);
                DrawPanelText(g, panelBg, 44, 282, 88, 38, "Hızlı", 24f, StringAlignment.Center);
                DrawPanelText(g, panelBg, 618, 282, 92, 38, "Yavaş", 24f, StringAlignment.Center);
                DrawPanelText(g, panelBg, 108, 332, 540, 40, "Sayfa metnini tek seferde göster", 24f);

                DrawPanelText(g, panelBg, 22, 386, 464, 42, "Otomatik mod sayfa gecikmesi", 26f);
                DrawPanelText(g, panelBg, 44, 434, 88, 38, "Hızlı", 24f, StringAlignment.Center);
                DrawPanelText(g, panelBg, 618, 434, 92, 38, "Yavaş", 24f, StringAlignment.Center);

                DrawPanelText(g, panelBg, 920, 14, 340, 58, "Ses", 42f, StringAlignment.Center);
                DrawPanelText(g, panelBg, 756, 82, 420, 42, "Müzik ses düzeyi", 26f);
                DrawPanelText(g, panelBg, 756, 232, 420, 42, "Ses efekti düzeyi", 26f);
                DrawPanelText(g, panelBg, 756, 384, 420, 42, "Seslendirme düzeyi", 26f);

                DrawPanelText(g, panelBg, 180, 528, 360, 56, "Metin atlama", 40f, StringAlignment.Center);
                DrawPanelText(g, panelBg, 22, 604, 340, 42, "Görülen sahneleri atla", 26f);
                DrawPanelText(g, panelBg, 22, 690, 340, 42, "Sahne atlamayı onayla", 26f);
                DrawPanelText(g, panelBg, 22, 788, 340, 42, "Metin atlama tuşu", 26f);

                DrawPanelText(g, panelBg, 764, 556, 290, 42, "Anlık efektler", 26f);
                DrawPanelText(g, panelBg, 764, 636, 290, 36, "Karakter değişiminde", 24f);
                DrawPanelText(g, panelBg, 764, 672, 290, 46, "   metni gizle", 24f);
                DrawPanelText(g, panelBg, 764, 738, 290, 42, "Özel efektler", 26f);
                DrawPanelText(g, panelBg, 764, 818, 290, 36, "Font ve metin", 24f);
                DrawPanelText(g, panelBg, 764, 854, 290, 36, "   penceresi ayarları", 24f);

                DrawPanelText(g, panelBg, 320, 956, 420, 68, "Sağ tık ayarları", 40f, StringAlignment.Center);
                DrawPanelText(g, panelBg, 922, 970, 360, 44, "Seçenekte imleci taşı", 26f);
            }
            bmp.Save(Path.Combine(OutDir, dstName), ImageFormat.Png);
        }
    }

    static void MakeTitleBanner(string srcName, string dstName, string title, Color glowCol, Color textCol)
    {
        using (var src = new Bitmap(Path.Combine(InDir, srcName)))
        using (var bmp = new Bitmap(src.Width, src.Height, PixelFormat.Format32bppArgb))
        {
            using (var g = Graphics.FromImage(bmp))
            {
                g.DrawImage(src, 0, 0, src.Width, src.Height);
                g.SmoothingMode = SmoothingMode.None;
                g.CompositingMode = CompositingMode.SourceCopy;
                using (var tr = new SolidBrush(Color.Transparent))
                    g.FillRectangle(tr, 0, 0, 640, 92);
                g.CompositingMode = CompositingMode.SourceOver;
                g.SmoothingMode = SmoothingMode.HighQuality;
                using (var path = new GraphicsPath())
                using (var ff = new FontFamily("Georgia"))
                {
                    path.AddString(title, ff, (int)(FontStyle.Italic | FontStyle.Bold), 62f, new PointF(36, 12), StringFormat.GenericDefault);
                    for (int r = 14; r >= 2; r -= 2)
                    {
                        using (var pen = new Pen(Color.FromArgb(26, glowCol), r) { LineJoin = LineJoin.Round })
                            g.DrawPath(pen, path);
                    }
                    using (var br = new SolidBrush(textCol)) g.FillPath(br, path);
                }
            }
            bmp.Save(Path.Combine(OutDir, dstName), ImageFormat.Png);
        }
    }

    static void MakeSimpleTitle(string srcName, string dstName, string title, float size)
    {
        using (var src = new Bitmap(Path.Combine(InDir, srcName)))
        using (var hi = new Bitmap(src.Width * 2, src.Height * 2, PixelFormat.Format32bppArgb))
        using (var bmp = new Bitmap(src.Width, src.Height, PixelFormat.Format32bppArgb))
        {
            using (var gh = Graphics.FromImage(hi))
            {
                gh.Clear(Color.Transparent);
                DrawVectorText2x(gh, title, "Segoe UI", FontStyle.Regular, size * 2, new RectangleF(0, 0, hi.Width, hi.Height), Color.FromArgb(245, 240, 245, 255), null, 0, Color.FromArgb(140, 10, 20, 40));
            }
            using (var gd = Graphics.FromImage(bmp))
            {
                gd.InterpolationMode = InterpolationMode.HighQualityBicubic;
                gd.DrawImage(hi, 0, 0, bmp.Width, bmp.Height);
            }
            bmp.Save(Path.Combine(OutDir, dstName), ImageFormat.Png);
        }
    }

    static void MakeTitleSubtitle(string srcName, string dstName, Color fillCol, Color glowCol)
    {
        using (var src = new Bitmap(Path.Combine(InDir, srcName)))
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
                float lineH = hi.Height / 3.0f;
                for (int i = 0; i < 3; i++)
                {
                    var r = new RectangleF(0, i * lineH, hi.Width, lineH);
                    DrawVectorText2x(gh, lines[i], "Georgia", FontStyle.Regular, 42f, r, fillCol, glowCol, 8, Color.FromArgb(170, 10, 18, 35));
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

    static void MakeUbwLine(string srcName, string dstName, string trLine, bool leftAlignA)
    {
        using (var src = new Bitmap(Path.Combine(InDir, srcName)))
        using (var bmp = new Bitmap(src.Width, src.Height, PixelFormat.Format32bppArgb))
        {
            using (var g = Graphics.FromImage(bmp))
            {
                g.DrawImage(src, 0, 0, src.Width, src.Height);
                // Clear ONLY the English italic line band (y=508..555), keeping 100% of Japanese calligraphy untouched!
                g.SmoothingMode = SmoothingMode.None;
                g.CompositingMode = CompositingMode.SourceCopy;
                using (var tr = new SolidBrush(Color.Transparent))
                    g.FillRectangle(tr, 0, 508, bmp.Width, 47);
                g.CompositingMode = CompositingMode.SourceOver;

                // Draw Turkish UBW line at 2x supersampling in crisp dark-brown italic Georgia
                int rw = 1400, rh = 56;
                int rx = leftAlignA ? 848 : (bmp.Width - rw) / 2;
                int ry = 508;
                using (var hi = new Bitmap(rw * 2, rh * 2, PixelFormat.Format32bppArgb))
                using (var gh = Graphics.FromImage(hi))
                using (var ff = new FontFamily("Georgia"))
                {
                    gh.Clear(Color.Transparent);
                    gh.SmoothingMode = SmoothingMode.HighQuality;
                    gh.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    var sf = new StringFormat {
                        Alignment = leftAlignA ? StringAlignment.Near : StringAlignment.Center,
                        LineAlignment = StringAlignment.Center
                    };
                    using (var path = new GraphicsPath())
                    {
                        path.AddString(trLine, ff, (int)FontStyle.Italic, 62f, new RectangleF(0, 0, rw * 2, rh * 2), sf);
                        using (var br = new SolidBrush(Color.FromArgb(240, 58, 38, 22)))
                            gh.FillPath(br, path);
                    }
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.DrawImage(hi, new Rectangle(rx, ry, rw, rh), new Rectangle(0, 0, rw * 2, rh * 2), GraphicsUnit.Pixel);
                }
            }
            bmp.Save(Path.Combine(OutDir, dstName), ImageFormat.Png);
        }
    }
}
