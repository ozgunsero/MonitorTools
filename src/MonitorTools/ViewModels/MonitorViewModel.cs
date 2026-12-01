using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MonitorTools.Localization;
using MonitorTools.Models;
using MonitorTools.Services;

namespace MonitorTools.ViewModels;

/// <summary>
/// Tek bir fiziksel monitörün kartı. Tüm okuma/yazmalar yalnızca bu örneğin
/// <see cref="PhysicalMonitor"/> handle'ı üzerinden yapılır.
/// </summary>
public partial class MonitorViewModel : ObservableObject
{
    /// <summary>Slider sürüklenirken DDC/CI hattını boğmamak için yazma gecikmesi.</summary>
    private static readonly TimeSpan WriteDebounce = TimeSpan.FromMilliseconds(180);

    /// <summary>Kendiliğinden değişen kodlar (kontrol sayacı, frekanslar, kullanım süresi); karşılaştırmada yok sayılır.</summary>
    private static readonly HashSet<byte> VolatileCodes = [0x02, 0xAC, 0xAE, 0xC0];

    private const string AccentDot = "#22C55E";

    private readonly AppServices _app;
    private readonly MonitorService _service;
    private readonly PhysicalMonitor _monitor;
    private readonly Dictionary<byte, CancellationTokenSource> _pendingWrites = [];

    /// <summary>Monitörden okunan değerler UI'a basılırken geri yazmayı engeller.</summary>
    private bool _applyingState;
    private bool _detached;
    private string? _model;
    private VcpCapabilities? _caps;
    private bool _scanned;
    private Dictionary<byte, VcpReading>? _snapshot;
    private uint? _usageHours;

    public MonitorViewModel(AppServices app, PhysicalMonitor monitor, int index)
    {
        _app = app;
        _service = app.Monitors;
        _monitor = monitor;
        Index = index;
        _title = !string.IsNullOrWhiteSpace(monitor.FriendlyName) ? monitor.FriendlyName
            : !string.IsNullOrWhiteSpace(monitor.Description) ? monitor.Description
            : Loc.F("MonitorN", index);
        _subtitle = BuildSubtitle();
        _status = Loc.T("Ready");
    }

    /// <summary>Durum değeri değişti (profil/son durum kaydı için).</summary>
    public event Action<MonitorViewModel>? StateChanged;

    public int Index { get; }

    public string Key => _monitor.Key;

    public string DeviceName => _monitor.DeviceName;

