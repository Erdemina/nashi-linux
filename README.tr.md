<p align="center"><img src="Resources/Brand/NashiIcon.png" width="112" alt="Nashi"></p>
<h1 align="center">Linux için Nashi</h1>
<p align="center">Dosyanın üzerine gel, bir tuşa bas, ne yapacağını seç.<br><a href="https://github.com/orkunisitmak/nashi-app">Nashi</a>'nin Hyprland'e uyumlu, resmî olmayan Linux sürümü.</p>
<p align="center"><a href="README.md">English</a> · <a href="linux/README.md">Ayrıntılı kılavuz (İngilizce)</a> · <a href="#kurulum">Kurulum</a> · <a href="LICENSE">MIT</a></p>

![Hyprland'de Dolphin'deki bir fotoğrafın üzerinde açılan Nashi çarkı](docs/assets/linux/wheel-dolphin.png)

Nashi dosyalarını kendi bilgisayarında dönüştürür ve düzenler: görsel, PDF, ses, video, belge ve arşiv. Hepsine imlecin altında açılan tek bir çarktan ulaşırsın. Asıl dosyaların üzerine yazmaz.

> **Durum: beta.** Bu fork Hyprland ve Dolphin ile (CachyOS) geliştirilip kullanılıyor. Öbür masaüstleri daha az denendi. Nashi projesi bu sürümü yapmıyor ve desteklemiyor. Linux sorunlarını oraya değil, [buraya](../../issues) yaz.

## Neler yapar

- **Üzerine gel, yeter.** Hyprland'de Dolphin'deki bir dosyanın üzerine gel ve `Super+Boşluk` bas. Önce seçmen gerekmez.
- **Sürükle bırak.** Dosyaları sürüklerken aynı tuşa bas ya da ekranın kenarına götür, sonra bir dilime bırak.
- **27 araç.** Dönüştürme, küçültme, kırpma, düzenleme, not ekleme, gizleme, video kesme, PDF ve kolaj oluşturma, QR okuma ve dahası. 46 giriş biçimi.
- **Linux'a özel.** Görselden metin kopyalama (OCR), toplu yeniden adlandırma, KDE Connect ile telefona gönderme, LocalSend, duvar kağıdı yapma.
- **İzlenen klasörler.** Klasöre gelen yeni dosyalar kendiliğinden dönüşür, örneğin HEIC'ten JPG'ye.
- **Terminal komutu.** `nashi convert --to jpg *.heic`

| Ana ekran | Kırpma |
| :---: | :---: |
| ![İki fotoğraf ve onlara uyan işlemler](docs/assets/linux/home.png) | ![Kırpma penceresi](docs/assets/linux/crop.png) |

## Masaüstünün renklerini alır

**Masaüstü** teması Hyprland pencere kenarlığının renklerini kullanır. Kenarlığın rengini duvar kağıdından alan bir betiğin varsa Nashi de çalışırken onunla değişir. Yazılar her renkte okunabilir kalır. Öbür masaüstlerinde vurgu rengini kullanır.

![Mavi, kırmızı, yeşil ve mor kenarlıkla Masaüstü teması](docs/assets/linux/desktop-theme.png)

Dört görünüm daha hazır gelir: Classic, Glass, Frosted glass ve Brutalist. Hepsinin açık ve koyu hâli var.

## Kendi temanı yap

Tema küçük bir JSON dosyasıdır. Üç renk yeter:

```json
{
  "name": "Gece",
  "dark": { "background": "#1a1b26", "text": "#c0caf5", "accent": "#7aa2f7" }
}
```

**Ayarlar → Görünüm → Kendi temanı yap** bir dosya oluşturup metin düzenleyicinde açar. Her kaydettiğinde Nashi değişir. Temalarda kod yoktur, yani başkasının temasını eklemek güvenlidir. Catppuccin, Dracula, Gruvbox, Nord, Rosé Pine ve Tokyo Night hazır gelir. Kendi temanı herkes için eklenmek üzere [gönderebilirsin](linux/themes/README.md#share-it) (kılavuz İngilizce).

![Dosyadan yapılmış altı tema](docs/assets/linux/file-themes.png)

## Kurulum

x64 bilgisayarlar için [son betayı](https://github.com/Erdemina/nashi-linux/releases) indir. .NET gerekmez.

```sh
curl -LO https://github.com/Erdemina/nashi-linux/releases/download/v0.2.0-beta/Nashi-Linux-x64.tar.gz
curl -LO https://github.com/Erdemina/nashi-linux/releases/download/v0.2.0-beta/Nashi-Linux-x64.tar.gz.sha256
sha256sum -c Nashi-Linux-x64.tar.gz.sha256 && tar -xzf Nashi-Linux-x64.tar.gz && Nashi/install.sh
```

Yalnız senin kullanıcına kurulur, parola istemez. Aynı klasördeki `uninstall.sh` uygulamayı kaldırır, ayarlarını bırakır. İlk açılışta **Kurulumu tamamla** bölümü eksik yardımcıları (FFmpeg, LibreOffice, Tesseract) ve nasıl ekleneceğini gösterir.

### AppImage

Tek dosyadır, kurulum gerekmez. Kalıcı bir klasöre koy, örneğin `~/Applications`:

```sh
curl -LO https://github.com/Erdemina/nashi-linux/releases/download/v0.2.0-beta/Nashi-Linux-x64.AppImage
chmod +x Nashi-Linux-x64.AppImage
./Nashi-Linux-x64.AppImage
```

Uygulama aynıdır. Yalnız menü kaydını, Dolphin'deki **Nashi ile aç** seçeneğini ve `nashi` komutunu eklemez. Kısayollarda `nashi` yerine dosyanın tam yolunu yaz. Her açılış saniyenin onda biri kadar uzun sürer; çarkı tuşla açacaksan normal kurulum daha hızlıdır.

### Kendin derle

Kendin derlemek istersen [.NET 10 SDK](https://dotnet.microsoft.com/download) gerekir:

```sh
git clone https://github.com/Erdemina/nashi-linux.git
cd nashi-linux
scripts/build-linux.sh
build/linux/Nashi/install.sh
```

### Hyprland

Lua ayar dosyana ekle (Hyprland 0.55 veya yenisi):

```lua
hl.bind("SUPER + SPACE", hl.dsp.exec_cmd("nashi press gesture"), { description = "Nashi wheel" })
hl.on("hyprland.start", function() hl.exec_cmd("nashi --background") end)
```

Nashi pencere kurallarını kendisi ekler. Nashi'den önce açılmış Dolphin penceresini kapatıp yeniden aç.

## Emeği geçenler

- **[Nashi](https://github.com/orkunisitmak/nashi-app)**, Orkun Işıtmak ve katkı verenler: uygulama, motor, tasarım ve çizimler. macOS ve Windows için asıl projeyi kullan.
- **[Oktay Yavuz](https://github.com/oktayyavuz)** bu fork'un temelindeki Linux uygulamasını yazdı ([PR #782](https://github.com/orkunisitmak/nashi-app/pull/782)). Bütün commit geçmişi korunuyor.
- **[Erdemina](https://github.com/Erdemina)**: Hyprland desteği, dosyanın üzerine gelerek kullanma, Masaüstü teması ve bu fork'un bakımı.
- Çark fikri [Tangerine](https://tangerineformac.com/) uygulamasından esinlendi.

[MIT lisansı](LICENSE). İçindeki bileşenlerin [kendi lisansları](Resources/THIRD-PARTY-NOTICES.txt) geçerlidir.
