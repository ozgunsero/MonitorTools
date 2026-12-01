namespace MonitorTools.Models;

/// <summary>Uygulamanın kullandığı MCCS VCP kodları ve değer adları.</summary>
public static class VcpCodes
{
    public const byte FactoryReset = 0x04;
    public const byte ResetLuminanceContrast = 0x05;
    public const byte ResetColor = 0x08;
    public const byte ColorTemperature = 0x0C;
    public const byte Brightness = 0x10;
    public const byte Contrast = 0x12;
    public const byte ColorPreset = 0x14;
    public const byte RedGain = 0x16;
    public const byte GreenGain = 0x18;
    public const byte BlueGain = 0x1A;
    public const byte InputSelect = 0x60;
    public const byte AudioVolume = 0x62;
    public const byte RedBlackLevel = 0x6C;
    public const byte GreenBlackLevel = 0x6E;
    public const byte BlueBlackLevel = 0x70;
    public const byte UsageTime = 0xC0;
    public const byte OsdLanguage = 0xCC;
    public const byte PowerMode = 0xD6;
    public const byte DisplayApplication = 0xDC;

    /// <summary>Gelişmiş panelde gösterilen MCCS kod adları.</summary>
    private static readonly Dictionary<byte, string> FeatureNames = new()
    {
        [0x02] = "Yeni kontrol değeri",
        [0x04] = "Fabrika ayarlarına dön",
        [0x05] = "Parlaklık/kontrastı sıfırla",
        [0x06] = "Geometriyi sıfırla",
        [0x08] = "Renk ayarlarını sıfırla",
        [0x0B] = "Renk sıcaklığı adımı",
        [0x0C] = "Renk sıcaklığı",
        [0x0E] = "Saat (analog)",
        [0x10] = "Parlaklık",
        [0x12] = "Kontrast",
        [0x14] = "Renk ön ayarı",
        [0x16] = "Kırmızı kazanç",
        [0x18] = "Yeşil kazanç",
        [0x1A] = "Mavi kazanç",
        [0x1E] = "Otomatik ayar",
        [0x20] = "Yatay konum",
        [0x30] = "Dikey konum",
        [0x3E] = "Saat fazı (analog)",
        [0x52] = "Etkin kontrol",
        [0x60] = "Giriş kaynağı",
        [0x62] = "Ses düzeyi",
        [0x6C] = "Kırmızı siyah seviyesi",
        [0x6E] = "Yeşil siyah seviyesi",
        [0x70] = "Mavi siyah seviyesi",
        [0x86] = "Ölçekleme",
        [0x87] = "Keskinlik",
        [0x8A] = "Renk doygunluğu",
        [0x8D] = "Sesi kapat",
        [0xAC] = "Yatay frekans",
        [0xAE] = "Dikey frekans",
        [0xB0] = "Ayarları kaydet / geri yükle",
        [0xB2] = "Alt piksel düzeni",
        [0xB4] = "Kaynak zamanlama modu",
        [0xB6] = "Panel teknolojisi",
        [0xC0] = "Kullanım süresi (saat)",
        [0xC6] = "Uygulama etkinleştirme anahtarı",
        [0xC8] = "Denetleyici kimliği",
        [0xC9] = "Firmware sürümü",
        [0xCA] = "OSD",
        [0xCC] = "OSD dili",
        [0xD6] = "Güç modu",
        [0xDC] = "Görüntü modu",
        [0xDF] = "VCP sürümü",
    };

    /// <summary>VCP 0xD6 — güç modu.</summary>
    private static readonly Dictionary<uint, string> PowerModeNames = new()
    {
        [0x01] = "Açık",
        [0x02] = "Bekleme",
        [0x03] = "Askıda",
        [0x04] = "Kapalı (uyku)",
        [0x05] = "Kapalı (tam)",
    };

    /// <summary>VCP 0xDC — görüntü modu (Display Application).</summary>
    private static readonly Dictionary<uint, string> DisplayApplicationNames = new()
    {
        [0x00] = "Standart",
        [0x01] = "Üretkenlik",
        [0x02] = "Karma",
        [0x03] = "Film",
        [0x04] = "Kullanıcı",
        [0x05] = "Oyun",
        [0x06] = "Spor",
        [0x07] = "Profesyonel",
        [0x08] = "Standart (düşük güç)",
        [0x09] = "Standart (orta güç)",
        [0x0A] = "Demo",
        [0xF0] = "Dinamik kontrast",
    };

    /// <summary>VCP 0xCC — OSD dili.</summary>
    private static readonly Dictionary<uint, string> OsdLanguageNames = new()
    {
        [0x01] = "Çince (Geleneksel)", [0x02] = "İngilizce", [0x03] = "Fransızca", [0x04] = "Almanca",
        [0x05] = "İtalyanca", [0x06] = "Japonca", [0x07] = "Korece", [0x08] = "Portekizce (Portekiz)",
        [0x09] = "Rusça", [0x0A] = "İspanyolca", [0x0B] = "İsveççe", [0x0C] = "Türkçe",
        [0x0D] = "Çince (Basitleştirilmiş)", [0x0E] = "Portekizce (Brezilya)", [0x0F] = "Arapça",
        [0x10] = "Bulgarca", [0x11] = "Hırvatça", [0x12] = "Çekçe", [0x13] = "Danca",
        [0x14] = "Felemenkçe", [0x15] = "Estonca", [0x16] = "Fince", [0x17] = "Yunanca",
        [0x18] = "İbranice", [0x19] = "Hintçe", [0x1A] = "Macarca", [0x1B] = "Letonca",
        [0x1C] = "Litvanca", [0x1D] = "Norveççe", [0x1E] = "Lehçe", [0x1F] = "Rumence",
        [0x20] = "Sırpça", [0x21] = "Slovakça", [0x22] = "Slovence", [0x23] = "Tayca",
        [0x24] = "Ukraynaca", [0x25] = "Vietnamca",
    };

