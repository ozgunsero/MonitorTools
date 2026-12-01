using CommunityToolkit.Mvvm.ComponentModel;

namespace MonitorTools.ViewModels;

/// <summary>Ayrık bir VCP değeri (giriş kaynağı veya renk ön ayarı).</summary>
public partial class VcpOptionViewModel(uint value, string name) : ObservableObject
{
    public uint Value { get; } = value;

    public string Name { get; } = name;

    /// <summary>Ör. "0x0F · 15" — ControlMyMonitor'daki ondalık değerle eşleştirmek için.</summary>
    public string Code { get; } = $"0x{value:X2} · {value}";

    /// <summary>Monitörde şu an etkin olan değer mi?</summary>
    [ObservableProperty]
    private bool _isActive;

    public override string ToString() => Name;
}
