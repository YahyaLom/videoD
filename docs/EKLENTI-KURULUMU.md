# VideoD Chrome Eklentisi — Kurulum

Bu zip, VideoD'nin Chrome eklentisidir. **Tek başına çalışmaz** — indirmeyi yapan
Windows uygulamasının kurulu olması gerekir.

---

## Önce: Windows uygulaması kurulu mu?

Eklenti yalnızca video **tespit eder**; indirmeyi masaüstü uygulaması yapar.
Henüz kurmadıysanız, ana pakete dönüp `KUR.bat` dosyasını çalıştırın.

Kurulu olup olmadığını anlamak: `chrome://extensions` yerine, eklentiyi
yükledikten sonra bir indirme deneyin. "Uygulama bulunamadı" hatası alıyorsanız
köprü kaydı yapılmamış demektir.

---

## Eklentiyi yükleme

### 1. Bu zip'i kalıcı bir klasöre çıkarın

Örnek: `Belgeler\VideoD-Eklenti`

> ⚠️ Chrome eklentiyi **bu klasörden okumaya devam eder.** Klasörü sonradan
> silmeyin, taşımayın veya yeniden adlandırmayın — eklenti çalışmaz hale gelir.
> Geçici klasörlere (İndirilenler, Masaüstü'nde geçici bir yer) çıkarmayın.

### 2. Chrome'da geliştirici modunu açın

1. Adres çubuğuna `chrome://extensions` yazıp Enter'a basın
2. Sağ üst köşedeki **Geliştirici modu** anahtarını açın

### 3. Eklentiyi yükleyin

1. Sol üstte beliren **Paketlenmemiş öğe yükle** düğmesine basın
2. 1. adımda çıkardığınız klasörü seçin (içinde `manifest.json` olan klasör)

### 4. Doğrulayın

Eklenti listede **VideoD** adıyla görünmeli. Altındaki kimlik şu olmalı:

```
ebmnplmojihclcmmgadpoloaeokgacif
```

Kimlik farklıysa masaüstü uygulamasıyla köprü kurulamaz. Bu durumda klasördeki
`manifest.json` dosyasında `key` alanının duruyor olduğundan emin olun —
kimliği sabitleyen odur, silinirse Chrome rastgele bir kimlik üretir.

---

## Kullanım

1. Videolu sayfayı açın
2. Videoyu **birkaç saniye oynatın** — akışlar oynatma başlayınca yakalanır
3. Eklenti ikonuna tıklayın (ikonda yakalanan akış sayısı rozet olarak görünür)
4. Listeden bir akışın yanındaki **İndir**'e basın

### Popup'taki iki yol

- **"Bu sayfayı uygulamayla indir"** (üstteki düğme) — sayfa adresini gönderir.
  YouTube gibi tanınan sitelerde en iyisi.
- **Listedeki akışın yanındaki "İndir"** — tarayıcının zaten yüklediği akışı
  doğrudan ister. Diğer sitelerde bunu tercih edin.

Sayfa düğmesi hata verirse listedeki akışı deneyin.

---

## Eklenti ne yapıyor, neden bu izinler?

| İzin | Neden gerekli |
|---|---|
| `webRequest` | Sayfadaki video akışı isteklerini (.m3u8/.mpd/.mp4) görmek için |
| `cookies` | Oturum çerezini indiriciye aktarmak için (giriş gerektiren siteler) |
| `tabs` | Aktif sekmenin adresini ve başlığını okumak için |
| `nativeMessaging` | Masaüstü uygulamasıyla konuşmak için |
| `<all_urls>` | Video hangi sitede olursa olsun çalışabilmek için |

Eklenti hiçbir veriyi dışarı göndermez. Yakalanan adresler yalnızca sizin
bilgisayarınızdaki VideoD uygulamasına iletilir; her şey yereldir.

---

## Sorun giderme

**İkonda hiç sayı çıkmıyor** — Videoyu birkaç saniye oynatın. Bazı siteler videoyu
siz oynatana kadar hiçbir akış isteği yapmaz.

**"Uygulama bulunamadı" hatası** — Masaüstü tarafındaki köprü kaydı yok.
Ana paketteki `KUR.bat` dosyasını çalıştırın.

**Eklenti bir süre sonra devre dışı kaldı** — Çıkardığınız klasörü silmiş veya
taşımış olabilirsiniz. Klasörü yerine koyup `chrome://extensions` sayfasından
yenileyin.

**Eklentiyi güncelledim ama değişmedi** — `chrome://extensions` sayfasında
VideoD kartındaki yenileme (↻) düğmesine basın.

---

## Kapsam dışı

DRM korumalı platformlar (Netflix, Disney+ vb.) ve bot koruması olan siteler
desteklenmez. İndirdiğiniz içeriğin telif hakkı ve site kullanım şartlarına
uymak size aittir.
