using System.Text.Json.Serialization;
using System.Windows.Input;

namespace MonitorTools.Models;

public enum AppTheme
{
    System,
    Dark,
    Light,
}

/// <summary>Kalıcı uygulama ayarları (%AppData%\MonitorTools\settings.json).</summary>
public sealed class AppSettings
{
    public AppTheme Theme { get; set; } = AppTheme.System;

    public string Language { get; set; } = "tr";

    public bool StartWithWindows { get; set; }

    /// <summary>Pencere kapatılınca uygulama tepside çalışmaya devam eder.</summary>
    public bool CloseToTray { get; set; } = true;

    /// <summary>Açılışta her monitöre son bilinen parlaklık/kontrast/giriş vb. değerleri yeniden yazar.</summary>
    public bool RestoreOnStartup { get; set; }

    /// <summary>Monitör takılıp çıkarıldığında listeyi kendiliğinden yeniler.</summary>
    public bool AutoRescan { get; set; } = true;

    /// <summary>Gelişmiş listede tehlikeli kodlara (fabrika sıfırlaması, güç…) yazarken onay ister.</summary>
    public bool ConfirmDangerousCodes { get; set; } = true;

    public List<Profile> Profiles { get; set; } = [];

    public List<HotkeyBinding> Hotkeys { get; set; } = HotkeyBinding.Defaults();

    public bool ScheduleEnabled { get; set; }

    public List<ScheduleRule> Schedule { get; set; } = [];

    /// <summary>Gün doğumu / batımı hesabı için konum (derece).</summary>
    public double Latitude { get; set; } = 41.01;

    public double Longitude { get; set; } = 28.98;

    public bool AppRulesEnabled { get; set; }

    public List<AppRule> AppRules { get; set; } = [];

    /// <summary>Monitör anahtarı → son bilinen durum (açılışta geri yükleme için).</summary>
    public Dictionary<string, MonitorState> LastStates { get; set; } = [];

    /// <summary>Model anahtarı → kullanıcının etiketlediği VCP kodları (kartta "Özel kontroller").</summary>
    public Dictionary<string, List<CustomControl>> CustomControls { get; set; } = [];

    public UpdateSettings Update { get; set; } = new();
}

/// <summary>Tek bir monitörün uygulanabilir durumu. null alanlar profilde yer almaz.</summary>
public sealed class MonitorState
{
    public string Key { get; set; } = string.Empty;

    /// <summary>Kullanıcıya gösterilen ad (eşleştirmede kullanılmaz).</summary>
    public string Name { get; set; } = string.Empty;

    public int? Brightness { get; set; }

    public int? Contrast { get; set; }

    public int? Volume { get; set; }

    public uint? Input { get; set; }

    public uint? ColorPreset { get; set; }

    public int? Width { get; set; }

    public int? Height { get; set; }

    public int? Frequency { get; set; }

    public bool? Hdr { get; set; }

    public MonitorState Clone() => (MonitorState)MemberwiseClone();
}

public sealed class Profile
{
    public string Name { get; set; } = string.Empty;

    /// <summary>Profili uygularken ekran modunu (çözünürlük/Hz/HDR) da değiştir.</summary>
    public bool IncludeDisplayMode { get; set; }

    public List<MonitorState> Monitors { get; set; } = [];
}

[JsonConverter(typeof(JsonStringEnumConverter<HotkeyAction>))]
public enum HotkeyAction
{
    BrightnessUp,
    BrightnessDown,
    ContrastUp,
    ContrastDown,
    ApplyProfile,
    ToggleWindow,
    ShowFlyout,
    NextInput,
    MonitorsOff,
}

public sealed class HotkeyBinding
{
    [JsonConverter(typeof(JsonStringEnumConverter<ModifierKeys>))]
    public ModifierKeys Modifiers { get; set; }

    [JsonConverter(typeof(JsonStringEnumConverter<Key>))]
    public Key Key { get; set; }

    public HotkeyAction Action { get; set; }

    /// <summary>ApplyProfile: profil adı · NextInput: monitör sırası (1, 2…).</summary>
    public string? Argument { get; set; }

    public bool Enabled { get; set; } = true;

    public static List<HotkeyBinding> Defaults() =>
    [
        new() { Modifiers = ModifierKeys.Control | ModifierKeys.Alt, Key = Key.Up, Action = HotkeyAction.BrightnessUp },
        new() { Modifiers = ModifierKeys.Control | ModifierKeys.Alt, Key = Key.Down, Action = HotkeyAction.BrightnessDown },
        new() { Modifiers = ModifierKeys.Control | ModifierKeys.Alt, Key = Key.M, Action = HotkeyAction.ToggleWindow },
    ];
}

[JsonConverter(typeof(JsonStringEnumConverter<ScheduleTrigger>))]
public enum ScheduleTrigger
{
    Time,
    Sunrise,
    Sunset,
}

public sealed class ScheduleRule
{
    public bool Enabled { get; set; } = true;

    public ScheduleTrigger Trigger { get; set; } = ScheduleTrigger.Time;

    /// <summary>Trigger = Time için "HH:mm".</summary>
    public string Time { get; set; } = "08:00";

    /// <summary>Gün doğumu / batımına göre dakika kayması (ör. -30).</summary>
    public int OffsetMinutes { get; set; }

    /// <summary>Tüm monitörlere yazılacak parlaklık yüzdesi; null ise yalnızca profil uygulanır.</summary>
    public int? Brightness { get; set; }

    public string? Profile { get; set; }
}

public sealed class AppRule
{
    public bool Enabled { get; set; } = true;

    /// <summary>İşlem adı, uzantısız (ör. "eldenring").</summary>
    public string ProcessName { get; set; } = string.Empty;

    public string Profile { get; set; } = string.Empty;
}

public sealed class CustomControl
{
    public byte Code { get; set; }

    public string Label { get; set; } = string.Empty;
}

public sealed class UpdateSettings
{
    public string Owner { get; set; } = "ozgunsero";

    public string Repository { get; set; } = "MonitorTools";

    public bool CheckOnStartup { get; set; } = true;

    /// <summary>Private depo için GitHub erişim belirteci; DPAPI ile (yalnızca bu kullanıcı) şifreli.</summary>
    public string? EncryptedToken { get; set; }

    public DateTimeOffset? LastCheck { get; set; }

    public string? SkippedVersion { get; set; }
}