    public static string GetFeatureName(byte code) =>
        FeatureNames.TryGetValue(code, out var name)
            ? name
            : code >= 0xE0 ? "Üreticiye özel" : "Bilinmeyen";

    public static string GetPowerModeName(uint value) =>
        PowerModeNames.TryGetValue(value, out var name) ? name : $"Mod {value}";

    public static string GetDisplayApplicationName(uint value) =>
        DisplayApplicationNames.TryGetValue(value, out var name) ? name : $"Mod {value}";

    public static string GetOsdLanguageName(uint value) =>
        OsdLanguageNames.TryGetValue(value, out var name) ? name : $"Dil {value}";

    /// <summary>"15", "0x0F" veya "0Fh" biçimindeki metni sayıya çevirir.</summary>
    public static bool TryParseNumber(string? text, out uint value)
    {
        value = 0;
        text = text?.Trim();
        if (string.IsNullOrEmpty(text))
            return false;

        if (text.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
            return uint.TryParse(text.AsSpan(2), System.Globalization.NumberStyles.HexNumber, null, out value);
        if (text.EndsWith('h') || text.EndsWith('H'))
            return uint.TryParse(text.AsSpan(0, text.Length - 1), System.Globalization.NumberStyles.HexNumber, null, out value);

        return uint.TryParse(text, out value);
    }

    /// <summary>VCP 0x60 — MCCS 2.x giriş kaynağı değerleri.</summary>
    private static readonly Dictionary<uint, string> InputNames = new()
    {
        [0x01] = "VGA 1",
        [0x02] = "VGA 2",
        [0x03] = "DVI 1",
        [0x04] = "DVI 2",
        [0x05] = "Composite 1",
        [0x06] = "Composite 2",
        [0x07] = "S-Video 1",
        [0x08] = "S-Video 2",
        [0x09] = "Tuner 1",
        [0x0A] = "Tuner 2",
        [0x0B] = "Tuner 3",
        [0x0C] = "Component 1",
        [0x0D] = "Component 2",
        [0x0E] = "Component 3",
        [0x0F] = "DisplayPort 1",
        [0x10] = "DisplayPort 2",
        [0x11] = "HDMI 1",
        [0x12] = "HDMI 2",
        [0x1B] = "USB-C",
    };

    /// <summary>VCP 0x14 — MCCS renk ön ayarı değerleri.</summary>
    private static readonly Dictionary<uint, string> ColorPresetNames = new()
    {
        [0x01] = "sRGB",
        [0x02] = "Panel Doğal",
        [0x03] = "4000 K",
        [0x04] = "5000 K",
        [0x05] = "6500 K",
        [0x06] = "7500 K",
        [0x07] = "8200 K",
        [0x08] = "9300 K",
        [0x09] = "10000 K",
        [0x0A] = "11500 K",
        [0x0B] = "Kullanıcı 1",
        [0x0C] = "Kullanıcı 2",
        [0x0D] = "Kullanıcı 3",
    };

    /// <summary>
    /// Bazı üreticiler MCCS standardındaki giriş kodlarını farklı portlara eşler
    /// (ör. 0x10'u "HDMI 2" olarak kullanmak). Böyle bir monitörde etiketi düzeltmek için
    /// kartta görünen monitör adına göre buraya kayıt ekleyin:
    ///   ["A32 V1.3"] = new() { [0x10] = "HDMI 2" },
    /// </summary>
    private static readonly Dictionary<string, Dictionary<uint, string>> InputNameOverrides =
        new(StringComparer.OrdinalIgnoreCase)
        {
        };

    /// <summary>Capabilities string'i okunamazsa denenecek varsayılan giriş değerleri.</summary>
    public static readonly uint[] FallbackInputs = [0x0F, 0x10, 0x11, 0x12];

    /// <summary>Capabilities string'i okunamazsa denenecek varsayılan renk ön ayarları.</summary>
    public static readonly uint[] FallbackColorPresets = [0x05, 0x06, 0x08, 0x0B];

    public static string GetInputName(uint value, string? model = null)
    {
        if (model is not null
            && InputNameOverrides.TryGetValue(model, out var overrides)
            && overrides.TryGetValue(value, out var custom))
        {
            return custom;
        }

        return InputNames.TryGetValue(value, out var name) ? name : $"Giriş {value}";
    }

    public static string GetColorPresetName(uint value) =>
        ColorPresetNames.TryGetValue(value, out var name) ? name : $"Ön ayar {value}";
}
