# Katkıda bulunma

Hata bildirimleri ve düzeltme önerileri memnuniyetle karşılanır.

## Hata bildirmek

[Issues](../../issues) bölümünde **Yeni issue → Hata bildirimi** şablonunu kullanın. Lütfen şunları yazın:

- Hangi sahne / rota / gün (mümkünse ekran görüntüsüyle)
- PC mi Android mi
- Hatalı metin ve önerdiğiniz düzeltme

## Çeviriyi düzeltmek (pull request)

Bütün metinler `ceviri/po/` altında, standart **gettext .po** biçimindedir:

| Klasör | İçerik |
|---|---|
| `ceviri/po/hikaye/` | Hikâye metni (her senaryo dosyası için bir `.po`) |
| `ceviri/po/hikaye/h/` | H sahneleri |
| `ceviri/po/arayuz/` | Menüler, arayüz, karakter adları |

Her girdide `msgid` İngilizce metin, `msgstr` Türkçe çeviridir. **Yalnızca `msgstr` satırlarını değiştirin.**
Dosyalar Poedit, VS Code veya herhangi bir metin düzenleyiciyle açılabilir (UTF-8).

### Terim ve yazım kuralları

- Terimler için [`docs/terim_bankasi.txt`](docs/terim_bankasi.txt) esas alınır
  (ör. Servant = **Hizmetkar**, Master = **Efendi**, Command Spell = **Komut Büyüsü**, Noble Phantasm = **Asil İmge**).
- Yerleşmiş ödünç kelimeler korunur (Saber, Archer, Tohsaka...).
- *Hizmetkar*, *Efendi*, *Kutsal Kase* kesme işaretsiz ek alır: Hizmetkarı, Efendisi, Kutsal Kaseyi.
- Tırnaklar (“ ”), üç nokta (…) ve uzun çizgiler (——) İngilizce metindeki gibi kalır.
- Satır içindeki `[line4]`, `[r]` gibi oyun komutlarına dokunmayın.

## Paketi kendiniz derlemek

Bkz. README → [Geliştirme](README.md#-geliştirme).
