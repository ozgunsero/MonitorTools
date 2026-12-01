using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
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

    /// <summary>Kendiliğinden değişen kodlar (kontrol sayacı, frekanslar, kullanım süresi); karşılaştırmada yok sayılır.</summary>
    private static readonly HashSet<byte> VolatileCodes = [0x02, 0xAC, 0xAE, 0xC0];
    private uint? _usageHours;
    private readonly Func<string, string, bool> _confirm;
    private readonly Func<string, bool> _keepDisplayChange;

    public MonitorViewModel(MonitorService service, PhysicalMonitor monitor, int index, Func<string, string, bool> confirm, Func<string, bool> keepDisplayChange)
    {
        _keepDisplayChange = keepDisplayChange;
        _service = service;
        _monitor = monitor;
        _confirm = confirm;
        Index = index;
        _title = !string.IsNullOrWhiteSpace(monitor.FriendlyName) ? monitor.FriendlyName
            : !string.IsNullOrWhiteSpace(monitor.Description) ? monitor.Description
            : $"Monitör {index}";
        _subtitle = BuildSubtitle();
    }

    public int Index { get; }

    public ObservableCollection<VcpOptionViewModel> InputSources { get; } = [];

    public ObservableCollection<VcpOptionViewModel> ColorPresets { get; } = [];

    /// <summary>RGB kazançları (0x16/0x18/0x1A) ve renk sıcaklığı (0x0C).</summary>
    public ObservableCollection<VcpRangeViewModel> ColorRanges { get; } = [];

    /// <summary>Görüntü modu (0xDC) ve OSD dili (0xCC).</summary>
    public ObservableCollection<VcpChoiceViewModel> Choices { get; } = [];

    /// <summary>Siyah seviyesi (0x6C/0x6E/0x70). Capabilities listesinde olmayabilir; doğrudan yoklanır.</summary>
    public ObservableCollection<VcpRangeViewModel> BlackLevels { get; } = [];

    [ObservableProperty] private bool _hasBlackLevels;

    /// <summary>Güç modu (0xD6) seçenekleri.</summary>
    public ObservableCollection<VcpOptionViewModel> PowerModes { get; } = [];

    /// <summary>Gelişmiş panel: monitörün yayınladığı tüm VCP kodları.</summary>
    public ObservableCollection<VcpFeatureViewModel> Features { get; } = [];

    [ObservableProperty] private bool _hasColorRanges;
    [ObservableProperty] private bool _hasChoices;
    [ObservableProperty] private bool _supportsPower;
    [ObservableProperty] private bool _supportsFactoryReset;
    [ObservableProperty] private bool _supportsLuminanceReset;
    [ObservableProperty] private bool _supportsColorReset;
    [ObservableProperty] private bool _supportsAnyReset;

    [ObservableProperty] private bool _isAdvancedOpen;
    [ObservableProperty] private bool _isAdvancedLoading;
    [ObservableProperty] private string _advancedNote = string.Empty;
    [ObservableProperty] private string _customCode = string.Empty;
    [ObservableProperty] private string _customValue = string.Empty;
    [ObservableProperty] private string _customResult = string.Empty;

    /// <summary>"Ayar kodu bul": iki tarama arasında değeri değişen kodlar.</summary>
    public ObservableCollection<string> SnapshotChanges { get; } = [];

    [ObservableProperty] private bool _isSnapshotBusy;
    [ObservableProperty] private bool _hasSnapshot;
    [ObservableProperty] private bool _hasSnapshotChanges;
    [ObservableProperty] private string _snapshotNote =
        "Monitör menüsündeki bir ayarın (overdrive, mavi ışık filtresi, keskinlik…) hangi VCP koduna karşılık geldiğini bulur. " +
        "Önce \"Durumu kaydet\"e basın.";

    [ObservableProperty] private string _title;
    [ObservableProperty] private string _subtitle;
    [ObservableProperty] private string _status = string.Empty;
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

    // VCP 0x62 — Ses (yalnızca destekleyen monitörlerde görünür; ör. Asus VG248)
    [ObservableProperty] private bool _supportsVolume;
    [ObservableProperty] private int _volume;
    [ObservableProperty] private int _volumeMax = 100;

    // VCP 0x60 — Giriş kaynağı
    [ObservableProperty] private bool _supportsInput;

    // VCP 0x14 — Renk ön ayarı
    [ObservableProperty] private bool _supportsColorPreset;
    [ObservableProperty] private VcpOptionViewModel? _selectedColorPreset;

    // ───────────────────────────── Okuma ─────────────────────────────

    /// <summary>Monitörün yeteneklerini ve mevcut değerlerini okuyup UI'ı günceller.</summary>
    [RelayCommand]
    public async Task LoadAsync()
    {
        if (IsLoading || _detached)
            return;

        IsLoading = true;
        HasError = false;
        Status = "Monitörden değerler okunuyor…";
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

            if (_detached)
                return;

            _applyingState = true;
            try
            {
                // EDID adı yoksa capabilities string'indeki model adına düş.
                if (string.IsNullOrWhiteSpace(_monitor.FriendlyName) && _model is not null)
                    Title = _model;
                Subtitle = BuildSubtitle();

                ApplyRange(brightness, v => SupportsBrightness = v, v => BrightnessMax = v, v => Brightness = v);
                ApplyRange(contrast, v => SupportsContrast = v, v => ContrastMax = v, v => Contrast = v);
                ApplyRange(volume, v => SupportsVolume = v, v => VolumeMax = v, v => Volume = v);

                ApplyInputs(caps, input);
                ApplyColorPresets(caps, preset);

                foreach (var range in ColorRanges)
                    range.Cancel();
                ColorRanges.Clear();
                AddRange(ColorRanges, VcpCodes.RedGain, "Kırmızı", "#FF6B6B", red);
                AddRange(ColorRanges, VcpCodes.GreenGain, "Yeşil", "#3DD68C", green);
                AddRange(ColorRanges, VcpCodes.BlueGain, "Mavi", "#4F8CFF", blue);
                AddRange(ColorRanges, VcpCodes.ColorTemperature, "Sıcaklık", "#FFB454", temperature);
                HasColorRanges = ColorRanges.Count > 0;

                foreach (var range in BlackLevels)
                    range.Cancel();
                BlackLevels.Clear();
                AddRange(BlackLevels, VcpCodes.RedBlackLevel, "Kırmızı", "#FF6B6B", blackRed);
                AddRange(BlackLevels, VcpCodes.GreenBlackLevel, "Yeşil", "#3DD68C", blackGreen);
                AddRange(BlackLevels, VcpCodes.BlueBlackLevel, "Mavi", "#4F8CFF", blackBlue);
                HasBlackLevels = BlackLevels.Count > 0;

                Choices.Clear();
                AddChoice(caps, VcpCodes.DisplayApplication, "GÖRÜNTÜ MODU", application, VcpCodes.GetDisplayApplicationName);
                AddChoice(caps, VcpCodes.OsdLanguage, "OSD DİLİ", language, VcpCodes.GetOsdLanguageName);
                HasChoices = Choices.Count > 0;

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
                Status = caps is null
                    ? "Yetenek listesi okunamadı; varsayılan seçenekler gösteriliyor."
                    : "Hazır";
            }
            else
            {
                HasError = true;
                Status = "Monitör DDC/CI'a yanıt vermiyor. OSD menüsünden DDC/CI'ın açık olduğunu kontrol edin.";
            }
        }
        catch (Exception ex)
        {
            HasError = true;
            Status = $"Okuma hatası: {ex.Message}";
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

    // ───────────────────────────── Yazma ─────────────────────────────

    partial void OnBrightnessChanged(int value) => QueueWrite(VcpCodes.Brightness, value, "Parlaklık");

    partial void OnContrastChanged(int value) => QueueWrite(VcpCodes.Contrast, value, "Kontrast");

    partial void OnVolumeChanged(int value) => QueueWrite(VcpCodes.AudioVolume, value, "Ses");

    partial void OnSelectedColorPresetChanged(VcpOptionViewModel? value)
    {
        if (_applyingState || value is null)
            return;

        _ = WriteAsync(VcpCodes.ColorPreset, value.Value, $"Renk profili: {value.Name}");
    }

    /// <summary>VCP 0x60 — monitörün giriş portunu donanımsal olarak değiştirir.</summary>
    [RelayCommand]
    private async Task SelectInputAsync(VcpOptionViewModel? option)
    {
        if (option is null || option.IsActive)
            return;

        if (await WriteAsync(VcpCodes.InputSelect, option.Value, $"Giriş: {option.Name}"))
        {
            foreach (var source in InputSources)
                source.IsActive = ReferenceEquals(source, option);
        }
    }

    /// <summary>VCP 0xD6 — güç modu. Kapatan değerler için onay istenir.</summary>
    [RelayCommand]
    private async Task SelectPowerAsync(VcpOptionViewModel? option)
    {
        if (option is null || option.IsActive)
            return;

        if (option.Value != 1 && !_confirm(
                $"{Title} — güç modu",
                $"Monitör \"{option.Name}\" moduna alınacak ve ekran kararacak.\n\n" +
                "Bazı monitörler bu moddayken DDC/CI komutlarını dinlemez; geri açmak için monitörün güç düğmesi gerekebilir. Devam edilsin mi?"))
        {
            return;
        }

        if (await WriteAsync(VcpCodes.PowerMode, option.Value, $"Güç: {option.Name}"))
        {
            foreach (var mode in PowerModes)
                mode.IsActive = ReferenceEquals(mode, option);
        }
    }

    [RelayCommand]
    private Task FactoryResetAsync() => ResetAsync(
        VcpCodes.FactoryReset, "Fabrika ayarlarına dön",
        "Monitörün TÜM ayarları fabrika değerlerine dönecek. Bu işlem geri alınamaz.");

    [RelayCommand]
    private Task ResetLuminanceAsync() => ResetAsync(
        VcpCodes.ResetLuminanceContrast, "Parlaklık/kontrastı sıfırla",
        "Parlaklık ve kontrast fabrika değerlerine dönecek.");

    [RelayCommand]
    private Task ResetColorAsync() => ResetAsync(
        VcpCodes.ResetColor, "Renk ayarlarını sıfırla",
        "Renk ayarları (kazançlar, renk profili) fabrika değerlerine dönecek.");

    private async Task ResetAsync(byte code, string label, string warning)
    {
        if (!_confirm($"{Title} — {label}", warning + "\n\nDevam edilsin mi?"))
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

    // ───────────────────────────── Gelişmiş panel ─────────────────────────────

    partial void OnIsAdvancedOpenChanged(bool value)
    {
        if (value && Features.Count == 0)
            _ = LoadAdvancedAsync();
    }

    /// <summary>
    /// Önce capabilities listesindeki kodları okur, ardından 0x00–0xFF aralığının tamamını
    /// tarayıp monitörün listelemediği ama yanıt verdiği kodları da ekler
    /// (ControlMyMonitor'ın tam listesiyle aynı sonuç). Tarama yalnızca okuma yapar.
    /// </summary>
    [RelayCommand]
    private async Task LoadAdvancedAsync()
    {
        if (IsAdvancedLoading || _detached)
            return;

        IsAdvancedLoading = true;
        try
        {
            if (Features.Count == 0 && _caps is not null)
            {
                foreach (var code in _caps.Codes)
                    Features.Add(NewFeature(code));
            }

            AdvancedNote = "Kodlar okunuyor…";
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

                    AdvancedNote = $"Tam tarama: 0x{code:X2} (%{code * 100 / 255}) · {Features.Count} kod bulundu";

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
            }

            AdvancedNote = $"{Features.Count} kod · değerler \"mevcut / maksimum\" · \"—\" okunamadı";
        }
        finally
        {
            IsAdvancedLoading = false;
        }
    }

    /// <summary>0x00–0xFF aralığını baştan tarar.</summary>
    [RelayCommand]
    private Task RescanAdvancedAsync()
    {
        if (IsAdvancedLoading)
            return Task.CompletedTask;

        _scanned = false;
        Features.Clear();
        return LoadAdvancedAsync();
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
            _snapshot = await ScanAllAsync("Kaydediliyor");
            HasSnapshot = true;
            SnapshotNote = $"{_snapshot.Count} kod kaydedildi. Şimdi monitörün kendi menüsünden TEK bir ayarı değiştirin, " +
                           "menüyü kapatın ve \"Karşılaştır\"a basın.";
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
            var after = await ScanAllAsync("Karşılaştırılıyor");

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

                var from = hadBefore ? old.Current.ToString() : "yok";
                var to = hasAfter ? $"{now.Current}  (maks {now.Maximum})" : "yok";
                SnapshotChanges.Add($"{code:X2}  {VcpCodes.GetFeatureName(code)}:  {from} → {to}");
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
                ? $"{SnapshotChanges.Count} kod değişti. Sıradaki ayarı değiştirip yeniden \"Karşılaştır\"a basabilirsiniz."
                : "Hiçbir kod değişmedi; bu ayar büyük olasılıkla DDC/CI üzerinden sunulmuyor. " +
                  "Başka bir ayarı değiştirip yeniden \"Karşılaştır\"a basabilirsiniz.";
        }
        finally
        {
            IsSnapshotBusy = false;
        }
    }

    private VcpFeatureViewModel NewFeature(byte code) =>
        new(code, _caps?.GetValues(code) ?? [], ReadAsync, WriteAsync);

    private Task<VcpReading?> ReadAsync(byte code) => _service.GetVcpAsync(_monitor, code);

    /// <summary>Listede olmayan (ör. üreticiye özel E0–FF) bir kodu okur.</summary>
    [RelayCommand]
    private async Task ReadCustomAsync()
    {
        if (!VcpCodes.TryParseNumber(NormalizeCode(CustomCode), out var code) || code > 0xFF)
        {
            CustomResult = "Kod 00–FF arası hex olmalı.";
            return;
        }

        var reading = await ReadAsync((byte)code);
        CustomResult = reading is { } r
            ? $"0x{code:X2}: mevcut {r.Current}, maksimum {r.Maximum}"
            : $"0x{code:X2}: yanıt yok (desteklenmiyor veya salt yazılır)";
    }

    /// <summary>Listede olmayan bir koda elle değer yazar.</summary>
    [RelayCommand]
    private async Task WriteCustomAsync()
    {
        if (!VcpCodes.TryParseNumber(NormalizeCode(CustomCode), out var code) || code > 0xFF
            || !VcpCodes.TryParseNumber(CustomValue, out var value) || value > 0xFFFF)
        {
            CustomResult = "Kod 00–FF hex, değer 0–65535 olmalı.";
            return;
        }

        if (!_confirm(
                $"{Title} — özel kod",
                $"VCP 0x{code:X2} koduna {value} yazılacak.\n\n" +
                "Belgelenmemiş kodlar monitörü beklenmedik bir duruma sokabilir. Devam edilsin mi?"))
        {
            return;
        }

        var ok = await WriteAsync((byte)code, value, $"VCP 0x{code:X2} = {value}");
        CustomResult = ok ? $"0x{code:X2} = {value} yazıldı" : $"0x{code:X2}: monitör komutu reddetti";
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

        await WriteAsync(code, (uint)Math.Max(0, value), $"{label}: {value}");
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
            Status = ok ? label : $"Yazılamadı (VCP 0x{code:X2} = {value}). Monitör komutu reddetti.";
            return ok;
        }
        catch (Exception ex)
        {
            HasError = true;
            Status = $"Yazma hatası: {ex.Message}";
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
        foreach (var range in ColorRanges.Concat(BlackLevels))
            range.Cancel();
    }

    private string BuildSubtitle()
    {
        var parts = new List<string>();

        if (!string.IsNullOrWhiteSpace(_monitor.DeviceName))
            parts.Add(_monitor.DeviceName.Replace(@"\\.\", string.Empty));
        if (_currentMode is { } mode)
            parts.Add($"{mode.Width} × {mode.Height} · {mode.Frequency} Hz");
        else if (_monitor.Width > 0)
            parts.Add($"{_monitor.Width} × {_monitor.Height}");
        if (_monitor.IsPrimary)
            parts.Add("Birincil");
        if (_usageHours is { } hours and > 0)
            parts.Add($"{hours:N0} saat");

        return string.Join("  ·  ", parts);
    }
}
