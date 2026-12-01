using MonitorTools.Localization;

namespace MonitorTools;

/// <summary>Hakkında penceresindeki bir madde: işaret ("1." ya da "•") ve metin.</summary>
public sealed record HelpItem(string Marker, string Text);

/// <summary>Başlık, isteğe bağlı giriş cümlesi ve maddelerden oluşan bölüm.</summary>
public sealed record HelpSection(string Title, string? Intro, IReadOnlyList<HelpItem> Items);

/// <summary>Hakkında penceresinin "Kullanım" ve "İpuçları ve sınırlar" sekmeleri (Türkçe / İngilizce).</summary>
public static class AboutContent
{
    private static HelpSection Steps(string title, string? intro, params string[] items) =>
        new(title, intro, items.Select((text, i) => new HelpItem($"{i + 1}.", text)).ToArray());

    private static HelpSection Bullets(string title, string? intro, params string[] items) =>
        new(title, intro, items.Select(text => new HelpItem("•", text)).ToArray());

    public static IReadOnlyList<HelpSection> Usage => Loc.Instance.IsEnglish ? UsageEn : UsageTr;

    public static IReadOnlyList<HelpSection> Tips => Loc.Instance.IsEnglish ? TipsEn : TipsTr;

    // ───────────────────────────── Türkçe ─────────────────────────────

