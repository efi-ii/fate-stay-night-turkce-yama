// Kurulum.exe — Fate/stay night Réalta Nua Türkçe yama kurucusu.
// Derleme: csc /target:winexe /win32icon:<ico> /r:System.Windows.Forms.dll /r:System.Drawing.dll /out:Kurulum.exe Kurulum.cs
// Yanında "patch_lang_turkish.xp3" olmalı. Oyun klasörünü (Fate.exe + data.xp3) Steam kütüphanelerinde ve diskte arar,
// sürükle-bırak veya Gözat ile de seçilebilir; dosyayı oraya kopyalar.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

static class Kurulum
{
    const string YamaAdi = "patch_lang_turkish.xp3";

    [STAThread]
    static void Main()
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new Pencere());
    }

    public static string KaynakYama()
    {
        string dir = AppDomain.CurrentDomain.BaseDirectory;
        foreach (var p in new[] { Path.Combine(dir, YamaAdi), Path.Combine(Path.Combine(dir, "dosyalar"), YamaAdi) })
            if (File.Exists(p)) return p;
        return null;
    }

    public static bool OyunKlasoruMu(string d)
    {
        try
        {
            return Directory.Exists(d) && File.Exists(Path.Combine(d, "data.xp3"))
                && (File.Exists(Path.Combine(d, "Fate.exe")) || File.Exists(Path.Combine(d, "patch.xp3")));
        }
        catch { return false; }
    }

    public static List<string> OyunuBul()
    {
        var bulunan = new List<string>();
        var kutuphaneler = new List<string>();
        foreach (var k in new[] {
            new { H = Registry.CurrentUser, Y = @"Software\Valve\Steam", D = "SteamPath" },
            new { H = Registry.LocalMachine, Y = @"SOFTWARE\WOW6432Node\Valve\Steam", D = "InstallPath" },
            new { H = Registry.LocalMachine, Y = @"SOFTWARE\Valve\Steam", D = "InstallPath" } })
        {
            try
            {
                using (var rk = k.H.OpenSubKey(k.Y))
                {
                    var v = rk == null ? null : rk.GetValue(k.D) as string;
                    if (!string.IsNullOrEmpty(v)) kutuphaneler.Add(v.Replace('/', '\\'));
                }
            }
            catch { }
        }
        foreach (var steam in kutuphaneler.ToArray())
        {
            try
            {
                string vdf = Path.Combine(steam, @"steamapps\libraryfolders.vdf");
                if (!File.Exists(vdf)) vdf = Path.Combine(steam, @"config\libraryfolders.vdf");
                if (File.Exists(vdf))
                    foreach (Match m in Regex.Matches(File.ReadAllText(vdf), "\"path\"\\s+\"([^\"]+)\""))
                        kutuphaneler.Add(m.Groups[1].Value.Replace("\\\\", "\\"));
            }
            catch { }
        }
        foreach (var di in DriveInfo.GetDrives())
        {
            try
            {
                if (di.DriveType != DriveType.Fixed || !di.IsReady) continue;
                foreach (var p in new[] { "SteamLibrary", "Steam", @"Program Files (x86)\Steam", @"Program Files\Steam", @"Games\Steam", @"Games\SteamLibrary" })
                    kutuphaneler.Add(Path.Combine(di.RootDirectory.FullName, p));
            }
            catch { }
        }
        // Kurucu oyun klasörüne konduysa
        string kendi = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\');
        if (OyunKlasoruMu(kendi)) bulunan.Add(kendi);
        try { var ust = Path.GetDirectoryName(kendi); if (ust != null && OyunKlasoruMu(ust)) bulunan.Add(ust); } catch { }

        // Steam dışı kurulumlar: masaüstü, indirilenler, belgeler ve sürücü köklerinde sınırlı derinlikte ara
        var kokler = new List<KeyValuePair<string, int>>();
        string ev = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        foreach (var p in new[] { Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), Path.Combine(ev, "Downloads"),
                                  Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), Path.Combine(ev, "Games"), Path.Combine(ev, "OneDrive\\Desktop") })
            if (!string.IsNullOrEmpty(p)) kokler.Add(new KeyValuePair<string, int>(p, 3));
        foreach (var di in DriveInfo.GetDrives())
        {
            try { if (di.DriveType == DriveType.Fixed && di.IsReady) kokler.Add(new KeyValuePair<string, int>(di.RootDirectory.FullName, 3)); } catch { }
        }
        var gorulen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var k in kokler) Tara(k.Key, k.Value, bulunan, gorulen);

        foreach (var kut in kutuphaneler)
        {
            try
            {
                string common = Path.Combine(kut, @"steamapps\common");
                if (!Directory.Exists(common)) continue;
                foreach (var d in Directory.GetDirectories(common))
                    if (OyunKlasoruMu(d) && !bulunan.Exists(x => string.Equals(x.TrimEnd('\\'), d.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)))
                        bulunan.Add(d);
            }
            catch { }
        }
        return bulunan;
    }

    static readonly string[] Atla = { "Windows", "ProgramData", "$Recycle.Bin", "System Volume Information", "AppData", "node_modules", "Recovery", "PerfLogs", "WindowsApps", "Microsoft", "$WinREAgent" };

    static void Tara(string d, int derinlik, List<string> bulunan, HashSet<string> gorulen)
    {
        try
        {
            d = d.TrimEnd('\\'); if (d.Length == 2) d += "\\";
            if (!gorulen.Add(d)) return;
            if (OyunKlasoruMu(d))
            {
                if (!bulunan.Exists(x => string.Equals(x.TrimEnd('\\'), d.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))) bulunan.Add(d);
                return;
            }
            if (derinlik <= 0) return;
            foreach (var alt in Directory.GetDirectories(d))
            {
                string ad = Path.GetFileName(alt);
                if (Array.Exists(Atla, a => string.Equals(a, ad, StringComparison.OrdinalIgnoreCase)) || ad.StartsWith(".")) continue;
                try { if ((new DirectoryInfo(alt).Attributes & (FileAttributes.ReparsePoint | FileAttributes.System)) != 0) continue; } catch { continue; }
                Tara(alt, derinlik - 1, bulunan, gorulen);
            }
        }
        catch { }
    }

    /// <summary>Sürüklenen/verilen yol: oyun klasörü, içindeki bir dosya (Fate.exe) ya da alt klasör olabilir.</summary>
    public static string YolCoz(string p)
    {
        try
        {
            p = (p ?? "").Trim().Trim('"');
            if (File.Exists(p)) p = Path.GetDirectoryName(p);
            for (int i = 0; i < 3 && !string.IsNullOrEmpty(p); i++)
            {
                if (OyunKlasoruMu(p)) return p;
                p = Path.GetDirectoryName(p);
            }
        }
        catch { }
        return null;
    }
}

