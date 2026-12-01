# Tasarım sistemi

`ui-ux-pro-max` tasarım sistemi aracıyla (ürün: masaüstü donanım kontrol aracı; dikey yoğunluk 7, hareket 3,
çeşitlilik 3) belirlenen yön, WPF'e uyarlandı.

## Yön

- **Stil:** Minimalism & Swiss Style — sade, işlevsel, ızgaraya dayalı, yüksek kontrast.
- **Yerleşim:** sol kenar çubuğu (DockPanel) + sayfa içeriği. Monitör kartlarında sık kullanılan kontroller
  (parlaklık, kontrast, ses, giriş) her zaman görünür; Ekran / Renk / Güç / Gelişmiş bölümleri aşamalı açılır.
- **Hareket:** yalnızca anlam taşıyan kısa geçişler (150–180 ms): düğme üzerine gelme, açılır bölüm oku,
  lisans modalının girişi. Windows'ta "animasyonları göster" kapalıysa modal animasyonu atlanır.
- **Yazı tipi:** araç önerisi Inter idi; yerel bir Windows aracı olduğu ve fazladan yazı tipi dağıtmamak için
  Segoe UI Variable (Text / Display) kullanıldı, sayısal değerler Cascadia Mono. En küçük metin 12 px.

## Renk belirteçleri

Tüm kontroller renkleri `DynamicResource` ile alır; `ThemeManager` `Colors.Dark.xaml` ↔ `Colors.Light.xaml`
sözlüğünü değiştirerek temayı çalışma anında uygular.

| Belirteç | Koyu | Açık |
|---|---|---|
| WindowBrush | #020617 | #F8FAFC |
| CardBrush | #0E1223 | #FFFFFF |
| ControlBrush | #1A1E2F | #F1F5F9 |
| InputBrush | #0B0F1E | #FFFFFF |
| BorderBrush / Strong | #1E293B / #334155 | #E2E8F0 / #CBD5E1 |
| TextBrush | #F8FAFC | #0F172A |
| MutedTextBrush | #94A3B8 | #475569 |
| AccentBrush | #22C55E | #15803D |
| OnAccentBrush | #0F172A | #FFFFFF |
| ErrorBrush | #F87171 | #DC2626 |
| FocusBrush | #F8FAFC | #0F172A |

Metin renkleri kart zemininde en az 4.5:1 kontrast verecek şekilde seçildi; vurgu yeşili açık temada metin
için koyulaştırıldı.

## Erişilebilirlik

- Her etkileşimli öğe klavyeyle ulaşılabilir; odak halkası 2 px, `FocusBrush`.
- Simge düğmelerinde `AutomationProperties.Name` ve araç ipucu var.
- Durum satırları `LiveSetting=Polite` ile ekran okuyuculara duyurulur.
- Lisans modalında odak modalın içine taşınır, Tab modal içinde döner, Esc ya da arka plana tıklama kapatır.
- Yıkıcı onaylarda (sıfırlama, güç, ekranı ayırma) Enter varsayılan olarak "Vazgeç"e basar.
