# VideoD — Kullanım

## Temel akış

1. Videolu sayfayı Chrome'da açın
2. Videoyu **birkaç saniye oynatın** (akış istekleri o sırada yakalanır)
3. Eklenti ikonuna tıklayın
4. Listeden bir akışın yanındaki **İndir**'e basın

Uygulama kapalıysa kendiliğinden açılır ve indirme kuyruğa girer.

---

## Popup'taki iki yol — karıştırmayın

Bu, en sık yapılan hata:

| Yol | Ne yapar | Ne zaman kullanılır |
|---|---|---|
| **"Bu sayfayı uygulamayla indir"** (üstteki büyük düğme) | Sayfa adresini yt-dlp'ye verir; yt-dlp siteyi kendi tanır | YouTube gibi yt-dlp'nin **tanıdığı** siteler |
| **Listedeki akışın yanındaki "İndir"** | Tarayıcının zaten yüklediği video akışını doğrudan ister | Diğer her yerde — daha geniş uyumluluk |

**Sayfa düğmesi hata verirse listedeki akışı deneyin.** Liste boşsa videoyu biraz
daha oynatıp popup'ı yeniden açın.

Listedeki etiketler: `HLS` = parçalı akış (en yaygın), `DASH` = parçalı akış,
`FILE` = tek parça video dosyası.

---

## Ayarlar

### Kalite

En iyi / 1080p / 720p / 480p / Sadece ses (MP3). Seçim kaydedilir.

**Öneri: 720p.** "En iyi" seçeneği uzun videolarda bazen AV1 gibi çok büyük ve
yavaş formatlar seçer. 720p hem daha hızlı iner hem her oynatıcıda sorunsuz açılır.

### Kutular

- **Chrome oturumumu kullan** — uygulamaya *elle yapıştırdığınız* adreslerde
  Chrome çerezlerini okur. ⚠️ Chrome **tamamen kapalı** olmalı, açıkken çerez
  veritabanı kilitlidir. Eklentiden göndermek her zaman daha güvenilir.
- **Altyazıları da indir** — altyazıyı MP4'e gömer (çevrimdışı izlerken faydalı).
- **Liste ise tamamını indir** — adres bir bölüm/oynatma listesiyse tamamını
  sıraya alır.
- **Tek bağlantı** — 8 paralel bağlantı yerine tek bağlantı. Sunucu korumalarına
  en az takılan mod. Normalde gerekmez; hız merdiveni bunu zaten otomatik yapar.

---

## Hız merdiveni

Bazı sunucular 8 paralel bağlantıyı fazla agresif bulup engeller. Uygulama bu
durumda pes etmez, kademeli yavaşlar:

```
8 bağlantı → 4 bağlantı → 2 bağlantı → 1 bağlantı
```

Amaç: *hızlı ama başarısız* yerine *yavaş ama biten* indirme. Hangi kademede
olduğu arayüzde yazar.

Merdiven yalnızca yavaşlamanın çözebileceği hatalarda çalışır (429, 5xx, bağlantı
kopması). DRM, 404, yetki hatası veya bot koruması gibi durumlarda boşuna
beklemez, ilk denemede durur.

> **Not:** Tek bağlantı "oynatma hızında indirme" demek değildir. Video oynatması
> beklenmez; hız yine internet bağlantınız kadardır. Ölçüm: 10.5 dakikalık bir
> video tek bağlantıda ~1 dakikada indi. 1 saatlik ders tek bağlantıda bile
> genelde birkaç dakika sürer.

---

## Bir indirme başarısız olursa

Her başarısız işte iki düğme çıkar:

- **Günlük** — o işe ait tam yt-dlp çıktısını açar. Gerçek sebep oradadır.
- **Yeniden Dene** — **kaldığı yerden** devam eder, baştan başlamaz.

Sık görülen hatalar Türkçeleştirilir:

| Mesaj | Anlamı |
|---|---|
| DRM korumalı — indirilemez | Netflix/Disney+ gibi; kapsam dışı |
| Site otomatik erişimi engelliyor (Cloudflare) | Erişim denetimi; aşılmaz |
| Sunucu sayfaya erişimi reddetti (403) | Sayfa düğmesi yerine listedeki akışı seçin |
| Site oturum açmanızı istiyor | Tarayıcıda açıp eklentiden gönderin |
| yt-dlp bu sayfayı tanımıyor | Listedeki HLS/DASH satırını kullanın |
| Chrome çerezleri okunamadı | Chrome'u kapatın veya eklentiden gönderin |
| Ağ bağlantısı koptu | Yeniden Dene yeterli |

**Önemli:** Uygulamayı kapatırsanız süren indirmeler durur. Kapatmadan önce uyarı
çıkar; yarım dosyalar korunur ve Yeniden Dene ile devam eder.

---

## Çevrimdışı izleme için önerilen akış

İnternete eriştiğiniz yerde:

1. Kalite **720p**
2. **Altyazıları da indir** işaretli
3. Ders sayfasını açın, videoyu başlatın
4. Eklenti popup'ından **listedeki akışı** gönderin
5. Çok bölüm varsa **Liste ise tamamını indir** işaretleyin

Yarıda kalırsa **Yeniden Dene** kaldığı yerden sürdürür.

---

## Dosyalar nereye iner?

Varsayılan: `İndirilenler\VideoD`. Alt çubuktaki **Değiştir** ile
değiştirebilirsiniz; seçim kaydedilir.

Dosya adı biçimi: `Video Başlığı [video-kimliği].mp4`

---

## Kapsam dışı

- **DRM korumalı içerik** (Netflix, Disney+, Amazon Prime vb.) indirilemez.
  Şifre çözme tarayıcının kapalı CDM bileşeninde, korumalı bellek yolunda yapılır;
  ne eklenti ne ekran kaydı bu içeriğe ulaşabilir (ekran kaydı siyah çıkar).
- **Bot koruması olan siteler** (Cloudflare vb.) — bu bir erişim denetimidir,
  VideoD aşmaz.

İndirdiğiniz içeriğin telif hakkı ve site kullanım şartlarına uymak size aittir.
