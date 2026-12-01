namespace MonitorTools;

/// <summary>Hakkında penceresindeki bir madde: işaret ("1." ya da "•") ve metin.</summary>
public sealed record HelpItem(string Marker, string Text);

/// <summary>Başlık, isteğe bağlı giriş cümlesi ve maddelerden oluşan bölüm.</summary>
public sealed record HelpSection(string Title, string? Intro, IReadOnlyList<HelpItem> Items);

/// <summary>Hakkında penceresinin "Kullanım" ve "İpuçları ve sınırlar" sekmelerinin metni.</summary>
public static class AboutContent
{
    private static HelpSection Steps(string title, string? intro, params string[] items) =>
        new(title, intro, items.Select((text, i) => new HelpItem($"{i + 1}.", text)).ToArray());

    private static HelpSection Bullets(string title, string? intro, params string[] items) =>
        new(title, intro, items.Select(text => new HelpItem("•", text)).ToArray());

    public static IReadOnlyList<HelpSection> Usage { get; } =
    [
        Steps("Başlarken", null,
            "Uygulamayı açın. Bağlı tüm monitörler taranır ve her monitör için ayrı bir kart oluşturulur.",
            "Kart başlığında monitörün adı, Windows ekran numarası (DISPLAY1, DISPLAY2…), çözünürlüğü ve varsa toplam kullanım süresi yazar.",
            "Kartın altındaki durum satırı son işlemi gösterir: yeşil nokta başarılı, mavi okunuyor, kırmızı hata demektir.",
            "Bir kartta yaptığınız değişiklik yalnızca o monitöre gider; diğer monitörler etkilenmez.",
            "Monitör takıp çıkardıysanız sağ üstteki “Yeniden tara”ya basın. Tek bir monitörün değerlerini yeniden okumak için kartın sağ üstündeki yenile düğmesini kullanın."),

        Steps("Giriş kaynağını değiştirme", null,
            "“GİRİŞ KAYNAĞI” bölümünde monitörün bildirdiği portlar düğme olarak listelenir; mavi çerçeveli olan şu an etkin giriştir.",
            "Geçmek istediğiniz porta tıklayın. Monitör birkaç saniye içinde o girişe geçer.",
            "Bu bilgisayarın bağlı olmadığı bir porta geçerseniz görüntü gider. Monitör çoğu zaman komut almaya devam eder; aynı karttan eski girişe tıklayarak geri dönebilirsiniz."),

        Steps("Çözünürlük, yenileme hızı ve HDR", null,
            "“EKRAN MODU” bölümündeki ilk listeden çözünürlüğü, ikinci listeden yenileme hızını (Hz) seçin. Listelerde yalnızca o monitörün desteklediği modlar yer alır.",
            "Çözünürlük değiştiğinde mevcut yenileme hızı yeni çözünürlükte de varsa korunur, yoksa en yükseği seçilir.",
            "Seçim hemen uygulanır ve 15 saniyelik bir onay penceresi açılır. “Değişikliği koru”ya basmazsanız (örneğin ekran görüntü vermiyorsa) önceki moda kendiliğinden dönülür.",
            "Monitör HDR destekliyorsa aynı bölümde bir HDR anahtarı görünür; açıp kapatmak Windows’un HDR ayarını değiştirir.",
            "Bu ayarlar monitöre değil Windows’a aittir; DDC/CI desteklemeyen ekranlarda da çalışır."),

        Steps("Parlaklık, kontrast ve ses", null,
            "“GÖRÜNTÜ VE SES” bölümündeki kaydırıcıları sürükleyin ya da çubuğun üzerinde bir noktaya tıklayın.",
            "Klavyeyle ayarlamak için kaydırıcıya odaklanıp ok tuşlarını (1’er) veya Page Up / Page Down tuşlarını (10’ar) kullanın.",
            "Değer, sürüklemeyi bıraktıktan kısa bir süre sonra monitöre gönderilir; sürüklerken ara değerler gönderilmez.",
            "Ses kaydırıcısı yalnızca ses kodunu yayınlayan monitörlerde görünür."),

        Steps("Renk ayarları", null,
            "“RENK PROFİLİ” listesinden bir ön ayar seçin (6500 K, 9300 K, Kullanıcı 1…).",
            "“RENK AYARI” bölümündeki kırmızı, yeşil, mavi kazanç kaydırıcılarıyla renk dengesini ayarlayın. Çoğu monitörde kazançlar yalnızca “Kullanıcı” profilinde etkilidir.",
            "“SİYAH SEVİYESİ” kaydırıcıları koyu tonların rengini ayarlar.",
            "Varsa “Sıcaklık” kaydırıcısı renk sıcaklığını adım adım değiştirir."),

        Steps("Görüntü modu, OSD dili ve güç", null,
            "“GÖRÜNTÜ MODU” listesinden hazır modlardan birini seçin (Standart, Film, Oyun…).",
            "“OSD DİLİ” listesi monitör menüsünün dilini değiştirir.",
            "“GÜÇ” bölümünden monitörü uyku ya da kapalı moduna alabilirsiniz; kapatan modlar onay ister.",
            "Bu bölümler yalnızca monitör ilgili seçenekleri bildiriyorsa görünür."),

        Steps("Sıfırlama", null,
            "“SIFIRLAMA” bölümünde üç düğme vardır: yalnızca parlaklık/kontrast, yalnızca renk ayarları ve tüm fabrika ayarları.",
            "Her biri onay ister. Onayladıktan sonra monitörün yeni değerleri kendiliğinden yeniden okunur.",
            "“Fabrika ayarları” monitörün tüm ayarlarını siler ve geri alınamaz."),

        Steps("Gelişmiş panel: tüm VCP kodları", null,
            "Kartın altındaki “GELİŞMİŞ · TÜM VCP KODLARI” başlığına tıklayın.",
            "İlk açılışta 00–FF aralığının tamamı taranır (monitör başına yaklaşık 25 saniye). Kodlar bulundukça listeye eklenir; bu sırada kartın diğer kontrollerini kullanabilirsiniz.",
            "Her satırda kodun numarası, adı, “mevcut / maksimum” değeri ve varsa olası değerleri yazar.",
            "Bir koda değer yazmak için satırdaki kutuya değeri girip “Yaz”a ya da Enter’a basın. Değer ondalık (15) ya da onaltılık (0x0F) olabilir.",
            "“Yenile” listelenen kodların değerlerini yeniden okur; “Tam tara” taramayı baştan yapar.",
            "Listede olmayan bir kodu denemek için en alttaki “Özel kod” alanına kodu onaltılık olarak (ör. E1) yazıp “Oku”ya basın; değer yazmak onay ister."),

        Steps("Bir menü ayarının kodunu bulma",
            "Overdrive, mavi ışık filtresi, keskinlik ya da hoparlör sesi gibi bir ayar kartta görünmüyorsa belgelenmemiş bir kodun arkasında olabilir:",
            "Gelişmiş paneldeki “AYAR KODU BUL” kutusunda “Durumu kaydet”e basın ve taramanın bitmesini bekleyin.",
            "Monitörün kendi menüsünden yalnızca TEK bir ayarı değiştirin ve menüyü kapatın.",
            "“Karşılaştır”a basın. Değeri değişen kodlar yeşil satırlar olarak listelenir (ör. “FD  Üreticiye özel:  99 → 79”).",
            "Hiçbir satır çıkmazsa o ayar DDC/CI üzerinden sunulmuyor demektir.",
            "Her karşılaştırmadan sonra yeni durum kendiliğinden kaydedilir; sıradaki ayarı değiştirip doğrudan yeniden “Karşılaştır”a basabilirsiniz.",
            "Bulduğunuz kodu gelişmiş listedeki satırından ya da “Özel kod” alanından yazarak ayarı uygulamadan değiştirebilirsiniz."),
    ];

