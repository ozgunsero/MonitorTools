using MonitorTools.Localization;

namespace MonitorTools.Models;

/// <summary>Uygulamanın kullandığı MCCS VCP kodları ve değer adları (Türkçe / İngilizce).</summary>
public static class VcpCodes
{
    public const byte FactoryReset = 0x04;
    public const byte ResetLuminanceContrast = 0x05;
    public const byte ResetGeometry = 0x06;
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
    public const byte SaveRestore = 0xB0;
    public const byte UsageTime = 0xC0;
    public const byte OsdLanguage = 0xCC;
    public const byte PowerMode = 0xD6;
    public const byte DisplayApplication = 0xDC;

    /// <summary>
    /// Yazılması monitörü sıfırlayan, kapatan ya da görüntüyü kaybettirebilen kodlar.
    /// Gelişmiş listeden yazarken onay istenir.
    /// </summary>
    public static readonly IReadOnlySet<byte> DangerousCodes = new HashSet<byte>
    {
        FactoryReset, ResetLuminanceContrast, ResetGeometry, ResetColor, 0x0A,
        InputSelect, SaveRestore, 0xCA, OsdLanguage, PowerMode, 0xE1,
    };

    public static bool IsDangerous(byte code) => DangerousCodes.Contains(code);

    private static readonly Dictionary<byte, (string Tr, string En)> FeatureNames = new()
    {
        [0x02] = ("Yeni kontrol değeri", "New control value"),
        [0x04] = ("Fabrika ayarlarına dön", "Restore factory defaults"),
        [0x05] = ("Parlaklık/kontrastı sıfırla", "Restore luminance/contrast"),
        [0x06] = ("Geometriyi sıfırla", "Restore geometry"),
        [0x08] = ("Renk ayarlarını sıfırla", "Restore color defaults"),
        [0x0A] = ("Ayar sıfırlama (analog)", "Clock/phase reset"),
        [0x0B] = ("Renk sıcaklığı adımı", "Color temperature increment"),
        [0x0C] = ("Renk sıcaklığı", "Color temperature"),
        [0x0E] = ("Saat (analog)", "Clock"),
        [0x10] = ("Parlaklık", "Brightness"),
        [0x12] = ("Kontrast", "Contrast"),
        [0x14] = ("Renk ön ayarı", "Color preset"),
        [0x16] = ("Kırmızı kazanç", "Red gain"),
        [0x18] = ("Yeşil kazanç", "Green gain"),
        [0x1A] = ("Mavi kazanç", "Blue gain"),
        [0x1E] = ("Otomatik ayar", "Auto setup"),
        [0x20] = ("Yatay konum", "Horizontal position"),
        [0x30] = ("Dikey konum", "Vertical position"),
        [0x3E] = ("Saat fazı (analog)", "Clock phase"),
        [0x52] = ("Etkin kontrol", "Active control"),
        [0x60] = ("Giriş kaynağı", "Input source"),
        [0x62] = ("Ses düzeyi", "Audio volume"),
        [0x6C] = ("Kırmızı siyah seviyesi", "Red black level"),
        [0x6E] = ("Yeşil siyah seviyesi", "Green black level"),
        [0x70] = ("Mavi siyah seviyesi", "Blue black level"),
        [0x86] = ("Ölçekleme", "Display scaling"),
        [0x87] = ("Keskinlik", "Sharpness"),
        [0x8A] = ("Renk doygunluğu", "Color saturation"),
        [0x8D] = ("Sesi kapat", "Audio mute"),
        [0xAC] = ("Yatay frekans", "Horizontal frequency"),
        [0xAE] = ("Dikey frekans", "Vertical frequency"),
        [0xB0] = ("Ayarları kaydet / geri yükle", "Save / restore settings"),
        [0xB2] = ("Alt piksel düzeni", "Flat panel sub-pixel layout"),
        [0xB4] = ("Kaynak zamanlama modu", "Source timing mode"),
        [0xB6] = ("Panel teknolojisi", "Display technology type"),
        [0xC0] = ("Kullanım süresi (saat)", "Display usage time"),
        [0xC6] = ("Uygulama etkinleştirme anahtarı", "Application enable key"),
        [0xC8] = ("Denetleyici kimliği", "Display controller ID"),
        [0xC9] = ("Firmware sürümü", "Firmware level"),
        [0xCA] = ("OSD", "OSD"),
        [0xCC] = ("OSD dili", "OSD language"),
        [0xD6] = ("Güç modu", "Power mode"),
        [0xDC] = ("Görüntü modu", "Display mode"),
        [0xDF] = ("VCP sürümü", "VCP version"),
    };