class Pencere : Form
{
    readonly ComboBox klasor = new ComboBox();
    readonly Button gozat = new Button(), kur = new Button(), kaldir = new Button();
    readonly ProgressBar ilerleme = new ProgressBar();
    readonly Label durum = new Label();
    readonly CheckBox discord = new CheckBox();
    const string DiscordKapali = "discord_kapali.txt";

    public Pencere()
    {
        Text = "Fate/stay night Türkçe Yama — Kurulum";
        Font = new Font("Segoe UI", 9.5f);
        FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false;
        ClientSize = new Size(620, 318); StartPosition = FormStartPosition.CenterScreen;
        try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

        var baslik = new Label { Text = "Fate/stay night Réalta Nua — Türkçe Yama", Font = new Font("Segoe UI Semibold", 14f), AutoSize = true, Location = new Point(18, 14) };
        var aciklama = new Label
        {
            Text = "Oyunun kurulu olduğu klasörü seçin (içinde Fate.exe ve data.xp3 bulunan klasör).\nBulunan oyun klasörleri listede hazır gelir; klasörü bu pencereye de sürükleyebilirsiniz.",
            AutoSize = true, Location = new Point(20, 52)
        };
        klasor.Location = new Point(20, 100); klasor.Width = 480; klasor.DropDownStyle = ComboBoxStyle.DropDown;
        gozat.Text = "Gözat..."; gozat.Location = new Point(510, 98); gozat.Width = 90;
        kur.Text = "Türkçe Yamayı Kur"; kur.Location = new Point(20, 145); kur.Size = new Size(200, 38); kur.Font = new Font("Segoe UI Semibold", 10f);
        kaldir.Text = "Yamayı Kaldır"; kaldir.Location = new Point(230, 145); kaldir.Size = new Size(130, 38);
        ilerleme.Location = new Point(20, 198); ilerleme.Width = 580; ilerleme.Height = 18;
        durum.Location = new Point(20, 224); durum.Size = new Size(580, 66);
        var imza = new Label { Text = "Türkçe yama: efi", ForeColor = SystemColors.GrayText, AutoSize = false, Size = new Size(200, 20), TextAlign = ContentAlignment.MiddleRight, Location = new Point(400, 294) };
        discord.Text = "Discord'da oyun durumunu göster"; discord.Checked = true;
        discord.Location = new Point(380, 145); discord.Size = new Size(225, 40);
        Controls.AddRange(new Control[] { baslik, imza, aciklama, klasor, gozat, kur, kaldir, discord, ilerleme, durum });
        EventHandler discordOku = delegate
        {
            string d = (klasor.Text ?? "").Trim().Trim('"');
            if (Kurulum.OyunKlasoruMu(d)) discord.Checked = !File.Exists(Path.Combine(d, DiscordKapali));
        };
        klasor.SelectedIndexChanged += discordOku; klasor.TextChanged += discordOku;

        gozat.Click += delegate
        {
            using (var fb = new FolderBrowserDialog { Description = "Oyunun klasörünü seçin (Fate.exe'nin olduğu klasör)" })
                if (fb.ShowDialog(this) == DialogResult.OK) klasor.Text = fb.SelectedPath;
        };
        kur.Click += delegate { Kur(); };
        kaldir.Click += delegate { Kaldir(); };

        Shown += delegate
        {
            if (Kurulum.KaynakYama() == null)
            {
                durum.ForeColor = Color.Firebrick;
                durum.Text = "patch_lang_turkish.xp3 bulunamadı. Kurulum.exe'yi zip'ten çıkardığınız klasörde, bu dosyanın yanında çalıştırın.";
                kur.Enabled = false;
            }
            // Kurulum.exe'nin üstüne oyun klasörü / Fate.exe sürüklendiyse
            var arg = Environment.GetCommandLineArgs();
            string verilen = arg.Length > 1 ? Kurulum.YolCoz(arg[1]) : null;
            if (verilen != null) { klasor.Items.Add(verilen); klasor.SelectedIndex = 0; }
            if (kur.Enabled && verilen == null) durum.Text = "Oyun klasörü aranıyor...";
            new Thread(() =>
            {
                var l = Kurulum.OyunuBul();
                BeginInvoke((MethodInvoker)delegate
                {
                    foreach (var d in l) if (!klasor.Items.Contains(d)) klasor.Items.Add(d);
                    if (klasor.SelectedIndex < 0 && string.IsNullOrEmpty(klasor.Text) && klasor.Items.Count > 0) klasor.SelectedIndex = 0;
                    if (!kur.Enabled) return;
                    if (klasor.Items.Count == 0)
                        durum.Text = "Oyun klasörü otomatik bulunamadı. Oyunun klasörünü (Fate.exe'nin olduğu klasör) bu pencereye sürükleyin\nya da \"Gözat...\" ile seçin.";
                    else
                        durum.Text = klasor.Items.Count > 1 ? "Birden fazla oyun klasörü bulundu; listeden doğru olanı seçin." : "Oyun klasörü bulundu. \"Türkçe Yamayı Kur\"a basabilirsiniz.";
                });
            }) { IsBackground = true }.Start();
        };

        AllowDrop = true;
        DragEnter += (s, e) => { e.Effect = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None; };
        DragDrop += (s, e) =>
        {
            var dosyalar = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (dosyalar == null || dosyalar.Length == 0) return;
            string d = Kurulum.YolCoz(dosyalar[0]);
            if (d == null) { MessageBox.Show(this, "Bırakılan yerde oyun bulunamadı. Fate.exe'nin bulunduğu klasörü sürükleyin.", "Oyun bulunamadı", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            if (!klasor.Items.Contains(d)) klasor.Items.Insert(0, d);
            klasor.SelectedItem = d; durum.ForeColor = SystemColors.ControlText; durum.Text = "Oyun klasörü seçildi: " + d;
        };
    }

    string Hedef()
    {
        string d = (klasor.Text ?? "").Trim().Trim('"');
        if (!Kurulum.OyunKlasoruMu(d))
        {
            MessageBox.Show(this, "Seçilen klasörde oyun bulunamadı.\n\nİçinde Fate.exe ve data.xp3 dosyaları olan klasörü seçin.\nOyun klasörünü bu pencereye sürükleyip bırakabilir ya da \"Gözat...\" ile seçebilirsiniz.\n(Steam'de: oyuna sağ tık → Yönet → Yerel dosyalara göz at)",
                "Klasör bulunamadı", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return null;
        }
        return d;
    }

    void Kur()
    {
        string d = Hedef(); if (d == null) return;
        string kaynak = Kurulum.KaynakYama(); string hedef = Path.Combine(d, "patch_lang_turkish.xp3");
        if (!File.Exists(Path.Combine(d, "patch_lang_english.xp3")) && !File.Exists(Path.Combine(d, "patch.xp3")))
        {
            if (MessageBox.Show(this, "Bu klasörde Réalta Nua yamasının dosyaları (patch.xp3, patch_lang_english.xp3) görünmüyor.\nTürkçe yama bu yamalar üzerine çalışır. Yine de devam edilsin mi?",
                "Uyarı", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
        }
        kur.Enabled = kaldir.Enabled = gozat.Enabled = klasor.Enabled = false;
        durum.ForeColor = SystemColors.ControlText; durum.Text = "Kopyalanıyor...";
        bool discordAcik = discord.Checked;
        var th = new Thread(() =>
        {
            string hata = null;
            try
            {
                string kapali = Path.Combine(d, DiscordKapali);
                if (discordAcik) { if (File.Exists(kapali)) File.Delete(kapali); }
                else File.WriteAllText(kapali, "Bu dosya varken Türkçe yama Discord'da oyun durumunu göstermez.\r\nGöstermesi için bu dosyayı silin.\r\n", new System.Text.UTF8Encoding(true));
                string gecici = hedef + ".kurulum";
                using (var src = new FileStream(kaynak, FileMode.Open, FileAccess.Read, FileShare.Read))
                using (var dst = new FileStream(gecici, FileMode.Create, FileAccess.Write))
                {
                    var buf = new byte[4 << 20]; long top = src.Length, yaz = 0; int n;
                    while ((n = src.Read(buf, 0, buf.Length)) > 0)
                    {
                        dst.Write(buf, 0, n); yaz += n;
                        int yuzde = (int)(yaz * 100 / Math.Max(1, top));
                        BeginInvoke((MethodInvoker)delegate { ilerleme.Value = yuzde; });
                    }
                }
                if (File.Exists(hedef)) File.Delete(hedef);
                File.Move(gecici, hedef);
            }
            catch (UnauthorizedAccessException) { hata = "Bu klasöre yazma izni yok. Kurulum.exe'ye sağ tıklayıp \"Yönetici olarak çalıştır\" ile tekrar deneyin."; }
            catch (IOException ex) { hata = "Dosya kopyalanamadı: " + ex.Message + "\nOyun açıksa kapatıp tekrar deneyin."; }
            catch (Exception ex) { hata = ex.Message; }
            BeginInvoke((MethodInvoker)delegate
            {
                kur.Enabled = kaldir.Enabled = gozat.Enabled = klasor.Enabled = true;
                if (hata != null) { durum.ForeColor = Color.Firebrick; durum.Text = hata; ilerleme.Value = 0; return; }
                durum.ForeColor = Color.DarkGreen;
                durum.Text = "Kurulum tamamlandı.\nOyunu açın; Windows dili Türkçe ise oyun kendiliğinden Türkçe açılır. Değilse pencerenin üstündeki menü çubuğunda Language → Türkçe'yi seçin (tam ekranda F10).";
                MessageBox.Show(this, "Türkçe yama kuruldu!\n\nOyunu açın. Türkçe gelmezse pencerenin üstündeki menü çubuğundan\nLanguage → Türkçe'yi seçin (tam ekranda menü için F10'a basın).\n\nDil değiştirmeyi ana menüdeyken yapmanız önerilir.",
                    "Kurulum tamamlandı", MessageBoxButtons.OK, MessageBoxIcon.Information);
            });
        });
        th.IsBackground = true; th.Start();
    }

    void Kaldir()
    {
        string d = Hedef(); if (d == null) return;
        string hedef = Path.Combine(d, "patch_lang_turkish.xp3");
        if (!File.Exists(hedef)) { MessageBox.Show(this, "Bu klasörde Türkçe yama kurulu değil.", "Kaldır", MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
        if (MessageBox.Show(this, "Türkçe yama (patch_lang_turkish.xp3) silinsin mi?\nKayıtlarınız etkilenmez.", "Kaldır", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        try { File.Delete(hedef); try { File.Delete(Path.Combine(d, DiscordKapali)); } catch { } durum.ForeColor = SystemColors.ControlText; durum.Text = "Türkçe yama kaldırıldı."; ilerleme.Value = 0; }
        catch (Exception ex) { durum.ForeColor = Color.Firebrick; durum.Text = "Silinemedi: " + ex.Message + " (Oyun açıksa kapatın; gerekirse yönetici olarak çalıştırın.)"; }
    }
}