    private static readonly IReadOnlyList<HelpSection> UsageTr =
    [
        Steps("Başlarken", null,
            "Uygulamayı açın. Bağlı tüm monitörler taranır ve “Monitörler” sayfasında her biri için bir kart oluşturulur.",
            "Kart başlığında monitörün adı, çözünürlüğü, Windows ekran adı (DISPLAY1…) ve varsa toplam kullanım süresi yazar.",
            "Kartın altındaki durum satırı son işlemi gösterir: yeşil nokta başarılı, mavi okunuyor, kırmızı hata demektir.",
            "Monitör takıp çıkardığınızda liste kendiliğinden yenilenir (Ayarlar’dan kapatılabilir). Tek bir kartı yeniden okumak için kartın sağ üstündeki yenile düğmesini kullanın."),

        Steps("Parlaklık, kontrast, ses ve giriş", null,
            "Kaydırıcıları sürükleyin ya da çubuğa tıklayın. Klavyede ok tuşları 1’er, Page Up / Page Down 10’ar adım değiştirir.",
            "Değer, sürüklemeyi bıraktıktan kısa bir süre sonra monitöre gönderilir.",
            "Birden fazla monitör varsa sayfanın üstündeki “Tüm monitörler” kaydırıcısı hepsinin parlaklığını birlikte ayarlar.",
            "“Giriş kaynağı” bölümünde etkin port işaretlidir; başka bir porta tıklayınca monitör o girişe geçer."),

        Steps("Ekran bölümü (Windows ayarları)", null,
            "Çözünürlük, yenileme hızı, yön (yatay / dikey / ters), ölçek (%) ve HDR buradan değişir. Bu ayarlar DDC/CI desteklemeyen ekranlarda da çalışır.",
            "Çözünürlük, yenileme hızı, yön ve ekranı ayırma değişikliklerinden sonra 15 saniyelik bir onay penceresi açılır; onaylamazsanız eski ayara dönülür.",
            "HDR açıkken “SDR içerik parlaklığı” kaydırıcısı görünür.",
            "“Birincil yap” ekranı ana ekran yapar; “Ekranı ayır” onu masaüstünden çıkarır. Üstteki “Genişlet” / “Çoğalt” düğmeleri Win+P ile aynı işi yapar."),

        Steps("Profiller", null,
            "Ayarları istediğiniz gibi yapın ve “Profil olarak kaydet”e basın. Profil tüm monitörlerin parlaklığını, kontrastını, sesini, renk profilini, girişini ve ekran modunu saklar.",
            "“Profiller” sayfasında “Uygula” ile profili geri yükleyin. Ekran modunun da uygulanması için karttaki anahtarı açın.",
            "Profiller tepsi panelinden, kısayol tuşlarından, zamanlamadan ve uygulama kurallarından da uygulanabilir."),

        Steps("Otomasyon", null,
            "Zamanlama: belirli bir saatte ya da gün doğumu / batımında parlaklığı değiştirir veya profil uygular. Konumu (enlem / boylam) girin; bugünkü saatler hemen altta görünür.",
            "Uygulama kuralları: listedeki program (ör. “eldenring”) çalışmaya başlayınca seçilen profil uygulanır, kapanınca önceki ayarlara dönülür.",
            "Kısayol tuşları: kutuya tıklayıp tuş birleşimine basın. Varsayılanlar: Ctrl+Alt+↑ / ↓ parlaklık, Ctrl+Alt+M pencereyi göster/gizle. Başka bir uygulama aynı birleşimi kullanıyorsa uyarı çıkar."),

        Steps("Tepsi ve başlangıç", null,
            "Pencereyi kapattığınızda uygulama bildirim alanında çalışmaya devam eder (Ayarlar’dan değiştirilebilir).",
            "Tepsi simgesine tıklayınca açılan panelden her monitörün parlaklığını ve profilleri değiştirebilirsiniz; çift tıklama ana pencereyi açar.",
            "“Windows ile başlat” açıkken uygulama oturum açıldığında tepside başlar. “Açılışta son ayarları geri yükle” her açılışta parlaklık / kontrast / ses / renk profilini monitöre yeniden yazar."),

        Steps("Renk, güç ve sıfırlama", null,
            "“Renk” bölümünde renk profili, kırmızı / yeşil / mavi kazançları, siyah seviyeleri, görüntü modu ve OSD dili bulunur. Kazançlar çoğu monitörde yalnızca “Kullanıcı” profilinde etkilidir.",
            "“Güç ve sıfırlama” bölümünden monitörü uykuya alabilir ya da ayarlarını sıfırlayabilirsiniz; her ikisi de onay ister."),

        Steps("Gelişmiş: tüm VCP kodları", null,
            "“Gelişmiş” bölümünü açın. İlk açılışta 00–FF aralığı taranır (yaklaşık 25 saniye); bulunan kodlar model bazında saklanır ve sonraki açılışlarda tarama atlanır.",
            "Bir koda değer yazmak için satırdaki kutuya değeri yazıp “Yaz”a ya da Enter’a basın (ondalık 15 ya da onaltılık 0x0F).",
            "Tehlikeli kodlar (sıfırlama, güç, giriş…) uyarı simgesiyle işaretlidir ve yazmadan önce onay ister.",
            "Satırdaki raptiye düğmesi kodu, sizin verdiğiniz adla kartın “Özel kontroller” bölümüne ekler.",
            "Dışa aktar düğmesi monitör bilgisini, yetenek listesini ve tüm kodları JSON dosyasına kaydeder."),

        Steps("Bir menü ayarının kodunu bulma",
            "Overdrive, mavi ışık filtresi, keskinlik gibi bir ayar kartta yoksa belgelenmemiş bir kodun arkasında olabilir:",
            "“Ayar kodu bul” kutusunda “Durumu kaydet”e basın ve taramanın bitmesini bekleyin.",
            "Monitörün kendi menüsünden yalnızca TEK bir ayarı değiştirin ve menüyü kapatın.",
            "“Karşılaştır”a basın. Değeri değişen kodlar listelenir; raptiye ile karta ekleyebilirsiniz.",
            "Hiçbir satır çıkmazsa o ayar DDC/CI üzerinden sunulmuyor demektir."),

        Steps("Güncellemeler", null,
            "Ayarlar › Güncellemeler bölümünde “Şimdi denetle” GitHub’daki son sürümü sorgular; yeni sürüm varsa “Güncellemeyi yükle” indirir, doğrular ve uygulamayı yeniden başlatır.",
            "Depo özel (private) ise yalnızca okuma izinli bir GitHub erişim belirteci girin; belirteç Windows hesabınıza bağlı olarak şifrelenir."),
    ];

