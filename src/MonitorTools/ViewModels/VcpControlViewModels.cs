using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MonitorTools.Localization;
using MonitorTools.Models;

namespace MonitorTools.ViewModels;

/// <summary>Bir VCP koduna değer yazan geri çağrı (kod, değer, durum satırı metni).</summary>
public delegate Task<bool> VcpWriter(byte code, uint value, string label);

/// <summary>Bir VCP kodunu okuyan geri çağrı.</summary>
public delegate Task<VcpReading?> VcpReader(byte code);

/// <summary>Sürekli (0..max) bir VCP değeri için debounce'lu slider satırı; ör. RGB kazançları.</summary>
public partial class VcpRangeViewModel : ObservableObject
{
    private static readonly TimeSpan WriteDebounce = TimeSpan.FromMilliseconds(180);

    private readonly VcpWriter _write;
    private CancellationTokenSource? _pending;

    public VcpRangeViewModel(byte code, string label, string color, VcpReading reading, VcpWriter write, bool isCustom = false)
    {
        Code = code;
        Label = label;
        Color = color;
        IsCustom = isCustom;
        Maximum = reading.Maximum is > 0 and <= 0xFFFF ? (int)reading.Maximum : 100;
        _value = (int)Math.Min(reading.Current, (uint)Maximum);
        _write = write;
    }

    public byte Code { get; }

    public string CodeText => $"0x{Code:X2}";

    public string Label { get; }

    /// <summary>Satırın başındaki noktanın rengi (hex).</summary>
    public string Color { get; }

    /// <summary>Kullanıcının etiketlediği kod (kartta "Özel kontroller" bölümünde, kaldırılabilir).</summary>
    public bool IsCustom { get; }

    public int Maximum { get; }

    [ObservableProperty] private int _value;

    async partial void OnValueChanged(int value)
    {
        _pending?.Cancel();
        var cts = _pending = new CancellationTokenSource();

        try
        {
            await Task.Delay(WriteDebounce, cts.Token);
        }
        catch (OperationCanceledException)
        {
        }

        var superseded = cts.IsCancellationRequested;
        if (ReferenceEquals(_pending, cts))
            _pending = null;
        cts.Dispose();

        if (!superseded)
            await _write(Code, (uint)Math.Max(0, value), $"{Label}: {value}");
    }

    public void Cancel() => _pending?.Cancel();
}

/// <summary>Ayrık değerli bir VCP kodu için ComboBox; ör. OSD dili, görüntü modu.</summary>
public partial class VcpChoiceViewModel : ObservableObject
{
    private readonly VcpWriter _write;

    public VcpChoiceViewModel(byte code, string label, IEnumerable<VcpOptionViewModel> options, uint current, VcpWriter write, bool isCustom = false)
    {
        Code = code;
        Label = label;
        IsCustom = isCustom;
        Options = new ObservableCollection<VcpOptionViewModel>(options);
        _selected = Options.FirstOrDefault(o => o.Value == current);
        _write = write;
    }

    public byte Code { get; }

    public string CodeText => $"0x{Code:X2}";

    public string Label { get; }

    public bool IsCustom { get; }

    public ObservableCollection<VcpOptionViewModel> Options { get; }

    [ObservableProperty] private VcpOptionViewModel? _selected;

    partial void OnSelectedChanged(VcpOptionViewModel? value)
    {
        if (value is not null)
            _ = _write(Code, value.Value, $"{Label}: {value.Name}");
    }
}

/// <summary>Gelişmiş paneldeki tek bir VCP kodu satırı: oku, elle değer yaz, karta sabitle.</summary>
public partial class VcpFeatureViewModel(
    byte code,
    IReadOnlyList<uint> possibleValues,
    VcpReader read,
    Func<byte, uint, Task<bool>> write,
    Action<byte> pin) : ObservableObject
{
    public byte Code { get; } = code;

    public string CodeText { get; } = $"{code:X2}";

    public string Name { get; } = VcpCodes.GetFeatureName(code);

    /// <summary>Yazılması sıfırlama / kapatma gibi geri alınamaz sonuçlar doğurabilir.</summary>
    public bool IsDangerous { get; } = VcpCodes.IsDangerous(code);

    public IReadOnlyList<uint> Values { get; } = possibleValues;

    /// <summary>Capabilities string'indeki olası değerler; yoksa boş.</summary>
    public string PossibleValues { get; } =
        possibleValues.Count > 0 ? Loc.T("PossibleValues") + " " + string.Join(", ", possibleValues) : string.Empty;

    public bool HasPossibleValues => PossibleValues.Length > 0;

    [ObservableProperty] private VcpReading? _reading;

    /// <summary>"mevcut / maksimum"; okunamayan (salt yazılır) kodlarda "—".</summary>
    [ObservableProperty] private string _currentText = "…";

    [ObservableProperty] private string _newValue = string.Empty;

    public async Task ReadAsync() => Apply(await read(Code));

    public void Apply(VcpReading? reading)
    {
        Reading = reading;
        CurrentText = reading is { } r ? $"{r.Current} / {r.Maximum}" : "—";
    }

    [RelayCommand]
    private async Task WriteAsync()
    {
        if (!VcpCodes.TryParseNumber(NewValue, out var value) || value > 0xFFFF)
            return;

        if (await write(Code, value))
        {
            NewValue = string.Empty;
            await ReadAsync();
        }
    }

    [RelayCommand]
    private void Pin() => pin(Code);
}

/// <summary>"Ayar kodu bul" sonucu: değeri değişen bir kod.</summary>
public sealed record SnapshotChange(byte Code, string Text);