    private static readonly Dictionary<uint, (string Tr, string En)> PowerModeNames = new()
    {
        [0x01] = ("Açık", "On"),
        [0x02] = ("Bekleme", "Standby"),
        [0x03] = ("Askıda", "Suspend"),
        [0x04] = ("Kapalı (uyku)", "Off (soft)"),
        [0x05] = ("Kapalı (tam)", "Off (hard)"),
    };

    private static readonly Dictionary<uint, (string Tr, string En)> DisplayApplicationNames = new()
    {
        [0x00] = ("Standart", "Standard"),
        [0x01] = ("Üretkenlik", "Productivity"),
        [0x02] = ("Karma", "Mixed"),
        [0x03] = ("Film", "Movie"),
        [0x04] = ("Kullanıcı", "User defined"),
        [0x05] = ("Oyun", "Games"),
        [0x06] = ("Spor", "Sports"),
        [0x07] = ("Profesyonel", "Professional"),
        [0x08] = ("Standart (düşük güç)", "Standard (low power)"),
        [0x09] = ("Standart (orta güç)", "Standard (medium power)"),
        [0x0A] = ("Demo", "Demonstration"),
        [0xF0] = ("Dinamik kontrast", "Dynamic contrast"),
    };

    private static readonly Dictionary<uint, (string Tr, string En)> OsdLanguageNames = new()
    {
        [0x01] = ("Çince (Geleneksel)", "Chinese (Traditional)"), [0x02] = ("İngilizce", "English"),
        [0x03] = ("Fransızca", "French"), [0x04] = ("Almanca", "German"), [0x05] = ("İtalyanca", "Italian"),
        [0x06] = ("Japonca", "Japanese"), [0x07] = ("Korece", "Korean"), [0x08] = ("Portekizce (Portekiz)", "Portuguese (Portugal)"),
        [0x09] = ("Rusça", "Russian"), [0x0A] = ("İspanyolca", "Spanish"), [0x0B] = ("İsveççe", "Swedish"),
        [0x0C] = ("Türkçe", "Turkish"), [0x0D] = ("Çince (Basitleştirilmiş)", "Chinese (Simplified)"),
        [0x0E] = ("Portekizce (Brezilya)", "Portuguese (Brazil)"), [0x0F] = ("Arapça", "Arabic"),
        [0x10] = ("Bulgarca", "Bulgarian"), [0x11] = ("Hırvatça", "Croatian"), [0x12] = ("Çekçe", "Czech"),
        [0x13] = ("Danca", "Danish"), [0x14] = ("Felemenkçe", "Dutch"), [0x15] = ("Estonca", "Estonian"),
        [0x16] = ("Fince", "Finnish"), [0x17] = ("Yunanca", "Greek"), [0x18] = ("İbranice", "Hebrew"),
        [0x19] = ("Hintçe", "Hindi"), [0x1A] = ("Macarca", "Hungarian"), [0x1B] = ("Letonca", "Latvian"),
        [0x1C] = ("Litvanca", "Lithuanian"), [0x1D] = ("Norveççe", "Norwegian"), [0x1E] = ("Lehçe", "Polish"),
        [0x1F] = ("Rumence", "Romanian"), [0x20] = ("Sırpça", "Serbian"), [0x21] = ("Slovakça", "Slovak"),
        [0x22] = ("Slovence", "Slovenian"), [0x23] = ("Tayca", "Thai"), [0x24] = ("Ukraynaca", "Ukrainian"),
        [0x25] = ("Vietnamca", "Vietnamese"),
    };

    /// <summary>VCP 0x60 — MCCS 2.x giriş kaynağı değerleri (port adları dile göre değişmez).</summary>
    private static readonly Dictionary<uint, string> InputNames = new()
    {
        [0x01] = "VGA 1", [0x02] = "VGA 2", [0x03] = "DVI 1", [0x04] = "DVI 2",
        [0x05] = "Composite 1", [0x06] = "Composite 2", [0x07] = "S-Video 1", [0x08] = "S-Video 2",
        [0x09] = "Tuner 1", [0x0A] = "Tuner 2", [0x0B] = "Tuner 3",
        [0x0C] = "Component 1", [0x0D] = "Component 2", [0x0E] = "Component 3",
        [0x0F] = "DisplayPort 1", [0x10] = "DisplayPort 2", [0x11] = "HDMI 1", [0x12] = "HDMI 2",
        [0x1B] = "USB-C",
    };