    private static readonly IReadOnlyList<HelpSection> TipsTr =
    [
        Bullets("Erişilemeyen ayarlar",
            "Uygulama yalnızca monitörün DDC/CI üzerinden yayınladığı ayarlara erişebilir.",
            "Nişangâh, sayaç gibi ekran üstü oyun araçları monitörün kendi çizdiği katmanlardır; genellikle kontrol edilemez.",
            "FreeSync / G-Sync çoğunlukla monitör tarafında kod olarak sunulmaz.",
            "Hoparlörü olan her monitör ses kodunu (62) yayınlamaz."),

        Bullets("Belgelenmemiş kodlara yazarken", null,
            "“Bilinmeyen” ve “Üreticiye özel” kodlara yazmadan önce mevcut değeri not edin.",
            "Rastgele değer denemek monitörü beklenmedik bir duruma (ör. servis moduna) sokabilir.",
            "Analog (VGA) kodları — 0E, 1E, 20, 30, 3E — dijital girişte etkisizdir.",
            "“Ayar kodu bul” yalnızca okuma yapar."),

        Bullets("Güç modu", null,
            "“Kapalı (tam)” moduna alınan bazı monitörler DDC/CI komutlarını dinlemeyi bırakır; geri açmak için güç düğmesi gerekebilir.",
            "“Tüm ekranları kapat” kısayolu Windows güç yönetimini kullanır; fare ya da klavye ekranları geri açar."),

        Bullets("Ölçek, SDR parlaklığı ve birincil ekran", null,
            "Ölçek ve SDR içerik parlaklığı, Windows Ayarlar’ın kullandığı belgelenmemiş arabirimlerle değiştirilir; bazı sürücülerde çalışmayabilir.",
            "Birincil ya da tek ekran masaüstünden ayrılamaz. Ayrılan ekranı geri getirmek için “Genişlet”e basın."),

        Bullets("Monitör görünmüyor ya da yanıt vermiyorsa", null,
            "Monitörün menüsünde DDC/CI seçeneğinin açık olduğunu kontrol edin.",
            "Dizüstü bilgisayarların dahili ekranları, çoğu televizyon ve bazı dock, KVM ya da USB ekran adaptörleri DDC/CI taşımaz."),

        Bullets("Komut satırı", null,
            "MonitorTools.exe --help tüm seçenekleri listeler. Örnek: “MonitorTools.exe -m 2 -i hdmi1” ikinci monitörü HDMI 1’e geçirir; “-b +10” parlaklığı artırır; “-p Gece” profili uygular.",
            "Komut satırı arayüz açmaz; çıkış kodu 0 başarılı demektir."),

        Bullets("Tanılama", null,
            "Ayarlar ve profiller %AppData%\\MonitorTools\\settings.json dosyasındadır.",
            "Beklenmeyen hatalar %LocalAppData%\\MonitorTools\\error.log dosyasına yazılır.",
            "MONITORTOOLS_LOG ortam değişkenine bir dosya yolu verirseniz monitöre giden her yazma o dosyaya kaydedilir."),
    ];

    // ───────────────────────────── English ─────────────────────────────

