# Monitor Tools

Windows için monitör kontrol uygulaması. Bağlı monitörlerin giriş kaynağını, parlaklık / kontrast / ses ve renk
ayarlarını (DDC/CI) ve Windows ekran ayarlarını (çözünürlük, yenileme hızı, yön, ölçek, HDR) tek yerden yönetir.

## Özellikler

- **Monitör kartları:** parlaklık, kontrast, ses, giriş kaynağı, renk profili, RGB kazanç, siyah seviyesi,
  görüntü modu, OSD dili, güç modu ve sıfırlama. Kartta yalnızca monitörün desteklediği kontroller görünür.
- **Ekran ayarları:** çözünürlük, Hz, yön, ölçek (%), HDR ve SDR içerik parlaklığı, birincil ekran, ekranı ayırma,
  Genişlet / Çoğalt (Win+P). Riskli değişikliklerden sonra 15 saniyelik geri alma onayı.
- **Tüm monitörler:** parlaklığı birlikte ayarlayan ortak kaydırıcı.
- **Profiller:** tüm monitörlerin ayarlarını kaydedip tek tıkla uygulama.
- **Tepsi:** pencere kapatılınca tepside çalışır; simgeye tıklayınca parlaklık ve profil paneli açılır.
- **Kısayol tuşları:** genel kısayollar (parlaklık, kontrast, profil, sonraki giriş, ekranları kapat…).
- **Otomasyon:** saate ya da gün doğumu / batımına göre zamanlama; uygulamaya göre profil (program açılınca
  uygula, kapanınca geri dön).
- **Başlangıç:** Windows ile başlatma, açılışta son ayarları geri yükleme, monitör takılınca otomatik yeniden tarama.
- **Gelişmiş:** tüm VCP kodları (00–FF), model bazında tarama önbelleği, JSON dışa aktarma, kodları karta
  “özel kontrol” olarak sabitleme, tehlikeli kodlarda onay, menü ayarının kodunu bulma (kaydet / karşılaştır).
- **Komut satırı:** `MonitorTools.exe -m 2 -i hdmi1`, `-b +10`, `-p "Gece"`, `--list`, `--help`.
- **Görünüm:** koyu / açık / sistem teması, Türkçe ve İngilizce arayüz.
- **Güncelleme:** GitHub Releases üzerinden; boyut ve SHA-256 doğrulaması, private depo için şifreli erişim belirteci.

## Derleme

Gereksinim: .NET 10 SDK, Windows 10/11.

```powershell
dotnet build MonitorTools.sln
dotnet test MonitorTools.sln
./build/publish.ps1 -Version 2.0.0   # artifacts/MonitorTools-win-x64.exe (tek dosya, çalışma zamanı içinde)
```

## Sürüm yayınlama

GitHub › Actions › **Release** › *Run workflow* ile sürüm numarasını girin. İş akışı testleri çalıştırır,
`MonitorTools-win-x64.exe` dosyasını üretir ve `v<sürüm>` etiketli bir GitHub Release oluşturur. Uygulamanın
güncelleyicisi bu dosyayı indirir. `src/MonitorTools/MonitorTools.csproj` içindeki `<Version>` değerini de
güncellemeyi unutmayın (iş akışı `-p:Version` ile de geçer).

Depo private olduğu sürece uygulama içi güncelleme için Ayarlar › Güncellemeler bölümüne, yalnızca bu depoya
**Contents: Read-only** izni olan ince ayarlı (fine-grained) bir GitHub belirteci girilmelidir.

## Proje yapısı

```
src/MonitorTools/          WPF uygulaması
  Localization/            Türkçe / İngilizce metinler ({l:T Anahtar})
  Themes/                  Renk belirteçleri (koyu/açık) ve kontrol stilleri
  Services/                DDC/CI, Windows ekran ayarları, profiller, zamanlama, güncelleme, CLI
  ViewModels/  Views/      MVVM katmanı
  Licenses/                Exe'ye gömülen lisans metinleri
tests/MonitorTools.Tests/  xUnit testleri
docs/DESIGN.md             Tasarım sistemi notları
```

## Lisans

[Apache License 2.0](LICENSE). Üçüncü taraf bileşenler için [NOTICE](NOTICE) dosyasına ya da uygulamadaki
Hakkında › Üçüncü taraf lisansları sekmesine bakın.