    private static readonly Dictionary<uint, (string Tr, string En)> ColorPresetNames = new()
    {
        [0x01] = ("sRGB", "sRGB"),
        [0x02] = ("Panel doğal", "Display native"),
        [0x03] = ("4000 K", "4000 K"),
        [0x04] = ("5000 K", "5000 K"),
        [0x05] = ("6500 K", "6500 K"),
        [0x06] = ("7500 K", "7500 K"),
        [0x07] = ("8200 K", "8200 K"),
        [0x08] = ("9300 K", "9300 K"),
        [0x09] = ("10000 K", "10000 K"),
        [0x0A] = ("11500 K", "11500 K"),
        [0x0B] = ("Kullanıcı 1", "User 1"),
        [0x0C] = ("Kullanıcı 2", "User 2"),
        [0x0D] = ("Kullanıcı 3", "User 3"),
    };

    /// <summary>
    /// Bazı üreticiler MCCS standardındaki giriş kodlarını farklı portlara eşler
    /// (ör. 0x10'u "HDMI 2" olarak kullanmak). Böyle bir monitörde etiketi düzeltmek için
    /// kartta görünen monitör adına göre buraya kayıt ekleyin:
    ///   ["A32 V1.3"] = new() { [0x10] = "HDMI 2" },
    /// </summary>
    private static readonly Dictionary<string, Dictionary<uint, string>> InputNameOverrides =
        new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Capabilities string'i okunamazsa denenecek varsayılan giriş değerleri.</summary>
    public static readonly uint[] FallbackInputs = [0x0F, 0x10, 0x11, 0x12];

    /// <summary>Capabilities string'i okunamazsa denenecek varsayılan renk ön ayarları.</summary>
    public static readonly uint[] FallbackColorPresets = [0x05, 0x06, 0x08, 0x0B];

    private static string Pick((string Tr, string En) name) => Loc.Pick(name.Tr, name.En);

    public static string GetFeatureName(byte code) =>
        FeatureNames.TryGetValue(code, out var name)
            ? Pick(name)
            : code >= 0xE0 ? Loc.T("VcpManufacturer") : Loc.T("VcpUnknown");

    public static string GetPowerModeName(uint value) =>
        PowerModeNames.TryGetValue(value, out var name) ? Pick(name) : Loc.F("VcpModeN", value);

    public static string GetDisplayApplicationName(uint value) =>
        DisplayApplicationNames.TryGetValue(value, out var name) ? Pick(name) : Loc.F("VcpModeN", value);

    public static string GetOsdLanguageName(uint value) =>
        OsdLanguageNames.TryGetValue(value, out var name) ? Pick(name) : Loc.F("VcpLanguageN", value);

    public static string GetColorPresetName(uint value) =>
        ColorPresetNames.TryGetValue(value, out var name) ? Pick(name) : Loc.F("VcpPresetN", value);

    public static string GetInputName(uint value, string? model = null)
    {
        if (model is not null
            && InputNameOverrides.TryGetValue(model, out var overrides)
            && overrides.TryGetValue(value, out var custom))
        {
            return custom;
        }

        return InputNames.TryGetValue(value, out var name) ? name : Loc.F("VcpInputN", value);
    }

    /// <summary>Giriş adını değere çevirir ("HDMI 1", "hdmi1", "0x11", "17").</summary>
    public static bool TryParseInput(string? text, out uint value)
    {
        if (TryParseNumber(text, out value))
            return true;

        var normalized = Normalize(text);
        foreach (var (code, name) in InputNames)
        {
            if (Normalize(name) == normalized)
            {
                value = code;
                return true;
            }
        }

        // "dp1" → DisplayPort 1, "usbc" → USB-C
        var aliases = new Dictionary<string, uint> { ["dp1"] = 0x0F, ["dp2"] = 0x10, ["dp"] = 0x0F, ["hdmi"] = 0x11, ["usbc"] = 0x1B, ["typec"] = 0x1B };
        return aliases.TryGetValue(normalized, out value);

        static string Normalize(string? s) =>
            new((s ?? string.Empty).Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());
    }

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
}
