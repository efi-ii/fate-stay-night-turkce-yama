# Fate/stay night [Réalta Nua] — Türkçe Yama

[![Son sürüm](https://img.shields.io/github/v/release/efi-ii/fate-stay-night-turkce-yama?label=s%C3%BCr%C3%BCm)](https://github.com/efi-ii/fate-stay-night-turkce-yama/releases/latest)
[![İndirme](https://img.shields.io/github/downloads/efi-ii/fate-stay-night-turkce-yama/total?label=indirme)](https://github.com/efi-ii/fate-stay-night-turkce-yama/releases)
![Platform](https://img.shields.io/badge/platform-Windows%20%7C%20Android-blue)
[![Lisans: MIT](https://img.shields.io/badge/ara%C3%A7lar-MIT-green)](LICENSE)

**Türkçe yama: efi**

Fate/stay night Réalta Nua **Ultimate Edition** için tam Türkçe çeviri yaması.
Hikâyenin tamamı (88.238 satır, üç rota: Fate, Unlimited Blade Works, Heaven's Feel),
menüler, arayüz, oyun içi görseller ve akış şeması Türkçedir.

<p align="center">
  <img src="docs/ekran/baslik.webp" width="49%" alt="Türkçe başlık ekranı">
  <img src="docs/ekran/saber.webp" width="49%" alt="Saber: Sen benim Efendim misin?">
</p>
<p align="center">
  <img src="docs/ekran/rin.webp" width="49%" alt="Rin'in büyü sözleri">
  <img src="docs/ekran/ubw.webp" width="49%" alt="Unlimited Blade Works şiiri">
</p>

## ⬇️ İndir

**[⬇️ Türkçe Yama — en son sürümü indir (468 MB)](https://github.com/efi-ii/fate-stay-night-turkce-yama/releases/latest/download/FateSN.Turkce.Yama.zip)**

Tüm sürümler: [Releases](https://github.com/efi-ii/fate-stay-night-turkce-yama/releases)

Zip'in içinde:

| Dosya | Ne işe yarar |
|---|---|
| `Kurulum.exe` | Oyunu bilgisayarda kendisi bulup yamayı kurar / kaldırır |
| `patch_lang_turkish.xp3` | Yamanın kendisi |
| `OKUBENI.txt` | Kurulum anlatımı |
| `Akis_Semasi_TR.pdf` | Oyunun akış şemasının Türkçesi |
| `Android/` | Kirikiroid2 uygulaması ve Android kurulum anlatımı |

## ⚠️ Hangi sürüm?

Yama **Fate/stay night Réalta Nua Ultimate Edition (Ultimate Patch v1.1.4)** içindir.

Steam'de satılan **Fate/stay night REMASTERED ile çalışmaz.** Oyun bu pakette yoktur;
kendi kopyanızın olması gerekir.

Oyun klasörünü şu dosyalardan tanıyabilirsiniz:
`Fate.exe`, `data.xp3`, `patch.xp3`, `patch_hd*.xp3`, `patch_lang_english.xp3`

## 💻 PC kurulumu

### Kolay kurulum (önerilen)
1. Zip'i bir klasöre çıkarın (zip'in içinden doğrudan çalıştırmayın).
2. `Kurulum.exe`'yi çalıştırın. Oyunu bilgisayarınızda kendisi arar.
   Bulamazsa oyun klasörünü pencereye sürükleyin ya da **Gözat...** ile seçin.
3. **Türkçe Yamayı Kur**'a basın.

> Windows "Windows bilgisayarınızı korudu" derse: **Ek bilgi → Yine de çalıştır**.
> Kurucu yalnızca `patch_lang_turkish.xp3` dosyasını oyun klasörüne kopyalar, başka hiçbir şeye dokunmaz.

### Elle kurulum
`patch_lang_turkish.xp3` dosyasını oyun klasörüne (`Fate.exe`'nin yanına) kopyalayın. Hepsi bu.

### Türkçe başlatma
- Windows diliniz Türkçe ise oyun kendiliğinden Türkçe açılır.
- Değilse: oyun penceresinin üstündeki menüden **Language → Türkçe**
  (tam ekranda menü için **F10**).

## 📱 Android kurulumu

Zip'teki `Android` klasöründe hazır **Kirikiroid2** uygulaması ve adım adım anlatım
(`ANDROID_KURULUM.txt`) var. Android 10 veya üstü gerekir. Kısaca:

1. `Kirikiroid2.apk`'yı kurun, uygulamaya **Tüm dosyaları yönetme** izni verin.
2. Oyun klasörünü telefona kopyalayın (`.exe`, `.dll`, `patch_hd_1600.xp3` ve `patch_hd_1920.xp3` gerekmez).
3. `Android/xp3filter.tjs` dosyasını oyun klasörüne koyun.
4. `patch_lang_turkish.xp3`'ü oyun klasörüne koyup adını **`patch_lang_portuguese.xp3`** yapın
   (Android sürümü yalnızca belirli dil adlarını tanıyor; menüde yine "Türkçe" yazar).
5. Kirikiroid2'de `data.xp3`'ü açın.
6. Dil: sağ alttaki **≡** → soldaki menü simgesi → **言語(&Language) → &Türkçe**.

PC'deki kayıtlarla devam etmek için `faterealtanua_savedata` klasörünün içindekileri
telefondaki oyun klasörünün `savedata` klasörüne kopyalayın.

Android'de oyun 4:3 oranında çalışır (Kirikiroid2'nin motoru HD/geniş ekran modunu desteklemiyor).
**iOS** için oyunu çalıştıran bir uygulama yok.

## 🗑️ Kaldırma

`Kurulum.exe` → **Yamayı Kaldır**, ya da oyun klasöründen `patch_lang_turkish.xp3`'ü silin.
Kayıt dosyalarınız etkilenmez.

## ❓ Sık sorulanlar

**Kayıtlarım silinir mi?** Hayır. Yama oyunun kendi dosyalarına dokunmaz, ayrı bir dil paketi olarak eklenir.

**İngilizceye geri dönebilir miyim?** Evet, istediğiniz an dil menüsünden.

**Discord'da oyun durumu görünüyor, kapatabilir miyim?** Evet. Kurulumda "Discord'da oyun durumunu göster" kutusunun işaretini kaldırın ya da oyun klasörüne `discord_kapali.txt` adında boş bir dosya koyun.

**Hata buldum, nereye bildireyim?** Bu sayfadaki [Issues](../../issues) bölümüne;
mümkünse ekran görüntüsüyle ve hangi sahne olduğunu yazarak.

## 🤝 Katkıda bulunma

Çeviri hatası, İngilizce kalmış bir görsel veya çökme gördüyseniz [Issues](../../issues) bölümünden bildirin.
Çeviriyi doğrudan düzeltmek isterseniz `ceviri/po/` altındaki dosyalarda değişiklik yapıp pull request açabilirsiniz;
ayrıntılar [CONTRIBUTING.md](CONTRIBUTING.md) dosyasında.

## 🛠️ Geliştirme

Yama, bu repodaki araçlarla İngilizce dil paketinden (`patch_lang_english.xp3`) üretilir.
Oyunun kendi dosyalarına dokunulmaz; çıktı ayrı bir `patch_lang_turkish.xp3` dil paketidir.

### Proje yapısı

```
ceviri/
  po/hikaye/        Hikâye metni — senaryo dosyası başına bir .po (723 dosya)
  po/arayuz/        Menüler, arayüz, karakter adları
  ekler/            Pakete eklenen dil ayarları (language.dic)
  proje.ini         Oyun klasörü, kaynak/hedef dil ayarları
tool/
  src/              fsnceviri: XP3 arşiv okuma/yazma, .ks ↔ .po dönüşümü, paket derleme
  gorsel/           Çevrilmiş görselleri tüm HD çözünürlüklerde üreten araç
  akis/             Akış şeması PDF'inin çevirisi
  kurulum/          Kurulum.exe (WinForms) ve kullanıcı belgeleri
  ajan/             Çeviri iş akışı yardımcısı
  test/             XP3 gidiş-dönüş ve .po karşılaştırma testleri
docs/
  terim_bankasi.txt Terim sözlüğü
```

### Derleme

Ek bir SDK gerekmez; Windows'taki .NET Framework 4 C# derleyicisi (`csc.exe`) kullanılır.

```powershell
# 1) Araçları derle
.\tool\build.ps1

# 2) ceviri\proje.ini içindeki "oyun=" satırını kendi oyun klasörünüzle değiştirin

# 3) Çeviri durumunu ve hataları kontrol et
.\tool\bin\fsnceviri.exe durum ceviri
.\tool\bin\fsnceviri.exe kontrol ceviri

# 4) Paketi oluşturup oyuna kur
.\tool\bin\fsnceviri.exe derle ceviri --kur
```

> Çevrilmiş görseller ve yazı tipleri oyunun telifli varlıklarından türetildiği için repoda yoktur;
> bunlar olmadan derlenen paket metinleri Türkçe, görselleri İngilizce olarak içerir.
> Görsellerle birlikte eksiksiz paket için [Releases](../../releases) sayfasını kullanın.

## 📄 Lisans

`tool/` altındaki kaynak kod [MIT lisansı](LICENSE) ile dağıtılır.
Çeviri metinleri hayranlar tarafından hazırlanmış, ücretsiz ve ticari olmayan bir çalışmadır.

## Hakkında

- Çeviri ve yama: **efi**
- Çeviri, Ultimate Edition'ın İngilizce metninden yapay zekâ yardımıyla yapılmış ve elle kontrol edilmiştir.
- Android uygulaması: Kirikiroid2 (debloated sürüm); lisans ve kaynak bilgisi `ANDROID_KURULUM.txt` içindedir.

Fate/stay night ve Réalta Nua'nın tüm hakları © TYPE-MOON'a aittir.
Bu, hayranlar tarafından yapılmış ücretsiz ve resmî olmayan bir çeviri yamasıdır;
TYPE-MOON ile bir bağlantısı yoktur. Yama oyunun kendisini içermez.