    private static readonly IReadOnlyList<HelpSection> UsageEn =
    [
        Steps("Getting started", null,
            "Open the app. All connected monitors are scanned and each one gets its own card on the “Monitors” page.",
            "The card header shows the monitor name, resolution, Windows display name (DISPLAY1…) and total usage time when available.",
            "The status line at the bottom of a card shows the last action: green means success, blue reading, red an error.",
            "The list refreshes automatically when you plug or unplug a monitor (can be turned off in Settings). Use the refresh button on a card to re-read just that monitor."),

        Steps("Brightness, contrast, volume and input", null,
            "Drag a slider or click on the track. Arrow keys change the value by 1, Page Up / Page Down by 10.",
            "The value is sent to the monitor shortly after you stop dragging.",
            "With more than one monitor, the “All monitors” slider at the top changes the brightness of all of them together.",
            "The active port is marked under “Input source”; click another port to switch the monitor to it."),

        Steps("Display section (Windows settings)", null,
            "Resolution, refresh rate, orientation (landscape / portrait / flipped), scale (%) and HDR are changed here. These work even on displays without DDC/CI.",
            "After changing resolution, refresh rate, orientation or detaching a display, a 15-second confirmation appears; if you don’t confirm, the previous setting is restored.",
            "While HDR is on, an “SDR content brightness” slider appears.",
            "“Make primary” makes the display the main one; “Detach display” removes it from the desktop. The “Extend” / “Duplicate” buttons at the top do the same as Win+P."),

        Steps("Profiles", null,
            "Set everything up the way you like and press “Save as profile”. A profile stores brightness, contrast, volume, color preset, input and display mode for every monitor.",
            "On the “Profiles” page press “Apply” to restore it. Turn on the switch on the card to also apply the display mode.",
            "Profiles can also be applied from the tray panel, hotkeys, the schedule and app rules."),

        Steps("Automation", null,
            "Schedule: changes brightness or applies a profile at a set time or at sunrise / sunset. Enter your location (latitude / longitude); today’s times are shown right below.",
            "App rules: when a listed program (e.g. “eldenring”) starts, the chosen profile is applied; when it exits, the previous settings return.",
            "Hotkeys: click the box and press a key combination. Defaults: Ctrl+Alt+↑ / ↓ brightness, Ctrl+Alt+M show/hide window. A warning appears if another app already uses the combination."),

        Steps("Tray and startup", null,
            "When you close the window the app keeps running in the notification area (can be changed in Settings).",
            "Click the tray icon for a quick panel with each monitor’s brightness and your profiles; double-click opens the main window.",
            "With “Start with Windows” on, the app starts in the tray when you sign in. “Restore last settings on startup” rewrites brightness / contrast / volume / color preset to the monitors on every start."),

        Steps("Color, power and reset", null,
            "The “Color” section holds the color preset, red / green / blue gains, black levels, picture mode and OSD language. On most monitors gains only take effect in a “User” preset.",
            "From “Power and reset” you can put the monitor to sleep or reset its settings; both ask for confirmation."),

        Steps("Advanced: all VCP codes", null,
            "Open the “Advanced” section. The first time, the whole 00–FF range is scanned (about 25 seconds); the codes found are cached per model and later openings skip the scan.",
            "To write a code, type the value in its row and press “Write” or Enter (decimal 15 or hexadecimal 0x0F).",
            "Dangerous codes (reset, power, input…) are marked with a warning icon and ask for confirmation before writing.",
            "The pin button in a row adds the code, under a name you choose, to the card’s “Custom controls” section.",
            "The export button saves the monitor info, capabilities string and all codes to a JSON file."),

        Steps("Finding the code of a menu setting",
            "If a setting such as overdrive, blue-light filter or sharpness isn’t on the card, it may be behind an undocumented code:",
            "In the “Find setting code” box press “Save state” and wait for the scan to finish.",
            "Change exactly ONE setting from the monitor’s own menu and close the menu.",
            "Press “Compare”. Codes whose values changed are listed; pin them to the card.",
            "If nothing is listed, that setting is not exposed over DDC/CI."),

        Steps("Updates", null,
            "In Settings › Updates, “Check now” queries the latest release on GitHub; if there is a newer one, “Install update” downloads it, verifies it and restarts the app.",
            "If the repository is private, enter a read-only GitHub access token; it is encrypted to your Windows account."),
    ];

    private static readonly IReadOnlyList<HelpSection> TipsEn =
    [
        Bullets("Settings that can’t be reached",
            "The app can only reach settings the monitor exposes over DDC/CI.",
            "On-screen gaming aids such as crosshairs and timers are layers drawn by the monitor itself and usually can’t be controlled.",
            "FreeSync / G-Sync is rarely exposed as a monitor code.",
            "Not every monitor with speakers exposes the volume code (62)."),

        Bullets("Writing undocumented codes", null,
            "Note the current value before writing to “Unknown” or “Manufacturer specific” codes.",
            "Trying random values can put the monitor into an unexpected state (e.g. service mode).",
            "Analog (VGA) codes — 0E, 1E, 20, 30, 3E — have no effect on digital inputs.",
            "“Find setting code” only reads."),

        Bullets("Power mode", null,
            "Some monitors stop listening to DDC/CI in “Off (hard)” mode; you may need the power button to turn them back on.",
            "The “Turn off all displays” hotkey uses Windows power management; moving the mouse or pressing a key turns the displays back on."),

        Bullets("Scale, SDR brightness and primary display", null,
            "Scale and SDR content brightness are changed through the undocumented interfaces Windows Settings uses; they may not work with some drivers.",
            "The primary or only display can’t be detached. Press “Extend” to bring back a detached display."),

        Bullets("Monitor missing or not responding", null,
            "Make sure DDC/CI is enabled in the monitor’s menu.",
            "Built-in laptop panels, most TVs and some docks, KVMs and USB display adapters don’t carry DDC/CI."),

        Bullets("Command line", null,
            "MonitorTools.exe --help lists all options. Example: “MonitorTools.exe -m 2 -i hdmi1” switches the second monitor to HDMI 1; “-b +10” raises brightness; “-p Night” applies a profile.",
            "The command line does not open the UI; exit code 0 means success."),

        Bullets("Diagnostics", null,
            "Settings and profiles are stored in %AppData%\\MonitorTools\\settings.json.",
            "Unexpected errors are written to %LocalAppData%\\MonitorTools\\error.log.",
            "Set the MONITORTOOLS_LOG environment variable to a file path to log every write sent to a monitor."),
    ];
}