    public static IReadOnlyList<HelpSection> Tips { get; } =
    [
        Bullets("Erişilemeyen ayarlar",
            "Uygulama yalnızca monitörün DDC/CI üzerinden yayınladığı ayarlara erişebilir; menüdeki her ayar dışarı açılmış olmayabilir.",
            "Nişangâh, sayaç gibi ekran üstü oyun araçları monitörün kendi çizdiği katmanlardır; genellikle kontrol edilemez.",
            "FreeSync / G-Sync ve HDR çoğunlukla monitör tarafında kod olarak sunulmaz.",
            "Hoparlörü olan her monitör ses kodunu (62) yayınlamaz; yayınlamıyorsa ses kaydırıcısı görünmez."),

        Bullets("Belgelenmemiş kodlara yazarken", null,
            "“Bilinmeyen” ve “Üreticiye özel” kodlara değer yazmadan önce mevcut değeri not edin; geri almak için aynı değeri yeniden yazmanız gerekir.",
            "Rastgele değer denemek monitörü beklenmedik bir duruma (örneğin servis moduna) sokabilir.",
            "Gelişmiş listedeki satırlardan yazma onay istemez: 04 satırına 1 yazmak fabrika sıfırlaması yapar.",
            "Analog (VGA) kodları — 0E, 1E, 20, 30, 3E — dijital girişte etkisizdir.",
            "“Ayar kodu bul” yalnızca okuma yapar; monitöre hiçbir şey yazmaz."),

        Bullets("Güç modu", null,
            "“Kapalı (tam)” moduna alınan bazı monitörler DDC/CI komutlarını dinlemeyi bırakır; geri açmak için monitörün güç düğmesi gerekebilir.",
            "“Kapalı (uyku)” modundaki monitör çoğunlukla karttaki “Açık” düğmesiyle geri açılabilir."),

        Bullets("Monitör görünmüyor ya da yanıt vermiyorsa", null,
            "Monitörün menüsünde DDC/CI seçeneğinin açık olduğunu kontrol edin.",
            "Dizüstü bilgisayarların dahili ekranları, çoğu televizyon ve bazı dock, KVM ya da USB ekran adaptörleri DDC/CI taşımaz.",
            "Uygulama açıkken monitör takıp çıkardıysanız “Yeniden tara”ya basın; liste kendiliğinden güncellenmez."),

        Bullets("Etiketler hakkında", null,
            "Giriş ve mod adları MCCS standardına göre verilir. Üretici standarttan saparsa ad yanlış ya da genel (“Giriş 208” gibi) çıkabilir; düğme yine çalışır.",
            "Monitör yetenek listesi vermezse giriş ve renk profili için genel bir tahmin listesi gösterilir; bazı seçenekler o monitörde karşılıksız olabilir.",
            "Ekran çoğaltma (klon) modunda iki monitör aynı adla görünebilir."),

        Bullets("Tanılama", null,
            "MONITORTOOLS_LOG ortam değişkenine bir dosya yolu verirseniz monitöre giden her yazma o dosyaya kaydedilir."),
    ];
}
