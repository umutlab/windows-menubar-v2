# Windows MenuBar v2

![.NET](https://img.shields.io/badge/.NET-10.0-512BD4?logo=dotnet&logoColor=white)
![Platform](https://img.shields.io/badge/Windows-10%20%2F%2011-0078D4?logo=windows&logoColor=white)
![License](https://img.shields.io/badge/License-MPL--2.0-brightgreen)

Windows'a macOS tarzı bir üst menü çubuğu ekler: saat ve takvim, hava durumu, ağ, ses, medya kontrolü ve temalar.

> Bu depo, [06eren/windows-menubar-v2](https://github.com/06eren/windows-menubar-v2) projesinin güvenlik ve hata düzeltmeleri içeren bir forkudur.

![Menü çubuğu, koyu tema](docs/images/bar.png)

![Menü çubuğu, Ocean teması](docs/images/bar-ocean.png)

![Menü çubuğu, Aurora teması](docs/images/bar-aurora.png)

## Ekran görüntüleri

| Takvim | Görünüm ayarları | Davranış ayarları |
|:---:|:---:|:---:|
| ![Takvim paneli](docs/images/takvim.png) | ![Tema, saydamlık, yükseklik ve konum ayarları](docs/images/ayarlar.png) | ![Gösterge, monitör ve şarkı sözü ayarları](docs/images/ayarlar-davranis.png) |

Görseller, medya kontrolü kapatılarak ve örnek konum (Ankara) seçilerek alınmıştır.

## Özellikler

- **Saat ve takvim:** 12/24 saat, Türkçe tarih, resmi tatiller
- **Hava durumu:** il/ilçe seçimi, Open-Meteo verisi
- **Ağ:** Wi-Fi listesi, bağlanma ve unutma, Ethernet ve VPN durumu
- **Ses:** seviye göstergesi, bar üzerinde fare tekerleğiyle ayarlama, varsayılan çıkış cihazını izleme
- **Donanım:** pil, parlaklık (destekleyen cihazlarda), mikrofon ve kamera göstergesi, eşleştirilmiş Bluetooth cihazları
- **Medya:** Spotify, tarayıcı ve diğer oynatıcıları kontrol etme, isteğe bağlı şarkı sözleri
- **Temalar:** hazır renkler, animasyonlu Aurora / Sunset / Ocean / Rüzgar, duvar kağıdı rengi, özel HEX, zamanlı tema
- **Davranış:** tam ekranda gizlenme, otomatik gizlenme, çoklu monitör, Windows ile başlatma
- **Kısayollar:** boş alana çift tık tüm pencereleri küçültür; sağ tık menüsünden ayarlar açılır

## Kurulum

### Hazır paket

1. [Releases](https://github.com/umutlab/windows-menubar-v2/releases/latest) sayfasından `WindowsMenuBar-…-win-x64.zip` dosyasını indirin.
2. Zip'i bir klasöre çıkarın ve `Windows-10-MenuBar.exe` dosyasını çalıştırın. .NET kurmanız gerekmez.

Dosya dijital olarak imzalı olmadığı için Windows SmartScreen uyarı gösterebilir.

Gereksinim: Windows 10 (19041+) veya Windows 11, 64 bit.

### Kaynaktan derleme

[.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) gerekir.

```powershell
git clone https://github.com/umutlab/windows-menubar-v2.git
cd windows-menubar-v2
dotnet run --project Windows-10-MenuBar -c Release
```

Testler:

```powershell
dotnet test Windows-10-MenuBar.slnx
```

## Kullanım

1. Ayarları açın: bar'a sağ tıklayın ya da sistem tepsisindeki simgeyi kullanın.
2. **Hava Durumu Konumu** altından ilinizi seçin.
3. **Görünüm** altından tema, saydamlık ve bar yüksekliğini ayarlayın.

Açık (şifresiz) Wi-Fi ağlarına bağlanmak için ikinci tıkla onay istenir.

## Gizlilik

Uygulama şu dış servislere bağlanır:

- **Hava durumu:** il seçilmemişse genel IP adresiniz konum bulmak için `ipwho.is` servisine gider. İl seçerseniz bu istek yapılmaz; seçilen yer `nominatim.openstreetmap.org` üzerinde aranır. Hava verisi `api.open-meteo.com` adresinden alınır.
- **Şarkı sözleri (varsayılan olarak kapalı):** açarsanız çalan parçanın sanatçı ve adı (tarayıcı videoları dahil) `lrclib.net` ve `genius.com` adreslerine gönderilir.

Ayarlar ve hata kayıtları yalnızca bilgisayarınızda, `%APPDATA%\Windows10MenuBar` klasöründe tutulur.

## Bu forkta düzeltilenler

- Depodaki imzasız kurulum dosyası kaldırıldı.
- Uydurma metin döndürebilen şarkı sözü kaynağı kaldırıldı.
- Açık ağlara tek tıkla bağlanma engellendi.
- Monitör takıp çıkarınca bar'ın kaybolması, ayarların kaydedilmemesi ve sessizce yutulan hatalar giderildi.
- WPF-UI 4.3 ve NAudio 3.3 sürümlerine geçildi, birim testleri eklendi.

## Teknolojiler

C#, .NET 10, WPF, [WPF-UI](https://github.com/lepoco/wpfui), [CommunityToolkit.Mvvm](https://github.com/CommunityToolkit/dotnet), [NAudio](https://github.com/naudio/NAudio)

## Planlanan özellikler

- [ ] Mikrofon susturma düğmesi ve ses çıkışı değiştirici
- [ ] CPU / RAM / ağ hızı göstergesi
- [ ] Pano geçmişi
- [ ] Pomodoro zamanlayıcı
- [ ] İngilizce dil desteği

## Lisans

[Mozilla Public License 2.0](LICENSE)

Özgün proje: [Eren Arif Kargalıoğlu](https://github.com/06eren)