    public string DeviceLabel => _monitor.DeviceName.Replace(@"\\.\", string.Empty);

    /// <summary>Özel kontrollerin ve VCP önbelleğinin bağlandığı model anahtarı.</summary>
    public string ModelKey => (_model ?? Title).Trim();

    public ObservableCollection<VcpOptionViewModel> InputSources { get; } = [];

    public ObservableCollection<VcpOptionViewModel> ColorPresets { get; } = [];

    /// <summary>RGB kazançları (0x16/0x18/0x1A) ve renk sıcaklığı (0x0C).</summary>
    public ObservableCollection<VcpRangeViewModel> ColorRanges { get; } = [];

    /// <summary>Görüntü modu (0xDC) ve OSD dili (0xCC).</summary>
    public ObservableCollection<VcpChoiceViewModel> Choices { get; } = [];

    /// <summary>Siyah seviyesi (0x6C/0x6E/0x70). Capabilities listesinde olmayabilir; doğrudan yoklanır.</summary>
    public ObservableCollection<VcpRangeViewModel> BlackLevels { get; } = [];

    /// <summary>Kullanıcının gelişmiş listeden karta sabitlediği kodlar (VcpRangeViewModel / VcpChoiceViewModel).</summary>
    public ObservableCollection<object> CustomControls { get; } = [];

    /// <summary>Güç modu (0xD6) seçenekleri.</summary>
    public ObservableCollection<VcpOptionViewModel> PowerModes { get; } = [];

    /// <summary>Gelişmiş panel: monitörün yayınladığı tüm VCP kodları.</summary>
    public ObservableCollection<VcpFeatureViewModel> Features { get; } = [];

    /// <summary>"Ayar kodu bul": iki tarama arasında değeri değişen kodlar.</summary>
    public ObservableCollection<SnapshotChange> SnapshotChanges { get; } = [];

    [ObservableProperty] private bool _hasBlackLevels;
    [ObservableProperty] private bool _hasColorRanges;
    [ObservableProperty] private bool _hasChoices;
    [ObservableProperty] private bool _hasCustomControls;
    [ObservableProperty] private bool _supportsPower;
    [ObservableProperty] private bool _supportsFactoryReset;
    [ObservableProperty] private bool _supportsLuminanceReset;
    [ObservableProperty] private bool _supportsColorReset;
    [ObservableProperty] private bool _supportsAnyReset;

    [ObservableProperty] private bool _isColorOpen;
    [ObservableProperty] private bool _isPowerOpen;
    [ObservableProperty] private bool _isAdvancedOpen;
    [ObservableProperty] private bool _isAdvancedLoading;
    [ObservableProperty] private string _advancedNote = string.Empty;
    [ObservableProperty] private string _customCode = string.Empty;
    [ObservableProperty] private string _customValue = string.Empty;
    [ObservableProperty] private string _customResult = string.Empty;

    [ObservableProperty] private bool _isSnapshotBusy;
    [ObservableProperty] private bool _hasSnapshot;
    [ObservableProperty] private bool _hasSnapshotChanges;
    [ObservableProperty] private string _snapshotNote = Loc.T("SnapshotIntro");

    [ObservableProperty] private string _title;
    [ObservableProperty] private string _subtitle;
    [ObservableProperty] private string _status;
    [ObservableProperty] private bool _hasError;
    [ObservableProperty] private bool _isLoading;

    /// <summary>Monitör DDC/CI'a hiç yanıt vermiyorsa false.</summary>
    [ObservableProperty] private bool _isDdcAvailable = true;

    // VCP 0x10 — Parlaklık
    [ObservableProperty] private bool _supportsBrightness;
    [ObservableProperty] private int _brightness;
    [ObservableProperty] private int _brightnessMax = 100;

    // VCP 0x12 — Kontrast
    [ObservableProperty] private bool _supportsContrast;
    [ObservableProperty] private int _contrast;
    [ObservableProperty] private int _contrastMax = 100;

    // VCP 0x62 — Ses
    [ObservableProperty] private bool _supportsVolume;
    [ObservableProperty] private int _volume;
    [ObservableProperty] private int _volumeMax = 100;

    // VCP 0x60 — Giriş kaynağı
    [ObservableProperty] private bool _supportsInput;

    // VCP 0x14 — Renk ön ayarı
    [ObservableProperty] private bool _supportsColorPreset;
    [ObservableProperty] private VcpOptionViewModel? _selectedColorPreset;

    public bool IsPrimary => _monitor.IsPrimary;

    public string? UsageText => _usageHours is { } h and > 0 ? Loc.F("UsageHours", h.ToString("N0")) : null;

    // ───────────────────────────── Okuma ─────────────────────────────

    /// <summary>Monitörün yeteneklerini ve mevcut değerlerini okuyup UI'ı günceller.</summary>
    [RelayCommand]
    public async Task LoadAsync()
    {
        if (IsLoading || _detached)
            return;

        IsLoading = true;
        HasError = false;
        Status = Loc.T("ReadingValues");
        LoadDisplaySettings(); // Windows tarafı: çözünürlük, Hz, HDR (anında okunur)

        try
        {
            var caps = await _service.GetCapabilitiesAsync(_monitor);
            _caps = caps;
            _model = caps?.Model;

            var brightness = await ReadIfSupportedAsync(caps, VcpCodes.Brightness);
            var contrast = await ReadIfSupportedAsync(caps, VcpCodes.Contrast);
            var volume = await ReadIfSupportedAsync(caps, VcpCodes.AudioVolume);
            var input = await ReadIfSupportedAsync(caps, VcpCodes.InputSelect);
            var preset = await ReadIfSupportedAsync(caps, VcpCodes.ColorPreset);
            var red = await ReadIfSupportedAsync(caps, VcpCodes.RedGain);
            var green = await ReadIfSupportedAsync(caps, VcpCodes.GreenGain);
            var blue = await ReadIfSupportedAsync(caps, VcpCodes.BlueGain);
            var temperature = await ReadIfSupportedAsync(caps, VcpCodes.ColorTemperature);
            var application = await ReadIfSupportedAsync(caps, VcpCodes.DisplayApplication);
            var language = await ReadIfSupportedAsync(caps, VcpCodes.OsdLanguage);
            var power = await ReadIfSupportedAsync(caps, VcpCodes.PowerMode);

            // Bu kodları monitörler çoğunlukla capabilities listesine koymaz; doğrudan yoklanır.
            var blackRed = await _service.GetVcpAsync(_monitor, VcpCodes.RedBlackLevel, 2);
            var blackGreen = blackRed is null ? null : await _service.GetVcpAsync(_monitor, VcpCodes.GreenBlackLevel, 2);
            var blackBlue = blackRed is null ? null : await _service.GetVcpAsync(_monitor, VcpCodes.BlueBlackLevel, 2);
            _usageHours = (await _service.GetVcpAsync(_monitor, VcpCodes.UsageTime, 2))?.Current;

            // Kullanıcının sabitlediği kodlar
            var customs = new List<(CustomControl Control, VcpReading Reading)>();
            foreach (var custom in GetCustomDefinitions())
            {
                if (await _service.GetVcpAsync(_monitor, custom.Code, 2) is { } reading)
                    customs.Add((custom, reading));
            }

            if (_detached)
                return;

            _applyingState = true;
            try
            {
                // EDID adı yoksa capabilities string'indeki model adına düş.
                if (string.IsNullOrWhiteSpace(_monitor.FriendlyName) && _model is not null)
                    Title = _model;
                Subtitle = BuildSubtitle();
                OnPropertyChanged(nameof(UsageText));

                ApplyRange(brightness, v => SupportsBrightness = v, v => BrightnessMax = v, v => Brightness = v);
                ApplyRange(contrast, v => SupportsContrast = v, v => ContrastMax = v, v => Contrast = v);
                ApplyRange(volume, v => SupportsVolume = v, v => VolumeMax = v, v => Volume = v);

                ApplyInputs(caps, input);
                ApplyColorPresets(caps, preset);

                foreach (var range in ColorRanges)
                    range.Cancel();
                ColorRanges.Clear();
                AddRange(ColorRanges, VcpCodes.RedGain, Loc.T("Red"), "#F87171", red);
                AddRange(ColorRanges, VcpCodes.GreenGain, Loc.T("Green"), "#4ADE80", green);
                AddRange(ColorRanges, VcpCodes.BlueGain, Loc.T("Blue"), "#60A5FA", blue);
                AddRange(ColorRanges, VcpCodes.ColorTemperature, Loc.T("Temperature"), "#FBBF24", temperature);
                HasColorRanges = ColorRanges.Count > 0;

                foreach (var range in BlackLevels)
                    range.Cancel();
                BlackLevels.Clear();
                AddRange(BlackLevels, VcpCodes.RedBlackLevel, Loc.T("Red"), "#F87171", blackRed);
                AddRange(BlackLevels, VcpCodes.GreenBlackLevel, Loc.T("Green"), "#4ADE80", blackGreen);
                AddRange(BlackLevels, VcpCodes.BlueBlackLevel, Loc.T("Blue"), "#60A5FA", blackBlue);
                HasBlackLevels = BlackLevels.Count > 0;

                Choices.Clear();
                AddChoice(caps, VcpCodes.DisplayApplication, Loc.T("PictureMode"), application, VcpCodes.GetDisplayApplicationName);
                AddChoice(caps, VcpCodes.OsdLanguage, Loc.T("OsdLanguage"), language, VcpCodes.GetOsdLanguageName);
                HasChoices = Choices.Count > 0;

                BuildCustomControls(customs);
                ApplyPowerModes(caps, power);

                // Sıfırlama kodları salt yazılırdır; yalnızca monitör listelediyse gösterilir.
                SupportsFactoryReset = caps?.Supports(VcpCodes.FactoryReset) == true;
                SupportsLuminanceReset = caps?.Supports(VcpCodes.ResetLuminanceContrast) == true;
                SupportsColorReset = caps?.Supports(VcpCodes.ResetColor) == true;
                SupportsAnyReset = SupportsFactoryReset || SupportsLuminanceReset || SupportsColorReset;
            }
            finally
            {
                _applyingState = false;
            }

            IsDdcAvailable = caps is not null || SupportsBrightness || SupportsContrast || SupportsInput;
            if (IsDdcAvailable)
            {
                Status = caps is null ? Loc.T("CapsUnreadable") : Loc.T("Ready");
            }
            else
            {
                HasError = true;
                Status = Loc.T("NoDdc");
            }
        }
        catch (Exception ex)
        {
            HasError = true;
            Status = Loc.F("ReadError", ex.Message);
        }
        finally
        {
            IsLoading = false;
        }
    }

    /// <summary>
    /// Capabilities listesi varsa yalnızca listelenen kodu okur (desteklenmeyen kodu
    /// yoklayıp beklemeyelim); liste yoksa doğrudan okumayı dener.
    /// </summary>
    private async Task<VcpReading?> ReadIfSupportedAsync(VcpCapabilities? caps, byte code)
    {
        if (caps is not null && !caps.Supports(code))
            return null;

        return await _service.GetVcpAsync(_monitor, code);
    }

    private static void ApplyRange(VcpReading? reading, Action<bool> setSupported, Action<int> setMax, Action<int> setValue)
    {
        if (reading is not { } r)
        {
            setSupported(false);
            return;
        }

        var max = r.Maximum is > 0 and <= 0xFFFF ? (int)r.Maximum : 100;
        setMax(max); // önce aralık, sonra değer: Slider değeri kırpmasın
        setValue((int)Math.Min(r.Current, (uint)max));
        setSupported(true);
    }

    private void ApplyInputs(VcpCapabilities? caps, VcpReading? reading)
    {
        InputSources.Clear();
        SupportsInput = reading is not null;
        if (reading is not { } r)
            return;

        // Bazı monitörler üst baytta ek bilgi döndürür; giriş değeri alt bayttadır.
        // "Maximum" alanı bu kod için güvenilmezdir (ör. A32: mevcut 16, maksimum 14), kullanılmaz.
        var current = r.Current & 0xFF;
        var values = caps?.GetValues(VcpCodes.InputSelect) is { Count: > 0 } listed
            ? listed
            : VcpCodes.FallbackInputs;

        foreach (var value in values.Append(current).Distinct())
        {
            InputSources.Add(new VcpOptionViewModel(value, VcpCodes.GetInputName(value, Title))
            {
                IsActive = value == current,
            });
        }
    }

    private void AddRange(ObservableCollection<VcpRangeViewModel> target, byte code, string label, string color, VcpReading? reading)
    {
        if (reading is { } r)
            target.Add(new VcpRangeViewModel(code, label, color, r, WriteAsync));
    }

    /// <summary>Yalnızca monitör olası değerleri listelediyse eklenir; liste yoksa seçenek uydurulmaz.</summary>
    private void AddChoice(VcpCapabilities? caps, byte code, string label, VcpReading? reading, Func<uint, string> nameOf)
    {
        if (reading is not { } r || caps?.GetValues(code) is not { Count: > 0 } values)
            return;

        var current = r.Current & 0xFF;
        var options = values.Append(current).Distinct().Select(v => new VcpOptionViewModel(v, nameOf(v)));
        Choices.Add(new VcpChoiceViewModel(code, label, options, current, WriteAsync));
    }

    private void ApplyPowerModes(VcpCapabilities? caps, VcpReading? reading)
    {
        PowerModes.Clear();
        SupportsPower = reading is not null && caps?.GetValues(VcpCodes.PowerMode) is { Count: > 0 };
        if (!SupportsPower || reading is not { } r)
            return;

        var current = r.Current & 0xFF;
        foreach (var value in caps!.GetValues(VcpCodes.PowerMode).Append(current).Distinct())
        {
            PowerModes.Add(new VcpOptionViewModel(value, VcpCodes.GetPowerModeName(value))
            {
                IsActive = value == current,
            });
        }
    }

    private void ApplyColorPresets(VcpCapabilities? caps, VcpReading? reading)
    {
        ColorPresets.Clear();
        SelectedColorPreset = null;
        SupportsColorPreset = reading is not null;
        if (reading is not { } r)
            return;

        var current = r.Current & 0xFF;
        var values = caps?.GetValues(VcpCodes.ColorPreset) is { Count: > 0 } listed
            ? listed
            : VcpCodes.FallbackColorPresets;

        foreach (var value in values.Append(current).Distinct())
            ColorPresets.Add(new VcpOptionViewModel(value, VcpCodes.GetColorPresetName(value)));

        SelectedColorPreset = ColorPresets.FirstOrDefault(p => p.Value == current);
    }

    // ───────────────────────────── Özel kontroller (sabitlenen kodlar) ─────────────────────────────

    private List<CustomControl> GetCustomDefinitions() =>
        _app.Settings.Current.CustomControls.TryGetValue(ModelKey, out var list) ? list : [];

    private void BuildCustomControls(IEnumerable<(CustomControl Control, VcpReading Reading)> customs)
    {
        foreach (var range in CustomControls.OfType<VcpRangeViewModel>())
            range.Cancel();
        CustomControls.Clear();

        foreach (var (control, reading) in customs)
            CustomControls.Add(CreateCustomControl(control, reading));

        HasCustomControls = CustomControls.Count > 0;
    }

    /// <summary>Olası değerleri listelenen kod açılır liste, diğerleri kaydırıcı olur.</summary>
    private object CreateCustomControl(CustomControl control, VcpReading reading)
    {
        var values = _caps?.GetValues(control.Code) ?? [];
        if (values.Count == 0)
            return new VcpRangeViewModel(control.Code, control.Label, AccentDot, reading, WriteAsync, isCustom: true);

        var current = reading.Current & 0xFFFF;
        var options = values.Append(current).Distinct().Select(v => new VcpOptionViewModel(v, $"{v}"));
        return new VcpChoiceViewModel(control.Code, control.Label, options, current, WriteAsync, isCustom: true);
    }

    /// <summary>Gelişmiş listeden bir kodu, kullanıcının verdiği adla karta ekler.</summary>
    private async void PinFeature(byte code)
    {
        var label = _app.Dialogs.Prompt(Loc.T("PinTitle"), Loc.F("PinPrompt", $"0x{code:X2}"), VcpCodes.GetFeatureName(code));
        if (string.IsNullOrWhiteSpace(label))
            return;

        var all = _app.Settings.Current.CustomControls;
        if (!all.TryGetValue(ModelKey, out var list))
            all[ModelKey] = list = [];
        var control = new CustomControl { Code = code, Label = label.Trim() };
        list.RemoveAll(c => c.Code == code);
        list.Add(control);
        _app.Settings.SaveSoon();

        var reading = await _service.GetVcpAsync(_monitor, code, 2);
        if (reading is not { } value)
        {
            Status = Loc.F("PinUnreadable", $"0x{code:X2}");
            return;
        }

        foreach (var old in CustomControls.Where(i => CodeOf(i) == code).ToArray())
        {
            (old as VcpRangeViewModel)?.Cancel();
            CustomControls.Remove(old);
        }

        CustomControls.Add(CreateCustomControl(control, value));
        HasCustomControls = true;
        HasError = false;
        Status = Loc.F("PinAdded", control.Label);
    }

    private static byte CodeOf(object item) => item switch
    {
        VcpRangeViewModel r => r.Code,
        VcpChoiceViewModel c => c.Code,
        _ => 0,
    };

    [RelayCommand]
    private void RemoveCustomControl(object? item)
    {
        if (item is null)
            return;

        var code = CodeOf(item);
        if (_app.Settings.Current.CustomControls.TryGetValue(ModelKey, out var list))
        {
            list.RemoveAll(c => c.Code == code);
            if (list.Count == 0)
                _app.Settings.Current.CustomControls.Remove(ModelKey);
            _app.Settings.SaveSoon();
        }

        (item as VcpRangeViewModel)?.Cancel();
        CustomControls.Remove(item);
        HasCustomControls = CustomControls.Count > 0;
    }

    // ───────────────────────────── Yazma ─────────────────────────────

    partial void OnBrightnessChanged(int value) => QueueWrite(VcpCodes.Brightness, value, Loc.T("Brightness"));

    partial void OnContrastChanged(int value) => QueueWrite(VcpCodes.Contrast, value, Loc.T("Contrast"));

    partial void OnVolumeChanged(int value) => QueueWrite(VcpCodes.AudioVolume, value, Loc.T("Volume"));

    partial void OnSelectedColorPresetChanged(VcpOptionViewModel? value)
    {
        if (_applyingState || value is null)
            return;

        _ = WriteAsync(VcpCodes.ColorPreset, value.Value, Loc.F("ColorPresetStatus", value.Name));
        StateChanged?.Invoke(this);
    }

    /// <summary>VCP 0x60 — monitörün giriş portunu donanımsal olarak değiştirir.</summary>
    [RelayCommand]
    private async Task SelectInputAsync(VcpOptionViewModel? option)
    {
        if (option is null || option.IsActive)
            return;

        if (await WriteAsync(VcpCodes.InputSelect, option.Value, Loc.F("InputStatus", option.Name)))
        {
            foreach (var source in InputSources)
                source.IsActive = ReferenceEquals(source, option);
        }
    }

    /// <summary>Sıradaki giriş kaynağına geçer (kısayol tuşu için).</summary>
    public async Task NextInputAsync()
    {
        if (InputSources.Count < 2)
            return;

        var active = InputSources.FirstOrDefault(s => s.IsActive);
        var next = InputSources[(InputSources.IndexOf(active!) + 1) % InputSources.Count];
        await SelectInputAsync(next);
    }

    /// <summary>VCP 0xD6 — güç modu. Kapatan değerler için onay istenir.</summary>
    [RelayCommand]
    private async Task SelectPowerAsync(VcpOptionViewModel? option)
    {
        if (option is null || option.IsActive)
            return;

        if (option.Value != 1 && !_app.Dialogs.Confirm(
                $"{Title} — {Loc.T("Power")}",
                Loc.F("PowerWarning", option.Name),
                Loc.T("Continue"),
                danger: true))
        {
            return;
        }

        if (await WriteAsync(VcpCodes.PowerMode, option.Value, Loc.F("PowerStatus", option.Name)))
        {
            foreach (var mode in PowerModes)
                mode.IsActive = ReferenceEquals(mode, option);
        }
    }

    [RelayCommand]
    private Task FactoryResetAsync() => ResetAsync(VcpCodes.FactoryReset, Loc.T("ResetFactory"), Loc.T("ResetFactoryWarning"));

    [RelayCommand]
    private Task ResetLuminanceAsync() => ResetAsync(VcpCodes.ResetLuminanceContrast, Loc.T("ResetLuminance"), Loc.T("ResetLuminanceWarning"));

    [RelayCommand]
    private Task ResetColorAsync() => ResetAsync(VcpCodes.ResetColor, Loc.T("ResetColor"), Loc.T("ResetColorWarning"));

    private async Task ResetAsync(byte code, string label, string warning)
    {
        if (!_app.Dialogs.Confirm($"{Title} — {label}", warning, label, danger: true))
            return;

        if (await WriteAsync(code, 1, label))
        {
            // Monitörün sıfırlamayı uygulaması için kısa bir süre tanı, sonra yeni değerleri oku.
            await Task.Delay(1500);
            await LoadAsync();
            if (IsAdvancedOpen)
                await LoadAdvancedAsync();
        }
    }

    // ───────────────────────────── Dışarıdan kontrol (kısayol, profil, zamanlama, eşitleme) ─────────────────────────────

    /// <summary>Parlaklığı yüzde olarak ayarlar (0–100, monitörün maksimumuna ölçeklenir).</summary>
    public void SetBrightnessPercent(int percent)
    {
        if (SupportsBrightness)
            Brightness = (int)Math.Round(Math.Clamp(percent, 0, 100) * BrightnessMax / 100.0);
    }

    public int BrightnessPercent => BrightnessMax > 0 ? (int)Math.Round(Brightness * 100.0 / BrightnessMax) : 0;

    public void AdjustBrightness(int deltaPercent) => SetBrightnessPercent(BrightnessPercent + deltaPercent);

    public void AdjustContrast(int deltaPercent)
    {
        if (SupportsContrast)
            Contrast = Math.Clamp(Contrast + (int)Math.Round(deltaPercent * ContrastMax / 100.0), 0, ContrastMax);
    }

    /// <summary>Kartın uygulanabilir durumu (profil ya da son durum kaydı için).</summary>
    public MonitorState CaptureState(bool includeInput, bool includeDisplay)
    {
        var state = new MonitorState
        {
            Key = Key,
            Name = Title,
            Brightness = SupportsBrightness ? Brightness : null,
            Contrast = SupportsContrast ? Contrast : null,
            Volume = SupportsVolume ? Volume : null,
            ColorPreset = SupportsColorPreset ? SelectedColorPreset?.Value : null,
            Input = includeInput && SupportsInput ? InputSources.FirstOrDefault(s => s.IsActive)?.Value : null,
        };

        if (includeDisplay && _currentMode is { } mode)
        {
            state.Width = mode.Width;
            state.Height = mode.Height;
            state.Frequency = mode.Frequency;
            state.Hdr = SupportsHdr ? IsHdrEnabled : null;
        }

        return state;
    }

    /// <summary>Kayıtlı bir durumu monitöre uygular; yalnızca farklı olan değerler yazılır.</summary>
    public async Task ApplyStateAsync(MonitorState state, bool includeDisplay)
    {
        if (_detached || IsLoading)
            return;

        _applyingState = true;
        try
        {
            if (state.Brightness is { } b && SupportsBrightness && b != Brightness)
            {
                Brightness = Math.Clamp(b, 0, BrightnessMax);
                await WriteAsync(VcpCodes.Brightness, (uint)Brightness, $"{Loc.T("Brightness")}: {Brightness}");
            }

            if (state.Contrast is { } c && SupportsContrast && c != Contrast)
            {
                Contrast = Math.Clamp(c, 0, ContrastMax);
                await WriteAsync(VcpCodes.Contrast, (uint)Contrast, $"{Loc.T("Contrast")}: {Contrast}");
            }

            if (state.Volume is { } v && SupportsVolume && v != Volume)
            {
                Volume = Math.Clamp(v, 0, VolumeMax);
                await WriteAsync(VcpCodes.AudioVolume, (uint)Volume, $"{Loc.T("Volume")}: {Volume}");
            }

            if (state.ColorPreset is { } p && SupportsColorPreset && SelectedColorPreset?.Value != p
                && ColorPresets.FirstOrDefault(o => o.Value == p) is { } preset)
            {
                SelectedColorPreset = preset;
                await WriteAsync(VcpCodes.ColorPreset, p, Loc.F("ColorPresetStatus", preset.Name));
            }
        }
        finally
        {
            _applyingState = false;
        }

        if (state.Input is { } input && SupportsInput
            && InputSources.FirstOrDefault(s => s.Value == input) is { IsActive: false } source)
        {
            await SelectInputAsync(source);
        }

        if (includeDisplay)
            await ApplyDisplayStateAsync(state);

        StateChanged?.Invoke(this);
    }

    // ───────────────────────────── Gelişmiş panel ─────────────────────────────

    partial void OnIsAdvancedOpenChanged(bool value)
    {
        if (value && Features.Count == 0)
            _ = LoadAdvancedAsync();
    }

    /// <summary>
    /// Önce capabilities listesindeki kodları okur, ardından 0x00–0xFF aralığının tamamını
    /// tarayıp monitörün listelemediği ama yanıt verdiği kodları da ekler. Aynı model daha önce
    /// taranmışsa önbellekteki kod listesi kullanılır. Tarama yalnızca okuma yapar.
    /// </summary>
    [RelayCommand]
    private async Task LoadAdvancedAsync()
    {
        if (IsAdvancedLoading || _detached)
            return;

        IsAdvancedLoading = true;
        try
        {
            var fromCache = false;
            if (Features.Count == 0)
            {
                var codes = new SortedSet<byte>(_caps?.Codes ?? []);
                if (!_scanned && _app.Cache.Load(ModelKey) is { Count: > 0 } cached)
                {
                    codes.UnionWith(cached);
                    _scanned = true;
                    fromCache = true;
                }

                foreach (var code in codes)
                    Features.Add(NewFeature(code));
            }

            AdvancedNote = Loc.T("AdvancedReading");
            foreach (var feature in Features.ToArray())
            {
                if (_detached)
                    return;
                await feature.ReadAsync();
            }

            if (!_scanned)
            {
                for (var code = 0; code <= 0xFF; code++)
                {
                    if (_detached)
                        return;
                    if (Features.Any(f => f.Code == code))
                        continue;

                    AdvancedNote = Loc.F("AdvancedScanning", $"0x{code:X2}", code * 100 / 255, Features.Count);

                    // Tek deneme: desteklenmeyen kodlarda beklemeyi kısa tutar.
                    if (await _service.GetVcpAsync(_monitor, (byte)code, 1) is { } reading)
                    {
                        var feature = NewFeature((byte)code);
                        feature.Apply(reading);

                        var index = 0;
                        while (index < Features.Count && Features[index].Code < code)
                            index++;
                        Features.Insert(index, feature);
                    }
                }

                _scanned = true;
                _app.Cache.Save(ModelKey, Features.Where(f => f.Reading is not null).Select(f => f.Code));
            }

            AdvancedNote = fromCache
                ? Loc.F("AdvancedSummaryCached", Features.Count)
                : Loc.F("AdvancedSummary", Features.Count);
        }
        finally
        {
            IsAdvancedLoading = false;
        }
    }

    /// <summary>0x00–0xFF aralığını baştan tarar (önbelleği yok sayar).</summary>
    [RelayCommand]
    private Task RescanAdvancedAsync()
    {
        if (IsAdvancedLoading)
            return Task.CompletedTask;

        _scanned = false;
        _app.Cache.Clear(ModelKey);
        Features.Clear();
        return LoadAdvancedAsync();
    }

    /// <summary>Monitör bilgisi, yetenek listesi ve kod listesini JSON olarak dışa aktarır.</summary>
    [RelayCommand]
    private void Export()
    {
        var safeName = new string(Title.Select(ch => char.IsLetterOrDigit(ch) ? ch : '-').ToArray());
        var path = _app.Dialogs.SaveFile($"{safeName}-vcp.json", Loc.T("JsonFilter"));
        if (path is null)
            return;

        var report = new
        {
            Application = $"Monitor Tools {AppInfo.Version}",
            Exported = DateTimeOffset.Now,
            Monitor = new { Title, _monitor.FriendlyName, _monitor.Description, Device = DeviceLabel, Model = _model, Mode = _currentMode?.ToString() },
            Capabilities = _caps?.Raw,
            Features = Features.Select(f => new
            {
                Code = $"0x{f.CodeText}",
                f.Name,
                Current = f.Reading?.Current,
                Maximum = f.Reading?.Maximum,
                PossibleValues = f.Values,
            }),
            SnapshotChanges = SnapshotChanges.Select(c => c.Text),
        };

        try
        {
            System.IO.File.WriteAllText(path, System.Text.Json.JsonSerializer.Serialize(report, SettingsService.JsonOptions));
            Status = Loc.F("Exported", System.IO.Path.GetFileName(path));
            HasError = false;
        }
        catch (Exception ex)
        {
            HasError = true;
            Status = Loc.F("ExportFailed", ex.Message);
        }
    }

    // ───────────────────────────── Ayar kodu bul (kaydet / karşılaştır) ─────────────────────────────

    /// <summary>0x00–0xFF aralığındaki tüm kodları okur. Yalnızca okuma yapar.</summary>
    private async Task<Dictionary<byte, VcpReading>> ScanAllAsync(string label)
    {
        var result = new Dictionary<byte, VcpReading>();
        for (var code = 0; code <= 0xFF && !_detached; code++)
        {
            SnapshotNote = $"{label}: 0x{code:X2} (%{code * 100 / 255})";
            if (await _service.GetVcpAsync(_monitor, (byte)code, 1) is { } reading)
                result[(byte)code] = reading;
        }

        return result;
    }

    /// <summary>Tüm kodların şu anki değerlerini kaydeder.</summary>
    [RelayCommand]
    private async Task TakeSnapshotAsync()
    {
        if (IsSnapshotBusy || _detached)
            return;

        IsSnapshotBusy = true;
        try
        {
            SnapshotChanges.Clear();
            HasSnapshotChanges = false;
            _snapshot = await ScanAllAsync(Loc.T("Saving"));
            HasSnapshot = true;
            SnapshotNote = Loc.F("SnapshotSaved", _snapshot.Count);
        }
        finally
        {
            IsSnapshotBusy = false;
        }
    }

    /// <summary>Yeniden tarar ve kayıttan bu yana değeri değişen kodları listeler.</summary>
    [RelayCommand]
    private async Task CompareSnapshotAsync()
    {
        if (IsSnapshotBusy || _detached || _snapshot is null)
            return;

        IsSnapshotBusy = true;
        try
        {
            SnapshotChanges.Clear();
            HasSnapshotChanges = false;
            var before = _snapshot;
            var after = await ScanAllAsync(Loc.T("Comparing"));

            foreach (var code in before.Keys.Union(after.Keys).Order())
            {
                if (VolatileCodes.Contains(code))
                    continue;

                var hadBefore = before.TryGetValue(code, out var old);
                var hasAfter = after.TryGetValue(code, out var now);
                if (hadBefore == hasAfter && old.Current == now.Current)
                    continue;

                // Tek denemelik taramadaki okuma hatasını gerçek değişiklikten ayırmak için doğrula.
                var confirmed = await _service.GetVcpAsync(_monitor, code);
                if (confirmed is { } c)
                    after[code] = now = c;
                else
                    after.Remove(code);
                hasAfter = confirmed is not null;
                if (hadBefore == hasAfter && old.Current == now.Current)
                    continue;

                var from = hadBefore ? old.Current.ToString() : Loc.T("None");
                var to = hasAfter ? $"{now.Current}  ({Loc.T("Max")} {now.Maximum})" : Loc.T("None");
                SnapshotChanges.Add(new SnapshotChange(code, $"{code:X2}  {VcpCodes.GetFeatureName(code)}:  {from} → {to}"));
            }

            foreach (var feature in Features)
            {
                if (after.TryGetValue(feature.Code, out var reading))
                    feature.Apply(reading);
            }

            // Yeni durum bir sonraki karşılaştırmanın başlangıcı olur; sıradaki ayar için yeniden kaydetmek gerekmez.
            _snapshot = after;
            HasSnapshotChanges = SnapshotChanges.Count > 0;
            SnapshotNote = HasSnapshotChanges
                ? Loc.F("SnapshotChanged", SnapshotChanges.Count)
                : Loc.T("SnapshotNoChange");
        }
        finally
        {
            IsSnapshotBusy = false;
        }
    }

    [RelayCommand]
    private void PinSnapshotChange(SnapshotChange? change)
    {
        if (change is not null)
            PinFeature(change.Code);
    }

    private VcpFeatureViewModel NewFeature(byte code) =>
        new(code, _caps?.GetValues(code) ?? [], ReadAsync, WriteFeatureAsync, PinFeature);

    private Task<VcpReading?> ReadAsync(byte code) => _service.GetVcpAsync(_monitor, code);

    /// <summary>Gelişmiş listeden yazma: tehlikeli kodlarda onay ister.</summary>
    private async Task<bool> WriteFeatureAsync(byte code, uint value)
    {
        if (VcpCodes.IsDangerous(code) && _app.Settings.Current.ConfirmDangerousCodes
            && !_app.Dialogs.Confirm(
                $"{Title} — VCP 0x{code:X2}",
                Loc.F("DangerousWrite", $"0x{code:X2}", VcpCodes.GetFeatureName(code), value),
                Loc.T("Write"),
                danger: true))
        {
            return false;
        }

        return await WriteAsync(code, value, $"VCP 0x{code:X2} = {value}");
    }

    /// <summary>Listede olmayan (ör. üreticiye özel E0–FF) bir kodu okur.</summary>
    [RelayCommand]
    private async Task ReadCustomAsync()
    {
        if (!VcpCodes.TryParseNumber(NormalizeCode(CustomCode), out var code) || code > 0xFF)
        {
            CustomResult = Loc.T("CustomCodeInvalid");
            return;
        }

        var reading = await ReadAsync((byte)code);
        CustomResult = reading is { } r
            ? Loc.F("CustomCodeRead", $"0x{code:X2}", r.Current, r.Maximum)
            : Loc.F("CustomCodeNoReply", $"0x{code:X2}");
    }

    /// <summary>Listede olmayan bir koda elle değer yazar.</summary>
    [RelayCommand]
    private async Task WriteCustomAsync()
    {
        if (!VcpCodes.TryParseNumber(NormalizeCode(CustomCode), out var code) || code > 0xFF
            || !VcpCodes.TryParseNumber(CustomValue, out var value) || value > 0xFFFF)
        {
            CustomResult = Loc.T("CustomValueInvalid");
            return;
        }

        if (!_app.Dialogs.Confirm(
                $"{Title} — {Loc.T("CustomCode")}",
                Loc.F("CustomWriteWarning", $"0x{code:X2}", value),
                Loc.T("Write"),
                danger: true))
        {
            return;
        }

        var ok = await WriteAsync((byte)code, value, $"VCP 0x{code:X2} = {value}");
        CustomResult = ok ? Loc.F("CustomWritten", $"0x{code:X2}", value) : Loc.F("CustomRejected", $"0x{code:X2}");
    }

    [RelayCommand]
    private void PinCustom()
    {
        if (VcpCodes.TryParseNumber(NormalizeCode(CustomCode), out var code) && code <= 0xFF)
            PinFeature((byte)code);
        else
            CustomResult = Loc.T("CustomCodeInvalid");
    }

    /// <summary>Kod alanı hex kabul edilir: "E1" → "0xE1".</summary>
    private static string NormalizeCode(string text)
    {
        text = text.Trim();
        return text.StartsWith("0x", StringComparison.OrdinalIgnoreCase) ? text : "0x" + text;
    }

    /// <summary>
    /// Debounce: aynı koda art arda gelen değerlerden yalnızca sonuncusu,
    /// kullanıcı <see cref="WriteDebounce"/> kadar durduğunda monitöre yazılır.
    /// </summary>
    private async void QueueWrite(byte code, int value, string label)
    {
        if (_applyingState || _detached)
            return;

        if (_pendingWrites.TryGetValue(code, out var previous))
            previous.Cancel();

        var cts = new CancellationTokenSource();
        _pendingWrites[code] = cts;

        try
        {
            await Task.Delay(WriteDebounce, cts.Token);
        }
        catch (OperationCanceledException)
        {
            // Daha yeni bir değer geldi; bu yazma iptal.
        }

        var superseded = cts.IsCancellationRequested;
        if (_pendingWrites.TryGetValue(code, out var latest) && ReferenceEquals(latest, cts))
            _pendingWrites.Remove(code);
        cts.Dispose();

        if (superseded || _detached)
            return;

        if (await WriteAsync(code, (uint)Math.Max(0, value), $"{label}: {value}"))
            StateChanged?.Invoke(this);
    }

    private async Task<bool> WriteAsync(byte code, uint value, string label)
    {
        if (_detached)
            return false;

        try
        {
            var ok = await _service.SetVcpAsync(_monitor, code, value);
            if (_detached)
                return ok;

            HasError = !ok;
            Status = ok ? label : Loc.F("WriteRejected", $"0x{code:X2}", value);
            return ok;
        }
        catch (Exception ex)
        {
            HasError = true;
            Status = Loc.F("WriteError", ex.Message);
            return false;
        }
    }

    /// <summary>Kart listeden kaldırılırken bekleyen yazmaları iptal eder.</summary>
    public void Detach()
    {
        _detached = true;
        foreach (var cts in _pendingWrites.Values)
            cts.Cancel();
        _pendingWrites.Clear();
        foreach (var range in ColorRanges.Concat(BlackLevels).Concat(CustomControls.OfType<VcpRangeViewModel>()))
            range.Cancel();
        _sdrCts?.Cancel();
    }

    private string BuildSubtitle()
    {
        var parts = new List<string>();
        if (_currentMode is { } mode)
            parts.Add($"{mode.Width} × {mode.Height} · {mode.Frequency} Hz");
        else if (_monitor.Width > 0)
            parts.Add($"{_monitor.Width} × {_monitor.Height}");
        if (_model is not null && !string.Equals(_model, Title, StringComparison.OrdinalIgnoreCase))
            parts.Add(_model);

        return string.Join("  ·  ", parts);
    }
}
